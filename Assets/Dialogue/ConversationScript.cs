using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;

namespace UQM.Dialogue
{
    // Local adapter for the generated callbacks in Scripts/. A script is created
    // afresh for every encounter, including two successive calls to the same race.
    abstract partial class ConversationScript
    {
        protected const int ARILOU_SHIP = FleetId.Arilou, CHMMR_SHIP = FleetId.Chmmr, HUMAN_SHIP = FleetId.Earthling,
            ORZ_SHIP = FleetId.Orz, PKUNK_SHIP = FleetId.Pkunk, SHOFIXTI_SHIP = FleetId.Shofixti,
            SPATHI_SHIP = FleetId.Spathi, SUPOX_SHIP = FleetId.Supox, THRADDASH_SHIP = FleetId.Thraddash,
            UTWIG_SHIP = FleetId.Utwig, YEHAT_SHIP = FleetId.Yehat, DRUUGE_SHIP = FleetId.Druuge,
            UMGAH_SHIP = FleetId.Umgah, ZOQFOTPIK_SHIP = FleetId.ZoqFotPik, SYREEN_SHIP = FleetId.Syreen,
            YEHAT_REBEL_SHIP = FleetId.Rebels, NUM_AVAILABLE_RACES = FleetId.Rebels + 1;
        protected const int SET_ALLIED = 0, SET_NOT_ALLIED = -1, CHECK_ALLIANCE = -2,
            REMOVE_BUILT = -3, ESCORT_WORTH = -4, SPHERE_TRACKING = -6,
            ESCORTING_FLAGSHIP = -7, FEASIBILITY_STUDY = -8, GOOD_GUY = 1;
        protected const int START_YEAR = 2155, YEARS_TO_KOHRAH_VICTORY = 4, SOL_X = 1752, SOL_Y = 1450,
            THRADDASH_BODY_THRESHOLD = 25, CREW_EXPENSE_THRESHOLD = 1000, BIO_CREDIT_VALUE = 2;
        protected const int GLOBAL_PLAYER_NAME = -1000000, GLOBAL_SHIP_NAME = -999999,
            CYBORG_ENABLED = 1, IN_INTERPLANETARY = 1, IN_LAST_BATTLE = 2, WON_LAST_BATTLE = 3,
            CHECK_RESTART = 256;
        protected const int PLANET_LANDER = 0, FUSION_THRUSTER = 1, TURNING_JETS = 2,
            CREW_POD = 3, STORAGE_BAY = 4, FUEL_TANK = 5, HIGHEFF_FUELSYS = 6, DYNAMO_UNIT = 7,
            SHIVA_FURNACE = 8, GUN_WEAPON = 9, BLASTER_WEAPON = 10, CANNON_WEAPON = 11,
            TRACKING_SYSTEM = 12, ANTIMISSILE_DEFENSE = 13, BOMB_MODULE_0 = 14,
            BOMB_MODULE_1 = 15, BOMB_MODULE_2 = 16, BOMB_MODULE_3 = 17, BOMB_MODULE_4 = 18,
            BOMB_MODULE_5 = 19, EMPTY_SLOT = 20, NUM_BOMB_MODULES = Supplies.BombSlots, NUM_DRIVE_SLOTS = 11,
            NUM_JET_SLOTS = 8, NUM_MODULE_SLOTS = 16, NUM_ELEMENT_CATEGORIES = 8,
            FUEL_RESERVE = 1000, FUEL_TANK_CAPACITY = 5000, HEFUEL_TANK_CAPACITY = 10000,
            FUEL_TANK_SCALE = 100, STORAGE_BAY_CAPACITY = 500, CREW_POD_CAPACITY = 50,
            MODULE_COST_SCALE = 50, RADIOACTIVE = 6, UNDEFINED_DELTA = 0x7fff,
            BIOLOGICAL_DISASTER = 0, EARTHQUAKE_DISASTER = 1, LIGHTNING_DISASTER = 2, LAVASPOT_DISASTER = 3;
        protected const int PORTAL_SPAWNER_DEVICE = 0, TALKING_PET_DEVICE = 1, UTWIG_BOMB_DEVICE = 2,
            SUN_EFFICIENCY_DEVICE = 3, ROSY_SPHERE_DEVICE = 4, AQUA_HELIX_DEVICE = 5,
            CLEAR_SPINDLE_DEVICE = 6, ULTRON_0_DEVICE = 7, ULTRON_1_DEVICE = 8,
            ULTRON_2_DEVICE = 9, ULTRON_3_DEVICE = 10, MAIDENS_DEVICE = 11,
            UMGAH_HYPERWAVE_DEVICE = 12, BURVIX_HYPERWAVE_DEVICE = 13,
            TAALO_PROTECTOR_DEVICE = 17, EGG_CASING0_DEVICE = 18, EGG_CASING1_DEVICE = 19,
            EGG_CASING2_DEVICE = 20, SYREEN_SHUTTLE_DEVICE = 21, VUX_BEAST_DEVICE = 22,
            DESTRUCT_CODE_DEVICE = 23, URQUAN_WARP_DEVICE = 24, ARTIFACT_2_DEVICE = 25,
            ARTIFACT_3_DEVICE = 26, NUM_DEVICES = 28;
        protected static IReadOnlyList<int> ElementWorth => Minerals.Prices;
        protected int[] ModuleCost => story.prices;
        protected int CrewCost { get => story.crewCost; set => story.crewCost = value; }
        protected int Activity, GroupRef, Flags, Hostiles, InstantVictory;
        protected float SpeechVolume => TitleSettings.Current.EffectsVolume;
        protected DateTime Date => profile.Clock.Date;
        protected string assembled;
        protected Stores Ship;
        // The gauges can show a transaction before the whole conversation is committed.
        internal (int minerals, int ru) Cargo => (Ship.TotalElementMass, Ship.ResUnits);

        // The bridge and profile can show purchases during the call without
        // writing to the captain or replaying a transaction on load.
        internal (Supplies ship, int credits) PreviewTrade()
        {
            var preview = new Supplies { ShipName = Ship.ShipName, Fleet = profile.Ship.Fleet, Assault = profile.Quests.Assault };
            Ship.Apply(preview);
            return (preview, story.Credits);
        }

        protected readonly List<Escort> Escorts = new();
        readonly HashSet<int> disabled = new();
        PlayerProfile profile;
        DialogueSession session;
        CampaignState story;
        QuestBook stagedQuests;
        int location, battle;
        string specificGroup;

        protected abstract void Initialize();
        protected abstract void Intro();
        protected virtual void After() { }

        internal void Begin(DialogueSession owner, DialogueRequest request)
        {
            session = owner;
            profile = owner.Profile;
            story = profile.Story.Snapshot();
            // comm.c reveals the speaker's sphere when establishing contact.
            if (AlienRegion.ForChannel(request.Group) is { } speaker &&
                !(speaker.Race == FleetId.UrQuan && request.Context == EncounterContext.EarthProbe))
                story.Track(speaker.Race);
            Ship = new Stores(profile, request.Position);
            foreach (var escort in profile.Ship.Fleet)
                Escorts.Add(new Escort { Type = escort.Type, Crew = escort.Crew, Fwiffo = escort.Fwiffo,
                    Bay = escort.Bay });
            var context = request.Context;
            location = (int)context & 0xf0;
            Activity = context switch {
                EncounterContext.FinalBattle => IN_LAST_BATTLE, EncounterContext.Outtakes => WON_LAST_BATTLE,
                EncounterContext.Space => 0, _ => IN_INTERPLANETARY
            };
            specificGroup = context switch {
                EncounterContext.EarthProbe => "URQUAN_PROBE_GRPOFFS0",
                EncounterContext.Colony => "COLONY_GRPOFFS0",
                EncounterContext.SaMatra => "SAMATRA_GRPOFFS0", _ => null
            };
            GroupRef = specificGroup == null ? 0 : 1;
            Hostiles = context == EncounterContext.AfterGuards || story.Gone(FleetId.Umgah) && request.Group == "talkingpet" ? 0 : 1;
            Flags = request.Cyborg ? CYBORG_ENABLED : 0;
            if (context == EncounterContext.Pluto && Read("FOUND_PLUTO_SPATHI") == 0)
                Write("FOUND_PLUTO_SPATHI", 1);
            if (context == EncounterContext.EarthProbe && request.Group == "ilwrath")
                Write("PROBE_ILWRATH_ENCOUNTER", 1);
            if (context == EncounterContext.SunDevice && request.Group == "chmmr" &&
                Read("SUN_DEVICE_ON_SHIP") != 0) Write("CHMMR_EMERGING", 1);
            if (request.Group == "talkingpet")
            {
                if (context == EncounterContext.SaMatra) Write("READY_TO_CONFUSE_URQUAN", 1);
                else if (story.PetAboard && context == EncounterContext.Space)
                {
                    Write("SHIP_TO_COMPEL",profile.Quests.Pet.CheckNearbyShip() ? 1 : 0);
                }
            }
            if (request.Group == "starbase" && Read("STARBASE_MONTH") == 0)
            {
                Write("STARBASE_MONTH", Date.Month);
                Write("STARBASE_DAY", Date.Day);
            }
            int upgrades = (int)profile.Ship.Upgrades;
            Write("LANDER_SHIELDS", upgrades & 15);
            Write("IMPROVED_LANDER_SPEED", upgrades >> 4 & 1);
            Write("IMPROVED_LANDER_CARGO", upgrades >> 5 & 1);
            Write("IMPROVED_LANDER_SHOT", upgrades >> 6 & 1);
            Initialize();
            battle = 0; // comm.c clears the attack prompt on HAIL.
            Intro();
        }

        internal DialogueOutcome Commit()
        {
            After();
            if ((Activity & CHECK_RESTART) != 0) return DialogueOutcome.Surrender;
            if (session.Request.Context == EncounterContext.Outtakes) return DialogueOutcome.Peace;
            if (story.CampaignLost && session.Request.Group == "kohrah") return DialogueOutcome.Defeat;
            Ship.Apply(profile.Ship);
            profile.Ship.Fleet = Escorts.ToArray();
            profile.Ship.Upgrades = (LanderUpgrade)(Read("LANDER_SHIELDS") |
                Read("IMPROVED_LANDER_SPEED") << 4 | Read("IMPROVED_LANDER_CARGO") << 5 |
                Read("IMPROVED_LANDER_SHOT") << 6);
            profile.CommitStory(story);
            if (story.Hypnotized) return DialogueOutcome.Compelled;
            if (session.Request.Group == "talkingpet" && session.Request.Context == EncounterContext.FinalBattle &&
                session.Request.Cyborg)
            {
                // comm.c skips the special assault for a computer-controlled captain.
                profile.Quests.Assault.Win();
                return DialogueOutcome.Victory;
            }
            if (InstantVictory != 0) return DialogueOutcome.Victory;
            return battle != 0 ? DialogueOutcome.Battle : DialogueOutcome.Peace;
        }

        protected int Read(string key) => key switch {
            "BATTLE_SEGUE" => battle, "GLOBAL_FLAGS_AND_DATA" => location,
            // Withdrawing leaves the Starbase under attack. Other Avenger
            // contacts must still use their own dialogue and combat rules.
            "PROBE_ILWRATH_ENCOUNTER" when session.Request.Group == "ilwrath" &&
                session.Request.Context != EncounterContext.EarthProbe => 0,
            "FOUND_PLUTO_SPATHI" when session.Request.Group == "spathi" &&
                session.Request.Context != EncounterContext.Pluto && story[key] == 1 => 0,
            "ARILOU_SPACE_SIDE" when session.Request.Context == EncounterContext.ArilouHome ||
                session.Request.Group == "arilou" && session.Request.Context == EncounterContext.Home => 2,
            "URQUAN_PROBE_GRPOFFS0" or "COLONY_GRPOFFS0" or "SAMATRA_GRPOFFS0" => key == specificGroup ? 1 : 0,
            _ => story[key]
        };

        protected void Write(string key, int value)
        {
            if (key == "BATTLE_SEGUE") battle = value;
            else if (key == "GLOBAL_FLAGS_AND_DATA") location = value;
            else story[key] = value;
        }

        protected void Schedule(string id, int months, int days, int years) =>
            (stagedQuests ??= new QuestBook(profile,story)).Clock.Schedule(id,months,days,years);
        protected static int Word(int lo, int hi) => LowByte(lo) | LowByte(hi) << 8;
        protected static int LowWord(int x) => x & 65535;
        protected static int LowByte(int x) => x & 255;
        protected static int HighByte(int x) => (x >> 8) & 255;
        protected int RandomValue() => session.Roll();
        protected bool Enabled(int id) => !disabled.Contains(id);
        protected void Disable(int id) => disabled.Add(id);
        protected string Text(int id) => session.Book[id].Text;
        protected string Alliance(int first)
        {
            int variant = Read("NEW_ALLIANCE_NAME");
            // first + 4 is the Empire suffix. The fifth name is appended
            // separately, with the case and punctuation for this conversation.
            if (variant == 4) return session.Book.Find("name_5").Text;
            return Text(first + variant) + (variant == 3 ? Ship.CommanderName + Text(first + 4) : "");
        }

        protected void OfferRussian(int index, Action<int> callback)
        {
            // Reconstruct a committed answer even if the player switched to
            // English before loading. Never expose it as a new English choice.
            if (GameLanguage.Russian || session.ReplayingAnswer(index)) Offer(index, callback);
        }

        protected void Offer(int index, Action<int> callback, string message = null)
        {
            if (index != 0 && Enabled(index))
                session.AddChoice(index, message ?? Text(index), callback);
        }

        protected void Say(int index, int actor = 0)
        {
            if (index == GLOBAL_PLAYER_NAME) session.Append(Ship.CommanderName);
            else if (index == GLOBAL_SHIP_NAME) session.Append(Ship.ShipName);
            else if (index > 0) session.AddPhrase(index, actor);
        }
        protected void Splice(int index) => session.AddPhrase(index, 0, true);
        protected void Number(int number, string format) => session.Number(number, format == "%03d");
        protected void Palette(int index) => session.SetPalette(index);
        protected void MindEffect() => session.MindEffect = true;
        protected void Segue(int track) => session.Segue(track);
        protected void Animate(int on) => session.Animate(on != 0);

        protected int ActivateStarShip(int race, int command)
        {
            int type = (int)AlienRegion.All[race].Hull;
            switch (command)
            {
                case SET_ALLIED: story.Ally(race, true); return 1;
                case SET_NOT_ALLIED: story.Ally(race, false); return 1;
                case CHECK_ALLIANCE: return story.Allied(race) ? GOOD_GUY : 0;
                case REMOVE_BUILT: return Escorts.RemoveAll(e => e.Type == type);
                case ESCORT_WORTH:
                    int worth = 0;
                    foreach (var e in Escorts) worth += Melee.Fleet.CostRU((Melee.Hull)e.Type);
                    return worth;
                case SPHERE_TRACKING:
                    if (story.Gone(race)) return 0;
                    story.Track(race);
                    return 1;
                case ESCORTING_FLAGSHIP: return Escorts.Exists(e => e.Type == type) ? 1 : 0;
                case FEASIBILITY_STUDY: return 12 - Escorts.Count;
            }
            int count = Math.Min(command, 12 - Escorts.Count);
            for (int i = 0; i < count; i++)
                Escorts.Add(new Escort { Type = type, Crew = Melee.Fleet.Stats[type].Crew });
            return count;
        }

        protected void SetLastCrew(int race, int crew)
        {
            int type = (int)AlienRegion.All[race].Hull;
            var escort = Escorts.FindLast(e => e.Type == type);
            if (escort == null) return;
            escort.Crew = Math.Clamp(crew, 0, escort.Stats.MaxCrew);
            if (race == SPATHI_SHIP && session.Request.Context == EncounterContext.Pluto)
                escort.Fwiffo = true;
        }

        protected void DeltaSISGauges(int crew, int fuel, int ru)
        {
            if (crew != UNDEFINED_DELTA) Ship.CrewEnlisted = Math.Clamp(Ship.CrewEnlisted + crew, 0, Ship.CrewCapacity);
            if (fuel != UNDEFINED_DELTA) Ship.FuelOnBoard = Math.Clamp(Ship.FuelOnBoard + fuel, 0, Ship.Capacity);
            if (ru != UNDEFINED_DELTA) Ship.ResUnits = Math.Max(0, Ship.ResUnits + ru);
        }

        // Preserve original slot sentinel values and copy semantics during
        // rescue negotiations. Only an accepted offer changes the real ship.
        protected sealed class Stores
        {
            public int NumLanders, FuelOnBoard, CrewEnlisted, TotalBioMass, TotalElementMass, ResUnits, log_x, log_y;
            public string CommanderName, ShipName;
            public int[] DriveSlots, JetSlots, ModuleSlots, ElementAmounts;
            int Count(int part) => Array.FindAll(ModuleSlots, x => x == part).Length;
            public int CrewCapacity => CREW_POD_CAPACITY * Count(CREW_POD);
            public int Capacity => FUEL_RESERVE + FUEL_TANK_CAPACITY * Count(FUEL_TANK) +
                HEFUEL_TANK_CAPACITY * Count(HIGHEFF_FUELSYS);

            public Stores(PlayerProfile p, Vector2Int position)
            {
                var s = p.Ship;
                CommanderName = p.CaptainName;
                ShipName = s.ShipName;
                log_x = position.x;
                log_y = position.y;
                NumLanders = s.Landers;
                FuelOnBoard = s.Fuel;
                CrewEnlisted = s.Crew;
                TotalBioMass = s.Bio;
                TotalElementMass = s.Minerals;
                ResUnits = s.ResourceUnits;
                DriveSlots = Array.ConvertAll(s.DriveSlots, on => on ? FUSION_THRUSTER : EMPTY_SLOT);
                JetSlots = Array.ConvertAll(s.JetSlots, on => on ? TURNING_JETS : EMPTY_SLOT + 1);
                ModuleSlots = Array.ConvertAll(s.ModuleSlots, m => m == Module.Empty ? EMPTY_SLOT + 2 : (int)m);
                ElementAmounts = (int[])s.ByCategory.Clone();
            }

            public Stores Copy()
            {
                var copy = (Stores)MemberwiseClone();
                copy.DriveSlots = (int[])DriveSlots.Clone();
                copy.JetSlots = (int[])JetSlots.Clone();
                copy.ModuleSlots = (int[])ModuleSlots.Clone();
                copy.ElementAmounts = (int[])ElementAmounts.Clone();
                return copy;
            }

            public void Apply(Supplies s)
            {
                s.DriveSlots = Array.ConvertAll(DriveSlots, v => v < EMPTY_SLOT);
                s.JetSlots = Array.ConvertAll(JetSlots, v => v < EMPTY_SLOT);
                // The ten fixed sections are mounted together by FlagshipModel.
                // Keep them out of the inventory of removable modules.
                s.ModuleSlots = Array.ConvertAll(ModuleSlots, v => v < BOMB_MODULE_0 ? (Module)v : Module.Empty);
                s.ByCategory = ElementAmounts;
                s.Landers = Math.Clamp(NumLanders, 0, 10);
                s.Fuel = Math.Clamp(FuelOnBoard, 0, s.FuelCapacity);
                s.Crew = Math.Clamp(CrewEnlisted, 0, s.CrewCapacity);
                s.Minerals = TotalElementMass;
                s.Bio = TotalBioMass;
                s.ResourceUnits = ResUnits;
            }
        }
    }
}
