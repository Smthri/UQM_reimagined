using System;
using System.Collections;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Melee;
using UQM.Title;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UQM.Dialogue
{
    // Lives outside both cameras. Keep the caller loaded while a transmission
    // is active, including a surface survey layered over a suspended flight.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    sealed class DialogueTransition : MonoBehaviour
    {
        static DialogueTransition instance;
        internal static bool Busy => instance;
        // Keep animation and fades on the mixer's clock during fixed-rate
        // recording. Normal play continues even if the caller paused time.
        internal static float FrameTime => SceneFade.FrameTime;
        internal static bool Previewing => instance && instance.preview;
        bool preview;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => instance = null;

        readonly List<(AudioSource source, float volume, bool auto, int at)> sounds = new();
        Image curtain;
        Scene origin;
        GameObject[] roots;
        PlanetEncounterScene encounter;
        DialogueScene view;
        MeleeBattle fight;
        internal static bool Interactive => instance && !instance.curtain.raycastTarget;
        internal static bool SaveManual() => !Previewing && (instance.encounter ? instance.encounter.SaveManual() :
            instance.view && instance.view.Session.Profile.SaveManual(EncounterSave.Capture(instance.view,instance.fight)));

        // A single-scene load replaces every suspended caller. Do not run
        // encounter completion callbacks against the newly selected captain.
        internal static void Abandon()
        {
            if (!instance) return;
            instance.StopAllCoroutines();
            instance.gameObject.SetActive(false);
            Destroy(instance.gameObject);
            instance = null;
        }

        bool Direct => roots == null;

        internal static bool Open(PlayerProfile profile, DialogueRequest request, Action<DialogueOutcome> completed,
            DialogueScene direct = null, bool preview = false, PlanetEncounterScene directEncounter = null)
        {
            bool loaded = direct || directEncounter;
            if (Busy || (!loaded && SceneFade.Busy) || profile == null || profile.Deployed || string.IsNullOrEmpty(request.Group)) return false;
            if (!direct && !Application.CanStreamedLevelBeLoaded("Dialogue"))
                throw new InvalidOperationException("Enable Dialogue in the build profile");
            if (request.ShowPlanetEncounter && !directEncounter && !Application.CanStreamedLevelBeLoaded(PlanetEncounterScene.SceneName))
                throw new InvalidOperationException("Enable Planet Encounter in the build profile");
            var curtain = SceneFade.Curtain("Transmission fade", loaded);
            instance = curtain.gameObject.AddComponent<DialogueTransition>();
            instance.curtain = curtain;
            instance.view = direct;
            instance.encounter = directEncounter;
            instance.preview = preview;
            instance.StartCoroutine(instance.Run(profile, request, completed));
            return true;
        }

        IEnumerator Run(PlayerProfile profile, DialogueRequest request, Action<DialogueOutcome> completed)
        {
            bool alreadyWon = profile.Quests.Assault.CheckCompleted();
            if (!view && !encounter)
            {
                origin = SceneManager.GetActiveScene();
                roots = Array.FindAll(origin.GetRootGameObjects(), go => go.activeSelf);
                RememberSound();
                // Let the whole invocation play before suspending the flight
                // listener and starting the reply. A resumed call skips this.
                if (DialogueEncounters.InvokesDevice(profile,request))
                    yield return SceneFade.Fade(curtain,true,Mix,DeviceSound.Play(gameObject));
                else yield return Fade(true);
                StopCaller();
            }
            var resumedFleet = profile.PendingEncounter?.Fleet;
            // Suspend flight only once. No conversation script, vocals or
            // follow-up calls start until the orbital view has closed.
            if (request.ShowPlanetEncounter) yield return ShowOrbit(profile,request);
            DialogueOutcome outcome = DialogueOutcome.Peace;
            while (true)
            {
                if (!view)
                {
                    yield return SceneManager.LoadSceneAsync("Dialogue", Direct ? LoadSceneMode.Single : LoadSceneMode.Additive);
                    SceneManager.SetActiveScene(SceneManager.GetSceneByName("Dialogue"));
                    view = FindAnyObjectByType<DialogueScene>();
                }
                bool ready = false;
                try
                {
                    view.Begin(profile, request);
                    ready = true;
                }
                catch (Exception ex) { Debug.LogException(ex); }
                if (!ready) break;
                // Allow the canvas and the ship's portrait camera to render
                // behind the opaque overlay before exposing the new scene.
                yield return null;
                while (SceneFade.Busy) yield return null;
                if (view.Battle?.Duel == null)
                {
                    yield return Fade(false);
                    curtain.raycastTarget = false;
                }
                view.Receive();
                while (!view.Ended)
                {
                    if (!PauseMenu.Blocked && view.Battle?.Duel != null) yield return Fight(view.Battle.Duel);
                    else yield return null;
                }
                curtain.raycastTarget = true;
                outcome = view.Result;
                if (curtain.color.a < 1) yield return Fade(true);
                if (!view.Next.HasValue) break;
                request = view.Next.Value;
                if (Direct) view = null;
                else yield return Unload();
            }

#if UNITY_EDITOR
            if (preview)
            {
                instance = null;
                Destroy(gameObject);
                UnityEditor.EditorApplication.ExitPlaymode();
                yield break;
            }
#endif
            bool returnToMenu = outcome is DialogueOutcome.Defeat or DialogueOutcome.Surrender;
            if (!returnToMenu && resumedFleet?.Complete(profile,outcome) == false)
                Debug.LogWarning(profile.Error);
            // Both bomb delivery and the cyborg shortcut finish here, after
            // the victory checkpoint. Loading a completed captain resumes flight.
            if (!alreadyWon && outcome == DialogueOutcome.Victory &&
                request.Context == EncounterContext.FinalBattle && profile.Quests.Assault.CheckCompleted())
            {
                var ending = Instantiate(Resources.Load<GameObject>("Campaign Ending"),curtain.transform,false);
                yield return ending.GetComponent<OutroPanel>().Play(view);
                Destroy(ending);
                // If the player continued past a failed checkpoint, keep the
                // live captain available to save again after the film.
                returnToMenu = profile.Error == null;
            }
            bool enterStation = !Direct && profile.Docked && request.Group == "starbase" && origin.name != "Starbase Menu";
            bool relocated = !Direct && origin.name == "Solar System" && profile.Transit.Active;
            if (Direct || returnToMenu || enterStation || relocated)
            {
                view = null;
                sounds.Clear();
                yield return SceneManager.LoadSceneAsync(returnToMenu ? "MainMenu" : profile.ResumeScene);
                roots = SceneManager.GetActiveScene().GetRootGameObjects();
                RememberSound();
                Mix(0);
            }
            else
            {
                yield return Unload();
                ResumeCaller();
            }
            yield return null;
            yield return Fade(false);
            instance = null;
            Destroy(gameObject);
            completed?.Invoke(outcome);
        }

        IEnumerator ShowOrbit(PlayerProfile profile, DialogueRequest request)
        {
            if (!encounter)
            {
                yield return SceneManager.LoadSceneAsync(PlanetEncounterScene.SceneName,LoadSceneMode.Additive);
                SceneManager.SetActiveScene(SceneManager.GetSceneByName(PlanetEncounterScene.SceneName));
                encounter = FindAnyObjectByType<PlanetEncounterScene>();
            }
            var saved = Direct ? profile.ResumeEncounter() : null;
            encounter.Begin(profile,request,saved?.Seconds ?? 0);
            yield return null;
            while (SceneFade.Busy) yield return null;
            yield return Fade(false);
            curtain.raycastTarget = false;
            encounter.Receive();
            while (!encounter.Connected) yield return null;
            curtain.raycastTarget = true;
            yield return Fade(true);
            var scene = encounter.gameObject.scene;
            encounter = null;
            if (Direct) yield break;
            SceneManager.SetActiveScene(origin);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        IEnumerator Fight(EscortDuel duel)
        {
            curtain.raycastTarget = true;
            if (curtain.color.a < 1) yield return Fade(true);
            var channel = SceneManager.GetActiveScene();
            var active = Array.FindAll(channel.GetRootGameObjects(), root => root.activeSelf);
            foreach (var root in active) root.SetActive(false);

            // Unity raises sceneLoaded after Awake and before Start. Supply the
            // actual pilot there without changing the Super Melee selection.
            void Install(Scene loaded, LoadSceneMode mode)
            {
                if (loaded.name != "Melee") return;
                SceneManager.SetActiveScene(loaded);
                fight = FindAnyObjectByType<MeleeBattle>();
                if (fight) fight.Duel = duel;
            }
            SceneManager.sceneLoaded += Install;
            try { yield return SceneManager.LoadSceneAsync("Melee", LoadSceneMode.Additive); }
            finally { SceneManager.sceneLoaded -= Install; }
            yield return null;
            if (fight && fight.Match != null)
            {
                yield return Fade(false);
                curtain.raycastTarget = false;
                while (!duel.Closed && fight) yield return null;
                curtain.raycastTarget = true;
                yield return Fade(true);
            }
            if (!duel.Closed)
            {
                Debug.LogError("The encounter could not start in Melee");
                duel.Closed = duel.Withdrawn = true;
            }
            SceneManager.SetActiveScene(channel);
            yield return SceneManager.UnloadSceneAsync("Melee");
            fight = null;
            foreach (var root in active) if (root) root.SetActive(true);
            view.ResolveDuel();
            if (view.Ended) yield break;
            yield return null;
            yield return Fade(false);
            curtain.raycastTarget = false;
        }

        IEnumerator Unload()
        {
            var scene = SceneManager.GetSceneByName("Dialogue");
            SceneManager.SetActiveScene(origin);
            view = null;
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        void RememberSound()
        {
            foreach (var root in roots)
                if (root)
                    foreach (var source in root.GetComponentsInChildren<AudioSource>())
                        sounds.Add((source, source.volume, source.playOnAwake, -1));
        }

        void StopCaller()
        {
            for (int i = 0; i < sounds.Count; ++i)
            {
                var s = sounds[i];
                if (!s.source) continue;
                if (s.source.isPlaying && s.source.loop) s.at = s.source.timeSamples;
                s.source.playOnAwake = false;
                sounds[i] = s;
            }
            foreach (var root in roots) if (root) root.SetActive(false);
        }

        void ResumeCaller()
        {
            foreach (var root in roots) if (root) root.SetActive(true);
            foreach (var s in sounds)
            {
                if (!s.source) continue;
                s.source.playOnAwake = s.auto;
                if (s.at < 0) continue;
                s.source.timeSamples = s.at;
                s.source.Play();
            }
        }

        void Mix(float gain)
        {
            if (fight) fight.Mix(gain);
            else if (encounter) encounter.Mix(gain);
            else if (view) view.Mix(gain);
            else foreach (var s in sounds) if (s.source) s.source.volume = gain * s.volume;
        }

        IEnumerator Fade(bool toBlack) => SceneFade.Fade(curtain, toBlack, Mix);
    }
}
