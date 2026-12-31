using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Hyperspace;
using UQM.Melee;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Dialogue
{
    // Dialogue scripts edit private copies until Complete commits the call.
    // Save the path through those callbacks rather than serializing delegates.
    [Serializable]
    internal sealed class EncounterSave
    {
        // A call can be queued without having spoken its opening line.
        // Unity may create empty inline objects, so the stage is explicit.
        enum Stage { None, Incoming, Speaking, Battle, Orbit }
        [SerializeField] Stage stage;
        internal bool Present => stage != Stage.None;
        internal bool InOrbit => stage == Stage.Orbit;
        [SerializeField] bool hasOrbit;
        [SerializeField] int planet, moon;
        public bool Cyborg, Paused;
        public string Group;
        public EncounterContext Context;
        public Vector2Int Position;
        public int Ships, Line;
        public float Seconds;
        public List<string> Answers;
        public List<int> Rolls;
        public EncounterFleet Fleet;
        public BattleSave Battle;

        internal DialogueRequest Request { get; private set; }
        internal DialogueSession Session { get; private set; }
        internal List<(Speech line,string answer)> Transcript { get; private set; }

        EncounterSave(DialogueRequest request, Stage stage)
        {
            this.stage = stage;
            Group = request.Group;
            Cyborg = request.Cyborg;
            Context = request.Context;
            Position = request.Position;
            Ships = request.Ships;
            Fleet = request.Fleet;
            if (request.Orbit is { } site)
            {
                hasOrbit = true;
                planet = site.planet;
                moon = site.moon;
            }
        }

        internal static EncounterSave Incoming(DialogueRequest request, float seconds = 0) =>
            new(request, request.ShowPlanetEncounter ? Stage.Orbit : Stage.Incoming) { Seconds = seconds };

        internal static EncounterSave Capture(DialogueScene scene, MeleeBattle fight = null)
        {
            var session = scene.Session;
            if (scene.Battle != null)
                return new EncounterSave(session.Request,Stage.Battle) { Battle = scene.Battle.Capture(fight) };

            return new EncounterSave(session.Request,Stage.Speaking) {
                Line = session.LineIndex, Answers = session.Answers, Rolls = session.Rolls,
                Seconds = scene.Replaying ? 0 : scene.Seconds, Paused = scene.Paused
            };
        }

        internal bool Restore(PlayerProfile profile)
        {
            if (string.IsNullOrEmpty(Group) || !Enum.IsDefined(typeof(EncounterContext),Context) ||
                Ships < 1 || Fleet?.Valid(profile,Group) == false) return false;
            if (Fleet?.Present == false) Fleet = null;
            StarSystem system = null;
            // Older saves recorded the address only during the approach.
            if (hasOrbit || InOrbit)
            {
                var star = StarCatalog.Find(profile.CurrentStar);
                if (star == null || profile.Docked || StarCatalog.Position(star) != Position ||
                    !float.IsFinite(Seconds) || Seconds < 0) return false;
                system = StarSystem.Read(star.asset);
                if ((uint)planet >= system.planets.Length || moon < -1 || moon >= system.planets[planet].moons.Length)
                    return false;
            }
            Request = new DialogueRequest(Group,Context,Position,Cyborg,Ships,Fleet?.Survivors(profile),Fleet,
                system == null ? null : (system,planet,moon),approach:InOrbit);
            // A captain saved on the old station approach goes straight to the hail.
            if (InOrbit && !Request.ShowPlanetEncounter) stage = Stage.Incoming;
            if (stage == Stage.Battle)
            {
                if (Battle?.Valid(profile,Request) != true) return false;
                Session = new DialogueSession(profile,Request,null,this);
                return true;
            }
            Battle = null;
            // Delay the opening script and any random draws until play resumes.
            if (stage == Stage.Incoming || InOrbit) return DialogueBook.Load(Group);
            if (stage != Stage.Speaking || Line < 0 || !float.IsFinite(Seconds) || Seconds < 0 ||
                Answers == null || Rolls == null || Rolls.Exists(roll => roll < 0)) return false;
            Session = new DialogueSession(profile,Request,null,this);

            Transcript = new();
            // Rebuild the transcript without delivering log events, replaying
            // audio, or applying the transaction to the captain a second time.
            void Advance()
            {
                Transcript.Add((Session.Current,null));
                Session.Advance();
            }
            foreach (string answer in Answers)
            {
                while (Session.Current != null) Advance();
                int index = 0;
                while (index < Session.Choices.Count && Session.Choices[index].Id != answer) index++;
                if (index == Session.Choices.Count) return false;
                Transcript.Add((null,Session.Choices[index].Text));
                Session.Choose(index);
            }
            if (Line > Session.Lines.Count) return false;
            for (int i = 0; i < Line; ++i) Advance();
            return Session.FinishReplay() && (Session.Current != null || Session.Choices.Count != 0);
        }
    }
}
