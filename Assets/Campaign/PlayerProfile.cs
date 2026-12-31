using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UQM.Dialogue;
using UQM.Hyperspace;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;

namespace UQM.Campaign
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class PlayerProfile
    {
        public static PlayerProfile Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ClearSelection() => Current = null;

        internal static PlayerProfile EnterGame(bool allowSurface = true)
        {
            if (Current != null) return Current;
            foreach (var file in SavedGames())
            {
                var profile = ReadSlot(file);
                if (profile != null && (allowSurface || profile.pendingSurvey == null) && profile.PendingEncounter == null) return Current = profile;
            }
            return Current = Load(DefaultPath);
        }

        // Direct editor previews have temporary checkpoints. Give each one a
        // distinct captain so Save game cannot replace Zelnick's manual slot.
        static PlayerProfile Preview(string scene, string captain)
        {
            var profile = new PlayerProfile(Path.Combine(Application.temporaryCachePath, scene + "Preview.json"));
            profile.data.CaptainName = captain;
            return profile;
        }

        internal static PlayerProfile EnterSurface()
        {
            var profile = EnterGame();
            if (!profile.Docked && !profile.Transit.Active) return profile;
            return Current = Preview("Surface", GameLanguage.Text("Surface test", "Посадка (тест)"));
        }

        internal static PlayerProfile EnterStation()
        {
            if (Current != null) return Current;
            var test = Preview("Starbase", GameLanguage.Text("Starbase test", "База (тест)"));
            test.Story["STARBASE_AVAILABLE"] = test.Story["PROBE_MESSAGE_DELIVERED"] = 1;
            test.Ship.ResourceUnits = 2500;
            test.Dock();
            return Current = test;
        }

        public bool Docked => data.Docked;
        internal EncounterSave PendingEncounter => data.Encounter?.Present == true ? data.Encounter : null;
        internal EncounterSave ResumeEncounter()
        {
            var saved = PendingEncounter;
            data.Encounter = null;
            return saved;
        }

        internal string ResumeScene => PendingEncounter?.InOrbit == true ? PlanetEncounterScene.SceneName :
            PendingEncounter != null ? "Dialogue" : Docked ? "Starbase Menu" :
            Transit.Active ? (Transit.Quasi ? "QuasiSpace" : "Hyperspace") :
            pendingSurvey != null ? "Planet Surface" : "Solar System";

        Survey pendingSurvey;
        internal Survey ResumeSurface(out SurfaceSave state)
        {
            state = data.Surface;
            data.Surface = null;
            var survey = pendingSurvey;
            pendingSurvey = null;
            return survey;
        }

        // Direct Play in either travel scene gets its own pilot. Never
        // move a docked or in-system captain just by opening the scene.
        internal static PlayerProfile EnterHyperspace(bool quasi)
        {
            if (Current?.Transit.Active == true && Current.Transit.Quasi == quasi) return Current;
            var test = quasi ? Preview("QuasiSpace", GameLanguage.Text("QuasiSpace test", "Квазиполёт")) :
                Preview("Hyperspace", GameLanguage.Text("HyperSpace test", "Полёт (тест)"));
            test.Transit = quasi ? HyperFlight.ThroughPortal(HyperFlight.Gate) : HyperFlight.Depart(StarCatalog.Sol);
            return Current = test;
        }

        // Commit the destination before fading away.
        public HyperFlight Transit { get => data.Transit; internal set => data.Transit = value; }
        public SystemPatrolState Patrols { get => data.Patrols; set => data.Patrols = value; }
        public HyperEncounters Encounters => data.Encounters ??= new();
        internal bool Arriving { get; set; }

        // The remake gives the captain time to escape other fleets after a
        // victory. Only flight steps spend this time, even across a system jump.
        const double FleetGraceSeconds = 5;
        internal bool FleetGraceActive => data.FleetGrace > 0;
        internal void FleetDefeated() => data.FleetGrace = FleetGraceSeconds;

        internal void AdvanceFleetGrace(double seconds)
        {
            double remaining = data.FleetGrace - seconds;
            data.FleetGrace = remaining > 1e-10 ? remaining : 0;
        }

        // hyper.c drops HyperSpace contacts when the flagship crosses over.
        // Commit this and the device charge together with the new position.
        internal bool EnterQuasiSpace(bool useSpawner)
        {
            if (!Transit.Active || Transit.Quasi) return false;
            if (useSpawner)
            {
                if (!Quests.Portal.HasSpawner || Ship.Fuel < QuasiSpace.SpawnerCost) return false;
            }
            else if (!Quests.Portal.GateOpen || !Transit.InRange(HyperFlight.Gate)) return false;

            var previous = (data.Encounters, Ship.Fuel, Story["USED_BROADCASTER"], Story["BROADCASTER_RESPONSE"]);
            if (useSpawner) Ship.Fuel -= QuasiSpace.SpawnerCost;
            data.Encounters = new();
            Story["USED_BROADCASTER"] = Story["BROADCASTER_RESPONSE"] = 0;
            if (ChangeSpace(HyperFlight.ThroughPortal(HyperFlight.Gate, Transit.Heading))) return true;
            (data.Encounters, Ship.Fuel, Story["USED_BROADCASTER"], Story["BROADCASTER_RESPONSE"]) = previous;
            return false;
        }

        // The dialogue checkpoint saves this relocation together with fuel,
        // the lost days and PLAYER_HYPNOTIZED.
        internal void WakeInHyperspace(Vector2Int coordinates)
        {
            CurrentStar = -1;
            Flight = default;
            Transit = new HyperFlight {
                Active = true, Position = coordinates, Course = HyperFlight.Manual, Departure = HyperFlight.Manual
            };
            Encounters.Groups.RemoveAll(g => g.Outside(coordinates));
        }

        internal bool ChangeSpace(HyperFlight transit, int star = -1)
        {
            var previous = (Transit, CurrentStar, Flight);
            Transit = transit;
            CurrentStar = star;
            Flight = default;
            if (Save())
            {
                Arriving = star >= 0;
                return true;
            }
            (Transit, CurrentStar, Flight) = previous;
            return false;
        }

        internal void Dock()
        {
            CurrentStar = 82;
            data.Docked = true;
        }

        // A return from orbit has no conversation to checkpoint the docking.
        // Opening a docked save must never write it back over a different slot.
        internal bool DockFromOrbit()
        {
            Dock();
            if (Save()) return true;
            data.Docked = false;
            return false;
        }

        internal bool Depart()
        {
            var visit = Story["STARBASE_VISITED"];
            var previous = Flight;
            Story["STARBASE_VISITED"] = 0;
            data.Docked = false;
            Flight = new FlightState {
                Star = 82, Saved = true, FromStarbase = true, Destination = 2,
                Elapsed = previous.Star == 82 ? previous.Elapsed : 0
            };
            if (Save()) return true;
            Flight = previous;
            data.Docked = true;
            Story["STARBASE_VISITED"] = visit;
            return false;
        }

        Expedition landing;

        public CampaignClock Clock => Quests.Clock;
        public string CaptainName => data.CaptainName;
        public FlightState Flight { get => data.Flight; set => data.Flight = value; }
        public int CurrentStar
        {
            get => data.CurrentStar;
            set
            {
                data.CurrentStar = value;
                // A directly opened survey can also select a system.
                if (value >= 0) data.Transit = default;
                if (value == 82) Log.Record("mission/arrival", Clock.Days);
            }
        }
        public CaptainLog Log => data.Log;
        public QuestBook Quests { get; }
        public CampaignState Story => data.Story;

        internal void CommitStory(CampaignState next)
        {
            bool civilWar = Quests.Yehat.CivilWar;
            data.Story = next;
            if (Patrols?.Star == CurrentStar)
                Patrols.ApplyStory(Quests,rebellion:!civilWar && Quests.Yehat.CivilWar);
        }

        internal bool Deployed => landing?.Active == true;

        // Called on delivery, never when building or highlighting the response menu.
        // The caller commits this together with the rest of the encounter.
        public int RecordDialogue(string group, string phrase, Vector2Int? reportedTenths = null) =>
            Log.Record(LogCatalog.Dialogue(group, phrase), Clock.Days, reportedTenths);
        public int RecordDialogue(string group, int index, Vector2Int? reportedTenths = null) =>
            Log.Record(LogCatalog.Dialogue(group, index), Clock.Days, reportedTenths);
        public int RecordVictory() => Log.Record("mission/victory", Clock.Days);
        public Supplies Ship => data.Ship;
        public List<Visit> Visits => data.Visits;
        public List<WorldRecord> Worlds => data.Worlds;
        public readonly List<InventoryItem> Inventory = new();

        public PlayerProfile(string path = null) : this(path, new SaveData {
            Version = Version, CaptainName = DefaultName, CurrentStar = -1, Ship = new Supplies(),
            Worlds = new(), Visits = new(), Log = new(), Story = new()
        }) => Clock.Start();

        PlayerProfile(string path, SaveData data)
        {
            this.path = path ?? DefaultPath;
            this.data = data;
            Quests = new QuestBook(this);
            Ship.Assault = Quests.Assault;
        }

        public bool Install(LanderUpgrade upgrades)
        {
            if (unreadable || upgrades == LanderUpgrade.None || (upgrades & ~Supplies.AllUpgrades) != 0) return false;
            var previous = Ship.Upgrades;
            Ship.Upgrades |= upgrades;
            // The deployed lander shares Ship. Apply changes immediately and
            // let the existing return/loss checkpoint commit the expedition.
            if (landing?.Active == true || Save()) return true;
            Ship.Upgrades = previous;
            return false;
        }

        // Use the catalog address. Names repeat across systems, and moons can
        // have the same index as a planet. A planet has MoonIndex == -1.
        public Survey Visit(StarSystem star, int planet, int moon = -1)
        {
            if (landing?.Active == true) throw new InvalidOperationException("Lander is still deployed");
            var body = star.planets[planet];
            World world = moon < 0 ? body : body.moons[moon];
            var record = Worlds.Find(w => w.StarId == star.id && w.PlanetIndex == planet && w.MoonIndex == moon);
            if (record == null)
            {
                record = new WorldRecord {
                    StarId = star.id, Star = star.name, PlanetIndex = planet, MoonIndex = moon, World = world.name
                };
                Worlds.Add(record);
            }
            CurrentStar = star.id;
            Log.Survey(record, Clock.Days);
            Quests.Survey(record);
            return CreateSurvey(world, record);
        }

        Survey CreateSurvey(World world, WorldRecord record)
        {
            world.shielded = Quests.Shielded(record.StarId, record.PlanetIndex, record.MoonIndex, world.shielded);
            var survey = new Survey(world, Ship, record, this);
            var trip = landing = survey.Trip;
            foreach (var past in Visits)
                if (record.Matches(past))
                    foreach (var item in past.Gathered)
                        trip.Restore(item,pastVisit:true);

            trip.Collected += site => survey.Pending.Add(InventoryItem.From(site,trip.TakeoffRequested));
            trip.Completed += () => {
                var visit = new Visit {
                    StarId = record.StarId, PlanetIndex = record.PlanetIndex, MoonIndex = record.MoonIndex,
                    Star = record.Star, World = record.World,
                    Date = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
                    FuelCost = trip.FuelCost, Casualties = trip.Boarded - trip.Crew,
                    Lost = trip.Lost, Minerals = trip.Minerals, Bio = trip.Bio, Gathered = survey.Pending
                };
                survey.Pending = new();
                record.Target = trip.Position;
                CompleteVisit(record,visit);
            };
            return survey;
        }

        internal void CompleteVisit(WorldRecord record, Visit visit)
        {
            Visits.Add(visit);
            record.Include(visit, Inventory);
            Log.Landing(record, visit, Clock.Days);
            Quests.Landing(record, visit);
        }
    }
}
