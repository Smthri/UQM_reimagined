using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Melee;
using UQM.PlanetSurface;
using UQM.SolarSystem;

namespace UQM.Dialogue
{
    [Serializable]
    internal sealed class BattleSave
    {
        public bool InDuel;
        public int Remaining, EnemyCrew, EscortIndex;
        public int[] Generators;
        public MeleeSave Match;

        public bool Valid(PlayerProfile profile, DialogueRequest request)
        {
            var fleet = ContactBattle.Opposition(profile,request,Remaining);
            if ((int)fleet.type < 0 || Remaining < 1 || Remaining > fleet.count ||
                EnemyCrew < 1 || EnemyCrew > Fleet.StatsFor(fleet.type).MaxCrew) return false;
            if (fleet.type == Hull.SaMatra && (Generators?.Length != Fortress.Count ||
                Array.Exists(Generators,hp => hp < 0 || hp > Fortress.HitPoints))) return false;
            if (!InDuel) return true;
            var escorts = profile.Ship.Fleet;
            if (EscortIndex < -1 || EscortIndex >= escorts.Length || Match == null) return false;
            if (EscortIndex >= 0 && (escorts[EscortIndex].Crew == 0 ||
                Match.Player?.hull != (Hull)escorts[EscortIndex].Type)) return false;
            return Match.ValidMatch(EscortIndex == -1 ? profile.Ship : null,fleet.type);
        }
    }

    // One returnable encounter, possibly several escorts and several defenders.
    // The homeworld fleets are inexhaustible in UQM. Winning one such skirmish
    // does not remove the homeworld's guard or grant story rewards.
    sealed class ContactBattle
    {
        readonly DialogueSession session;
        readonly (World world, bool shielded)? planet;
        Hull opponent;
        readonly bool remnants;
        public Fortress Target { get; }
        Escort deployed;
        public int Remaining { get; private set; }
        public int EnemyCrew { get; private set; }
        public EscortDuel Duel { get; private set; }
        public Hull EnemyType => opponent;
        public ShipStats Opponent => Fleet.StatsFor(opponent);
        public bool Won => Remaining == 0 && !Lost;
        public bool Lost { get; private set; }
        // Patrols persist their own survivors. A finite orbital force and
        // the fortress have no patrol to resume after a loss or a reload.
        public bool SaveDeployment { get; }
        public bool CanBreakContact => session.Request.Group != "ilwrath";
        public Escort[] Escorts => session.Profile.Ship.Fleet;
        internal static (Hull type, int count, bool remnants) Opposition(PlayerProfile profile,
            DialogueRequest request, int remaining)
        {
            // gensam.c sends three alternating pairs after the Dnyarri's diversion.
            bool remnants = request.Fleet == null && request.Group == "urquan" && request.Context == EncounterContext.SaMatra &&
                profile.Quests.Assault.Diverted;
            var type = request.Group switch {
                "ilwrath" when request.Context == EncounterContext.EarthProbe => Hull.DamagedAvenger,
                "talkingpet" when request.Context == EncounterContext.FinalBattle => Hull.SaMatra,
                "urquan" when remnants && remaining % 2 == 1 => Hull.Marauder,
                // gensam.c keeps the Ur-Quan channel at the fortress even
                // when the Kohr-Ah have taken over its undiverted garrison.
                "urquan" when request.Context == EncounterContext.SaMatra && request.Fleet == null &&
                    !remnants && profile.Quests.War.Frenzy => Hull.Marauder,
                _ => AlienRegion.ForChannel(request.Group)?.Hull ?? (Hull)(-1)
            };
            bool guard = request.Context == EncounterContext.GuardedSite;
            int count = request.Group switch {
                "talkingpet" when type != Hull.SaMatra => 10,
                "urquan" when remnants => 6,
                "orz" when guard => 14,
                "druuge" when guard => 5,
                "mycon" when guard && profile.Quests.Ambush.Lured => 5,
                _ => request.Ships
            };
            return (type,count,remnants);
        }

        // UQM's BATTLE_PLANET follows the primary. In the remake a guarded
        // moon has its own globe. Stations and the Sa-Matra orbit their host.
        static (World world, bool shielded)? BattlePlanet(DialogueSession session)
        {
            if (session.Request.Orbit is not { } site) return null;
            var system = site.star as StarSystem ?? StarSystem.Read(site.star.asset);
            var primary = system.planets[site.planet];
            int moon = site.moon;
            if (moon >= 0 && primary.moons[moon].typeId >= 254) moon = -1;
            var world = moon < 0 ? primary : primary.moons[moon];
            return (world,session.Profile.Quests.Shielded(system.id,site.planet,moon,world.shielded));
        }

        public ContactBattle(DialogueSession session, BattleSave saved = null)
        {
            this.session = session;
            planet = BattlePlanet(session);
            var request = session.Request;
            var fleet = Opposition(session.Profile,request,saved?.Remaining ?? 0);
            opponent = fleet.type;
            if ((int)opponent < 0) throw new ArgumentException("Unknown hostile group " + request.Group);
            remnants = fleet.remnants;
            SaveDeployment = request.Fleet == null && (fleet.count > 1 || opponent == Hull.SaMatra);
            Remaining = saved?.Remaining ?? fleet.count;
            EnemyCrew = saved?.EnemyCrew ??
                (request.Context == EncounterContext.Pluto || request.Group == "shofixti" ? 1 : Opponent.Crew);
            if (opponent == Hull.SaMatra)
            {
                Target = new Fortress();
                if (saved != null)
                {
                    for (int i = 0; i < Fortress.Count; ++i)
                        Target.Nodes[i] = new Shot { hp = saved.Generators[i] };
                    Target.Update();
                }
            }
            if (saved?.InDuel != true) return;
            if (saved.EscortIndex < 0) DeployFlagship();
            else Deploy(Escorts[saved.EscortIndex]);
            Duel.Saved = saved.Match;
        }

        // The fleet retains pre-deployment crews until Resolve credits this
        // round. The index distinguishes two escorts with identical hulls.
        internal BattleSave Capture(MeleeBattle fight)
        {
            var match = fight ? fight.Capture() : Duel?.Saved;
            return new BattleSave {
                InDuel = match != null, Remaining = Remaining, EnemyCrew = EnemyCrew,
                EscortIndex = Array.IndexOf(Escorts,deployed), Match = match,
                Generators = Target == null ? null :
                    Array.ConvertAll(Target.Nodes,node => Math.Max(0,node?.hp ?? Fortress.HitPoints))
            };
        }

        public void Deploy(Escort escort)
        {
            if (Duel != null || Won || Lost || escort == null || escort.Crew <= 0 || Array.IndexOf(Escorts,escort) < 0) return;
            deployed = escort;
            Duel = new EscortDuel { Player = escort.Type, Enemy = (int)opponent,
                Crew = escort.Crew, Opponents = EnemyCrew, Target = Target, Planet = planet, CanWithdraw = CanBreakContact };
        }

        public void DeployFlagship()
        {
            if (Duel != null || Won || Lost) return;
            var ship = session.Profile.Ship;
            Duel = new EscortDuel { Player = (int)Hull.Flagship, Enemy = (int)opponent,
                Crew = ship.BattleStats.Crew, Opponents = EnemyCrew, Loadout = ship, Target = Target,
                Planet = planet, CanWithdraw = CanBreakContact };
        }

        public void Resolve()
        {
            if (Duel == null || !Duel.Closed) throw new InvalidOperationException("No completed duel");
            if (Duel.Loadout != null)
            {
                // The pilot is the extra crew point shown in combat.
                Lost = Duel.Crew == 0;
                if (!Lost) Duel.Loadout.Crew = Duel.Crew - 1;
            }
            else if ((deployed.Crew = Duel.Crew) == 0)
            {
                var survivors = new List<Escort>(Escorts);
                survivors.Remove(deployed);
                session.Profile.Ship.Fleet = survivors.ToArray();
            }
            EnemyCrew = Duel.Opponents;
            if (EnemyCrew == 0)
            {
                session.Profile.Ship.ResourceUnits += Duel.SalvageRU;
                Remaining--;
                if (remnants) opponent = Remaining % 2 == 1 ? Hull.Marauder : Hull.Dreadnought;
                EnemyCrew = Remaining == 0 ? 0 : Opponent.Crew;
                if (opponent == Hull.Torch && session.Profile.Story["THRADD_MANNER"] == 0)
                    session.Profile.Story["THRADDASH_BODY_COUNT"] = Math.Min(25,
                        session.Profile.Story["THRADDASH_BODY_COUNT"] + 1);
            }
            Duel = null;
            deployed = null;
        }

        public DialogueRequest? Victory()
        {
            if (!Won) throw new InvalidOperationException("The guard is still present");
            var story = session.Profile.Story;
            var quests = session.Profile.Quests;
            var r = session.Request;
            bool guard = r.Context == EncounterContext.GuardedSite;
            switch (r.Group)
            {
                case "urquan" when remnants:
                    bool allies = quests.Yehat.CheckReinforcements();
                    return new DialogueRequest(allies ? "yehatrebels" : "talkingpet",
                        EncounterContext.FinalBattle,r.Position,r.Cyborg);
                case "talkingpet" when Target != null:
                    quests.Assault.Win();
                    break;
                case "talkingpet":
                    return r.AtSameSite("talkingpet",EncounterContext.AfterGuards);
                case "ilwrath" when opponent == Hull.DamagedAvenger:
                    quests.Starbase.RepelAttack();
                    return r.AtSameSite("commander",EncounterContext.Home);
                case "kohrah" when session.Profile.CurrentStar == 293 && quests.Rescue.UnderAttack:
                    return r.AtSameSite("zoqfotpik",EncounterContext.Home);
                case "orz" when guard: story["TAALO_UNPROTECTED"] = 1; break;
                case "druuge" when guard: quests.Bomb.DefeatAmbush(); break;
                case "mycon" when guard: quests.SunDevice.DefeatGuards(); break;
                case "shofixti":
                    quests.Shofixti.SurvivorLost();
                    break;
            }
            return null;
        }
    }
}
