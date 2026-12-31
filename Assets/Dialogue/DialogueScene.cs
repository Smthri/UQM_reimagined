using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.Rendering;

namespace UQM.Dialogue
{
    public sealed class DialogueScene : MonoBehaviour
    {
        [Header("Direct play from this scene")]
        [Tooltip("Choose a conversation from Dialogue/Resources/Conversations.")]
        public DialogueBook direct;
        public EncounterContext context = EncounterContext.Home;
        [Tooltip("Optional position for a direct hail, in UQM map tenths.")]
        public Vector2Int coordinates = new(1752, 1450);
        [Header("Presentation")]
        public PortraitTrack portrait;
        public Texture2D type, roster;
        public AudioClip select, move;

        public static bool Busy => DialogueTransition.Busy;
        public static bool Open(PlayerProfile captain, DialogueRequest request, Action<DialogueOutcome> completed = null)
            => DialogueTransition.Open(captain, request, completed);
        public DialogueSession Session { get; private set; }
        public bool Ended { get; private set; }
        public Speech Playing => voice ? voice.Line : null;
        public bool Replaying => replay >= 0;
        public float Seconds => voice ? voice.Time : 0;
        internal DialogueRequest? Next { get; private set; }
        internal bool Paused => paused;
        internal ContactBattle Battle { get; private set; }
        internal DialogueOutcome Result => Battle?.Lost == true ? DialogueOutcome.Defeat :
            Battle?.Won == true ? DialogueOutcome.Victory : Session.Outcome;
        bool withdrawn;
        EncounterSave restored;

        DialoguePanel panel;
        VoiceTrack voice;
        AudioSource music, sounds;
        List<(float at, string text)> captions;
        int caption, replay = -1;
        bool paused, listening, profilePaused, transcriptPaused;
        float logTimer;

        void Start()
        {
            if (Busy) return;
            var request = new DialogueRequest(direct ? direct.name : "commander", context, coordinates);
#if UNITY_EDITOR
            string initial = UnityEditor.SessionState.GetString(PreviewKey,"");
            if (initial.Length != 0)
            {
                UnityEditor.SessionState.EraseString(PreviewKey);
                var test = new PlayerProfile(System.IO.Path.Combine(Application.temporaryCachePath,"DialoguePreview.json"));
                JsonUtility.FromJsonOverwrite(initial,test.Story);
                test.Clock.Start();
                DialogueTransition.Open(test,request,null,this,true);
                return;
            }
#endif
            var profile = PlayerProfile.EnterGame(allowSurface:false);
            DialogueTransition.Open(profile,profile.PendingEncounter?.Request ?? request,null,this);
        }

#if UNITY_EDITOR
        public const string PreviewKey = "UQM.Dialogue.PreviewStory";
#endif

        internal void Begin(PlayerProfile profile, DialogueRequest request)
        {
            var saved = profile.ResumeEncounter();
            Session = saved?.Session ?? new DialogueSession(profile, request, direct && direct.name == request.Group ? direct : null);
            if (saved?.Battle != null) Battle = new ContactBattle(Session,saved.Battle);
            // An incoming call starts normally. Only interrupted speech
            // has a transcript and an audio position to restore.
            if (saved?.Transcript != null) restored = saved;
            TitleSettings.Current.ApplyGraphics(Camera.main, FindAnyObjectByType<Volume>());
            voice = new GameObject("Dialogue speech").AddComponent<VoiceTrack>();
            voice.transform.SetParent(transform, false);
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Session.Book.music;
            music.loop = true;
            music.playOnAwake = false;
            music.volume = 0;
            music.Play();
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.volume = TitleSettings.Current.EffectsVolume;
            panel = DialoguePanel.Create(this);
        }

        internal void Mix(float gain)
        {
            if (music) music.volume = gain * TitleSettings.Current.MusicVolume * .62f;
            if (sounds) sounds.volume = gain * TitleSettings.Current.EffectsVolume;
        }

        internal void Sound(bool navigation = false) => sounds.PlayOneShot(navigation ? move : select);

        internal void Receive()
        {
            var saved = restored;
            restored = null;
            if (Battle != null)
            {
                if (Battle.Duel == null) Continue();
                return;
            }
            if (saved != null)
                foreach (var entry in saved.Transcript)
                    if (entry.line != null) panel.Record(entry.line);
                    else panel.RecordAnswer(entry.answer);
            listening = true;
            Present();
            if (saved == null || voice.Line == null) return;
            voice.Seek(saved.Seconds);
            while (caption + 1 < captions.Count && captions[caption+1].at <= voice.Time) caption++;
            panel.Caption(captions[caption].text);
            panel.Progress(voice.Time,voice.Line.Duration);
            if (saved.Paused) Pause();
        }

        void Present()
        {
            paused = false;
            var line = Replaying ? Session.Lines[replay] : Session.Current;
            panel.Art.Present(line, Session.MindEffect && line != null && Session.Lines[^1] == line);
            if (line == null)
            {
                voice.Clear();
                if (Session.Choices.Count != 0) panel.Offer();
                else Finish();
                return;
            }
            voice.Play(line);
            captions = line.Captions(DialoguePanel.TextWidth, DialoguePanel.TextSize, 3);
            caption = 0;
            panel.Speak(line, captions[0].text);
            if (!Replaying)
            {
                panel.Record(line);
                Log(0);
            }
        }

        void Log(float time)
        {
            if (Session.Deliver(time) == 0) return;
            logTimer = 3.5f;
            panel.LogChanged(true);
        }

        void Update()
        {
            if (PauseMenu.Blocked || SceneFade.Busy || !listening || Ended) return;
            if (panel.HandleInput()) return;
            if (profilePaused)
            {
                profilePaused = false;
                RefreshPause();
                panel.LogChanged(logTimer > 0);
            }
            float dt = DialogueTransition.FrameTime;
            if (logTimer > 0 && (logTimer -= dt) <= 0) panel.LogChanged(false);
            if (voice.Paused) return;
            panel.TickOffload(dt);
            if (voice.Line != null)
            {
                bool done = voice.Tick();
                if (!Replaying) Log(voice.Time);
                int previous = caption;
                while (caption + 1 < captions.Count && captions[caption+1].at <= voice.Time) caption++;
                if (previous != caption) panel.Caption(captions[caption].text);
                panel.Progress(voice.Time, voice.Line.Duration);
                if (done) EndSpeech();
            }
            panel.Scope.Sample(voice.Line != null ? voice.Signal : null, dt);
            panel.Art.VoiceLevel = voice.Level;
            panel.PortraitPlayer.Advance(dt);
        }

        internal void Choose(int index)
        {
            if (!listening || !Session.Ready || Replaying || Ended) return;
            panel.RecordAnswer(Session.Choices[index].Text);
            int cargo = Session.Cargo.minerals;
            Session.Choose(index);
            panel.RefreshTrade();
            if (Session.Request.Group == "starbase" && Session.Cargo.minerals < cargo)
                panel.BeginOffload();
            Present();
        }

        internal void Advance()
        {
            if (voice.Line == null || !listening) return;
            if (caption + 1 < captions.Count)
            {
                var page = captions[++caption];
                voice.Seek(page.at);
                panel.Caption(page.text);
                panel.Progress(voice.Time, voice.Line.Duration);
                if (!Replaying) Log(voice.Time);
                return;
            }
            EndSpeech();
        }

        void EndSpeech()
        {
            if (Replaying)
            {
                if (++replay == Session.Lines.Count) replay = -1;
            }
            else Session.Advance();
            Present();
        }

        internal void Replay()
        {
            if (!listening || Session.Lines.Count == 0) return;
            if (Session.Ready && !Replaying) replay = 0;
            else if (!Replaying)
            {
                // Restart the playing line without re-firing earlier log markers.
                paused = false;
                voice.Play(Session.Current);
                caption = 0;
                panel.Speak(voice.Line, captions[0].text);
                return;
            }
            else replay = -1;
            Present();
        }

        internal void Pause()
        {
            if (voice.Line == null) return;
            paused = !paused;
            panel.ShowPause(paused);
            RefreshPause();
        }

        internal void OpenProfile(bool journal = false)
        {
            profilePaused = true;
            RefreshPause();
            if (journal) panel.Profile.OpenLog();
            else panel.Profile.Open();
        }

        internal void Reading(bool open)
        {
            transcriptPaused = open;
            RefreshPause();
        }

        void RefreshPause() => voice.Pause(paused || profilePaused || transcriptPaused);

        void Finish()
        {
            listening = false;
            Session.Complete();
            Next = DialogueEncounters.FollowUp(Session);
            // The chained briefing has its own checkpoint. A reload during it
            // must leave the captain at Earth, including transfers from Procyon.
            if ((Next?.Group == "starbase" || Session.Request.Group == "starbase" &&
                Session.Request.Context == EncounterContext.Home) && Session.Profile.Quests.Starbase.Available &&
                Session.Profile == PlayerProfile.Current)
                Session.Profile.Dock();
            if (Session.Outcome == DialogueOutcome.Battle && !Next.HasValue)
            {
                Battle = new ContactBattle(Session);
                // The pre-deployment save still needs the hostile fleet if
                // the flagship is lost or the player reloads during combat.
                Session.ReportSurvivors(Battle.Remaining);
            }
            if (Session.Outcome == DialogueOutcome.Victory) Session.ReportSurvivors(0);
            Checkpoint();
        }

        internal void BreakContact()
        {
            if (!Battle.CanBreakContact || Battle.Duel != null) return;
            withdrawn = true;
            if (Battle.SaveDeployment) Checkpoint();
            else Ended = true;
        }

        internal void ResolveDuel()
        {
            var picker = panel.GetComponentInChildren<FleetChoice>();
            if (picker)
            {
                picker.gameObject.SetActive(false);
                Destroy(picker.gameObject);
            }
            withdrawn = Battle.Duel.Withdrawn;
            Battle.Resolve();
            if (Battle.Lost)
            {
                // Leave the last pre-deployment save intact.
                Ended = true;
                return;
            }
            if (Battle.Won) Next = Battle.Victory();
            else if (!withdrawn) music.Play();
            Session.ReportSurvivors(Battle.Remaining);
            Checkpoint();
        }

        internal void Checkpoint()
        {
            // Keep the last playable checkpoint when the Kohr-Ah reach Earth,
            // including when the deadline passes during a multi-day refit.
            var profile = Session.Profile;
            if (profile.Story.CampaignLost || DialogueTransition.Previewing || Session.Request.Context == EncounterContext.Outtakes)
            {
                Continue();
                return;
            }

            // A scripted handoff and the victory or trade that caused it
            // are one checkpoint. No callback has to run a second time.
            var next = Next is { } call ? EncounterSave.Incoming(call) :
                Battle is { SaveDeployment: true, Won: false } && !withdrawn ? EncounterSave.Capture(this) : null;
            if (profile.SaveEncounter(next)) Continue();
            else panel.SaveFailure(profile.Error);
        }

        internal void Continue()
        {
            if (Battle != null && !Battle.Won && !withdrawn)
                FleetChoice.Show(panel.transform, this);
            else Ended = true;
        }
    }
}
