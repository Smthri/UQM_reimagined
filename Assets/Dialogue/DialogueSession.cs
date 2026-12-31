using System;
using System.Collections.Generic;
using System.Globalization;
using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;

namespace UQM.Dialogue
{
    // Bits 4..7 match GLOBAL_FLAGS_AND_DATA. The lower bits identify the
    // calling encounter when the original used a group queue or an activity.
    public enum EncounterContext
    {
        Space = 0, Home = 128, GuardedSite = 64, Broadcast = 32, RemoteBroadcast = 16,
        Pluto = 1, EarthProbe = 2, Colony = 3, SaMatra = 4, AfterGuards = 5,
        ArilouHome = 6, FinalBattle = 7, Outtakes = 8, SunDevice = 9, Interplanetary = 10
    }

    public readonly struct DialogueRequest
    {
        public readonly string Group;
        public readonly EncounterContext Context;
        public readonly Vector2Int Position;
        public readonly bool Cyborg;
        public readonly int Ships;
        internal readonly Action<int> Survivors;
        internal readonly EncounterFleet Fleet;
        // Patrols and resumed calls keep their battle location without
        // starting a new orbital approach.
        internal readonly (StarHeader star, int planet, int moon)? Orbit;
        readonly bool approach;

        // Keep the moon address for targeting. Stations open their channel
        // directly, even when an attacker answers in place of the commander.
        internal bool ShowPlanetEncounter
        {
            get
            {
                if (!approach || Orbit is not { } site) return false;
                if (site.moon < 0) return true;
                var system = site.star as StarSystem ?? StarSystem.Read(site.star.asset);
                return !system.planets[site.planet].moons[site.moon].IsStarbase;
            }
        }

        public DialogueRequest(string group, EncounterContext context = EncounterContext.Space,
            Vector2Int? position = null, bool cyborg = false, int ships = 1, Action<int> survivors = null,
            EncounterFleet fleet = null, (StarHeader star, int planet, int moon)? orbit = null, bool approach = true)
        {
            Group = group;
            Context = context;
            Position = position ?? new Vector2Int(1752, 1450);
            Cyborg = cyborg;
            Ships = Math.Max(1, ships);
            Survivors = survivors;
            Fleet = fleet;
            Orbit = orbit;
            this.approach = approach;
        }

        internal DialogueRequest Near(StarHeader star, int planet) =>
            new(Group,Context,Position,Cyborg,Ships,Survivors,Fleet,(star,planet,-1),approach:false);

        // A new speaker at the same site has a separate fleet and no fly-in.
        internal DialogueRequest AtSameSite(string group, EncounterContext context) =>
            new(group,context,Position,orbit:Orbit,approach:false);

        public static DialogueRequest At(StarHeader star, string group, EncounterContext context = EncounterContext.Home,
            int planet = -1, int moon = -1)
            => new(group, context, new Vector2Int(star.x, star.y), orbit: planet < 0 ? null : (star,planet,moon));
    }

    public enum DialogueOutcome { Peace, Battle, Victory, Compelled, Surrender, Defeat }

    public sealed class DialogueChoice
    {
        public readonly string Id, Text;
        internal readonly int index;
        internal readonly Action<int> select;
        internal DialogueChoice(string id, int index, string text, Action<int> action)
        {
            Id = id;
            Text = text.Replace('\n',' ').Trim();
            this.index = index;
            select = action;
        }
    }

    public sealed class Speech
    {
        // Several clips can form a single displayed sentence (commglue.c).
        public readonly string Id;
        public string Text { get; internal set; }
        public readonly int Actor;
        public int Palette { get; internal set; }
        public bool Animated { get; internal set; } = true;
        public float Duration => audioLength > 0 ? audioLength : Mathf.Clamp(Text.Length / 16f, 2.2f, 45);
        public IReadOnlyList<AudioClip> Audio => audio;
        internal readonly List<(float at, string id)> delivered = new();
        readonly string intervals;
        readonly List<AudioClip> audio = new();
        float audioLength;

        internal Speech(DialogueBook.Phrase phrase, int actor, int palette)
        {
            Id = phrase.id;
            intervals = phrase.intervals;
            Actor = actor;
            Palette = palette;
            Text = "";
            Append(phrase);
        }

        internal void Append(DialogueBook.Phrase phrase)
        {
            delivered.Add((audioLength, phrase.id));
            Text += phrase.Text;
            AddVoice(phrase);
        }

        internal void AddVoice(DialogueBook.Phrase phrase)
        {
            var clip = phrase?.SelectedVoice;
            if (!clip) return;
            audio.Add(clip);
            audioLength += clip.length;
        }

        // UQM .ts entries are durations in ms, with the last page implicit.
        // Text in the translation can have different line breaks. Fall back
        // to relative reading length if pages and timings disagree.
        public List<(float at, string text)> Captions(int width, int height, int rows)
        {
            var result = new List<(float, string)>();
            string[] pages = Text.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            string[] times = intervals.Split(',', StringSplitOptions.RemoveEmptyEntries);
            bool mapped = times.Length == pages.Length - 1;
            float total = 0;
            foreach (string time in times)
            {
                if (!int.TryParse(time, out int ms) || ms <= 0) mapped = false;
                total += ms * .001f;
            }
            if (total >= Duration) mapped = false;
            int weight = 0;
            foreach (string p in pages) weight += Math.Max(8, p.Length);
            float start = 0;
            for (int i = 0; i < pages.Length; i++)
            {
                float length = mapped ? i < times.Length ? int.Parse(times[i]) * .001f : Duration - start
                    : Duration * Math.Max(8, pages[i].Length) / weight;
                var lines = SetupText.Wrap(pages[i].Trim(), width, height);
                for (int j = 0; j < lines.Count; j += rows)
                {
                    int n = Math.Min(rows, lines.Count - j);
                    result.Add((start + length * j / lines.Count, string.Join("\n", lines.GetRange(j, n))));
                }
                start += length;
            }
            if (result.Count == 0) result.Add((0, Text.Trim()));
            return result;
        }
    }

    public sealed class DialogueSession
    {
        public PlayerProfile Profile { get; }
        public DialogueRequest Request { get; }
        public DialogueBook Book { get; }
        public IReadOnlyList<DialogueChoice> Choices => choices;
        public IReadOnlyList<Speech> Lines => lines;
        internal (int minerals, int ru) Cargo => script.Cargo;
        internal (PlanetSurface.Supplies ship, int credits)? Trade =>
            !Finished && Request.Group == "melnorme" ? script.PreviewTrade() : null;
        public bool MindEffect { get; internal set; }
        public bool Finished { get; private set; }
        public DialogueOutcome Outcome { get; private set; }
        public bool Ready => next == lines.Count && !Finished;
        readonly List<DialogueChoice> choices = new();
        readonly List<Speech> lines = new();
        readonly ConversationScript script;
        int next, eventIndex, palette, segue;
        bool join;
        internal int LineIndex => next;
        internal readonly List<string> Answers = new();
        internal readonly List<int> Rolls = new();
        int rollIndex;
        List<string> replayAnswers;

        internal bool ReplayingAnswer(int index) => replayAnswers != null &&
            Answers.Count < replayAnswers.Count && replayAnswers[Answers.Count] == Book[index].id;

        internal bool FinishReplay()
        {
            replayAnswers = null;
            return rollIndex == Rolls.Count;
        }

        // Replay only the script's own random draws when reconstructing an
        // unfinished conversation. Looking at a save must not reroll a deal.
        internal int Roll()
        {
            if (rollIndex == Rolls.Count)
            {
                if (replayAnswers != null) throw new ArgumentException("Missing conversation roll");
                Rolls.Add(UnityEngine.Random.Range(0,int.MaxValue));
            }
            return Rolls[rollIndex++];
        }

        public DialogueSession(PlayerProfile profile, DialogueRequest request, DialogueBook book = null)
            : this(profile,request,book,null) { }

        internal DialogueSession(PlayerProfile profile, DialogueRequest request, DialogueBook book, EncounterSave saved)
        {
            if (profile == null || profile.Deployed) throw new InvalidOperationException("No active captain in orbit or flight");
            Profile = profile;
            Request = request;
            Book = book ? book : DialogueBook.Load(request.Group);
            if (Book.name != request.Group) throw new ArgumentException("Conversation book mismatch");
            if (saved?.Battle != null)
            {
                // The script has already committed trades, quest flags and
                // crew changes. Only the deployment is still in progress.
                Finished = true;
                Outcome = DialogueOutcome.Battle;
                return;
            }
            replayAnswers = saved?.Answers;
            if (saved != null) Rolls.AddRange(saved.Rolls);
            script = ConversationScript.Create(request.Group);
            script.Begin(this, request);
        }

        // Call when presenting a phrase, including a deliberately text-only
        // phrase. Merely opening the scene, building choices and replaying
        // history never call RecordDialogue.
        public int Deliver(float seconds)
        {
            if (Ready || Finished) return 0;
            int added = 0;
            var events = lines[next].delivered;
            while (eventIndex < events.Count && events[eventIndex].at <= seconds)
            {
                string id = events[eventIndex++].id;
                Vector2Int? reading = Request.Group == "probe" && id == "THIS_IS_PROBE_42"
                    ? new Vector2Int(9812 - Request.Position.y, Request.Position.x - 333) : null;
                added += Profile.RecordDialogue(Request.Group, id, reading);
            }
            return added;
        }

        public Speech Current => next < lines.Count ? lines[next] : null;
        public void Advance()
        {
            if (Ready || Finished) return;
            ++next;
            eventIndex = 0;
        }

        public void Choose(int index)
        {
            if (!Ready || index < 0 || index >= choices.Count) throw new InvalidOperationException("Response unavailable");
            var choice = choices[index];
            Answers.Add(choice.Id);
            lines.Clear();
            choices.Clear();
            join = MindEffect = false;
            segue = next = eventIndex = 0;
            choice.select(choice.index);
        }

        public DialogueOutcome Complete()
        {
            if (Finished) return Outcome;
            if (!Ready || choices.Count != 0) throw new InvalidOperationException("Conversation is still in progress");
            Outcome = script.Commit();
            Finished = true;
            return Outcome;
        }

        // Commit the protection with the last ship's removal, before the
        // victory checkpoint or a scripted handoff to another channel.
        internal void ReportSurvivors(int remaining)
        {
            if (remaining == 0) Profile.FleetDefeated();
            Request.Survivors?.Invoke(remaining);
        }

        internal void AddChoice(int i, string text, Action<int> handler) =>
            choices.Add(new DialogueChoice(Book[i].id, i, text, handler));

        internal void AddPhrase(int i, int actor, bool splice = false)
        {
            var phrase = Book[i];
            bool missing = phrase.id.StartsWith("OUT_TAKE", StringComparison.Ordinal);
            if (lines.Count != 0 && (splice || join || !phrase.SelectedVoice && !missing))
                lines[^1].Append(phrase);
            else
                lines.Add(new Speech(phrase, actor, palette));
            join = splice;
        }

        internal void Append(string part)
        {
            if (lines.Count > 0) lines[^1].Text += part;
        }

        internal void Segue(int index) => segue = Math.Min(index, lines.Count);
        internal void SetPalette(int index)
        {
            palette = index;
            for (int i = segue; i < lines.Count; ++i) lines[i].Palette = index;
        }
        internal void Animate(bool on)
        {
            for (int i = segue; i < lines.Count; ++i) lines[i].Animated = on;
        }

        static readonly string[] Numerals = {
            "ZERO","ONE","TWO","THREE","FOUR","FIVE","SIX","SEVEN","EIGHT","NINE","TEN",
            "ELEVEN","TWELVE","THIRTEEN","FOURTEEN","FIFTEEN","SIXTEEN","SEVENTEEN","EIGHTEEN","NINETEEN",
            "TWENTY","THIRTY","FOURTY","FIFTY","SIXTY","SEVENTY","EIGHTY","NINETY"
        };
        internal void Number(int n, bool pad)
        {
            Append(n.ToString(pad ? "D3" : "D", CultureInfo.InvariantCulture));
            if (Request.Group is not ("probe" or "melnorme") || lines.Count == 0) return;
            void Word(string token) => lines[^1].AddVoice(Book.Find("ENUMERATE_" + token));
            void Speak(int value)
            {
                if (value >= 1000)
                {
                    Speak(value / 1000);
                    Word("THOUSAND");
                    value %= 1000;
                }
                if (value >= 100)
                {
                    Word(Numerals[value / 100]);
                    Word("HUNDRED");
                    value %= 100;
                }
                if (value >= 20)
                {
                    Word(Numerals[18 + value / 10]);
                    value %= 10;
                }
                if (value > 0) Word(Numerals[value]);
            }
            if (n == 0) Word("ZERO");
            else Speak(n);
            join = true;
        }
    }
}
