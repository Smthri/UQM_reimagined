// Derived from The Ur-Quan Masters 0.7.0, copyright Paul Reiche and Fred Ford, 1992-2002.
// GPL-2.0-or-later. See uqm/COPYING, src/uqm/cyborg.c and ships/slylandr/slylandr.c.
using UnityEngine;
using static UQM.Melee.Hull;
using Module = UQM.PlanetSurface.Module;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        enum MoveState { Pursue, Entice, Avoid }

        readonly struct Concern
        {
            public readonly Body target;
            public readonly int turns;
            public readonly float facing;
            public readonly MoveState state;

            public Concern(Body target, int turns, float facing, MoveState state)
            {
                this.target = target;
                this.turns = Mathf.Max(1,turns);
                this.facing = facing;
                this.state = state;
            }
        }

        // intel.h WORLD_TO_TURN divides the distance by 64 world units.
        // The ship and asteroid tests both include the entire 14th bin.
        int DistanceTurns(Ship s, Body b) => (int)(Delta(s,b).magnitude / 16);
        int EnemyTurn(Ship s, Ship other) => other.phase > 0 || other.crew == 0
            ? int.MaxValue : Mathf.Max(1,DistanceTurns(s,other));

        // PlotIntercept returns the first intersecting battle frame, numbered
        // from one. A positive margin tests a square. A zero margin traces
        // the test round against the same hull as the live shot.
        int PlotIntercept(Body a, Body b, int maxTurns, float margin)
        {
            if (a is Shot shotA) maxTurns = Mathf.Min(maxTurns,Remaining(shotA));
            if (b is Shot shotB) maxTurns = Mathf.Min(maxTurns,Remaining(shotB));
            if (maxTurns <= 0) return 0;
            Vector2 start = Delta(a,b), relative = (b.velocity-a.velocity)/24;
            if (margin == 0)
            {
                float hit = Impacts.Trace(b,-start,-relative*maxTurns,Impacts.Radius(a));
                return hit <= 1 ? Mathf.Max(1,Mathf.CeilToInt(hit*maxTurns)) : 0;
            }
            float enter = 0, exit = maxTurns;
            if (!Impacts.Clip(start.x,relative.x,margin,ref enter,ref exit) ||
                !Impacts.Clip(start.y,relative.y,margin,ref enter,ref exit) || enter >= maxTurns)
                return 0;
            return (int)enter + 1;
        }

        static int Remaining(Shot q) => Mathf.CeilToInt((float)System.Math.Min(q.life,65535));

        // The cyborg uses each race descriptor's strategic weapon range for
        // pursuit and spacing, independently of the actual projectile lifetime.
        float WeaponRange(Ship s) => s.hull switch {
            Probe or Stinger => 100,
            Eluder => 300,
            Guardian => 250, Skiff => 54.5f, Broodhome or Cruiser => 1000, Mauler => 600,
            Trader => 450, XForm when s.alternate => 999.75f,
            // Only the Mycon and Umgah AI callbacks override these ranges.
            // A human pilot retains the initial race descriptor.
            Podship => s == enemy && s.crew < s.Stats.MaxCrew ? 1144 : 800,
            Nemesis => 360, Fury => 50.25f, Scout => 240, Hull.Blade => 150,
            Penetrator => 200, Torch => 225, Drone => s == enemy ? DroneRange(s) : 4000,
            Dreadnought => 400, Terminator => 66.5f, Flagship => 288, SaMatra => 0,
            _ => 50
        };

        float DroneRange(Ship drone)
        {
            // umgah_intelligence treats a feasible reverse jump as long range.
            int turns = EnemyTurn(drone,player);
            bool thrust = true;
            var stats = drone.Stats;
            int reach = (int)(stats.Weapons.secondary.range * drone.energy / 16 / Mathf.Max(1,stats.SecondaryCost));
            if (drone.secondary > 0 || reach <= turns ||
                PlanetConcern(drone,ref thrust).target != null) return 50;
            bool behind = InCone(Facing(drone.angle)+180,Bearing(Delta(drone,player)),56.25f);
            return drone.input.special || behind || turns > 6 && Maneuverability(player) <= 25 ||
                turns is >= 16 and <= 24 ? 8000 : 50;
        }

        static bool DontChase(Ship s) => s.hull == Eluder;

        // InitCyborg is recalculated after each VUX limpet.
        static int Maneuverability(Ship s)
        {
            int wait = Mathf.Min(255,s.Stats.TurnWait+s.limpets) +
                Mathf.Min(255,s.Stats.ThrustWait+s.limpets);
            return (int)(s.Speed/6) * s.Increment / (wait == 0 ? 2 : wait);
        }

        static bool UltraManeuverable(Ship s) => s.Speed == 6*s.Increment && Maneuverability(s) >= 45;

        // FIRES_FORE, RIGHT, AFT, LEFT, in that order. Entice also uses
        // the cone test from the last firing axis examined.
        static int FireArcs(Ship s)
        {
            switch (s.hull)
            {
                case Probe: case Skiff: case SaMatra: return 0;
                case Eluder: return 1 | 4;
                case Fury: return 1 | 2 | 8;
                // orz.c turret_postprocess indexes the flags by the absolute
                // turret facing, even though the cyborg then adds the bow angle.
                case Nemesis: return 1 << (Mathf.FloorToInt((45-Facing(s.turret))/90) & 3);
                case Flagship:
                    bool Gun(int slot) => s.loadout.ModuleSlots[slot] is Module.Gun or Module.Blaster or Module.Cannon;
                    return (Gun(15) || Gun(14) ? 1 : 0) | (Gun(13) ? 2 | 8 : 0) | (Gun(0) ? 4 : 0);
                default: return 1;
            }
        }

        static bool FiresTowards(Ship s, float angle, float reverseTolerance, out bool inCone)
        {
            int arcs = FireArcs(s);
            float facing = Facing(s.angle);
            inCone = InCone(facing,angle);
            for (int i = 1; i <= 8; i <<= 1, facing -= 90)
            {
                if ((arcs & i) == 0) continue;
                inCone = InCone(facing,angle);
                if (inCone && s.velocity != Vector2.zero && InCone(facing,Bearing(-s.velocity),reverseTolerance))
                    return true;
            }
            return false;
        }

        MoveState EnemyState(Ship s, Ship other, int turns)
        {
            // Of the ships carrying SEEKING_WEAPON only these can reach
            // LONG_RANGE_WEAPON. Both of our pilots have midrange weapons.
            bool pursue = other.Stats.Mass > 10 ||
                (other.hull is Broodhome or Cruiser or Podship && WeaponRange(other) >= 1000) ||
                (s.Speed < other.Speed && WeaponRange(s) < WeaponRange(other));
            if (s.hull == Probe && turns <= 6) pursue = false;
            return pursue ? MoveState.Pursue : MoveState.Entice;
        }

        Concern PlanetConcern(Ship s, ref bool canThrust)
        {
            if (!planet) return default;
            bool ultra = UltraManeuverable(s);
            int horizon = ultra ? 16 : Maneuverability(s) <= 45 ? 48 : 32;
            // Width + height of frame zero of the original large sprites.
            int bounds = s.hull switch { Probe => 28 + 45, Drone => 12 + 14, _ => 28 + 22 };
            int turns = PlotIntercept(globe,s,horizon,30+3*bounds);
            if (turns == 0) return default;
            if (turns > 1 || PlotIntercept(globe,s,1,35+bounds) != 0 ||
                PlotIntercept(globe,s,horizon*2,40+bounds) > 1)
                return new Concern(globe,turns,Bearing(Delta(globe,s)),ultra ? MoveState.Avoid : MoveState.Entice);
            if (!ultra && s.velocity != Vector2.zero) canThrust = false;
            return default;
        }

        // ship_weapons simulates the next shot without firing it. Only the
        // immediate weapons become threats before a projectile exists.
        bool ImmediateThreat(Ship other, Ship s)
        {
            var gun = other.Stats.Weapons.primary;
            Vector2 from = Delta(s,other) + other.velocity/24;
            Vector2 f = other.Forward;
            bool Beam(float offset=0, float side=0) =>
                Impacts.Trace(s,from+f*offset+Right(f)*side,f*gun.range-s.velocity/24,0) <= 1;
            switch (other.hull)
            {
                case Skiff:
                    f = -from.normalized;
                    return Beam();
                case Hull.Avatar: return Beam(gun.muzzle);
                case Intruder: return Beam();
                case XForm when !other.alternate: return Beam(0,-gun.lateral) || Beam(0,gun.lateral);
                case Drone: return from.magnitude < gun.range+s.radius && InCone(other.angle,Bearing(-from),gun.spread);
                default: return false;
            }
        }

        Concern WeaponConcern(Ship s, Ship other, bool hasEnemy)
        {
            // slylandro_intelligence explicitly suppresses dodging during
            // campaign encounters, including when an escort fights the probe.
            if (s.hull == Probe && InEncounter) return default;
            if (hasEnemy && ImmediateThreat(other,s))
                return new Concern(other,1,Facing(other.angle),MoveState.Avoid);

            Concern threat = default;
            foreach (Shot q in shots)
            {
                if (q.owner == s || q.hp <= 0 || q.life <= 0 || q.type == Round.Crew) continue;
                // The X-Form loses SEEKING_WEAPON when it transforms back,
                // including for threats still in flight from the Y-Wing.
                bool seeking = q.type is Round.Nuke or Round.Bubble or Round.Crystal or Round.Shard
                    or Round.Plasma or Round.Marine or Round.Rear or Round.Limpet or Round.Fighter
                    or Round.Satellite or Round.Dogi || q.type == Round.Missile && other.alternate;
                int turns;
                // ZapSats have FINITE_LIFE renewed every frame. The view of
                // their orbit in Arena stores successive positions directly.
                float facing = Bearing(q.type == Round.Satellite ? Wrap(q.position-q.previous) : q.velocity);
                if (seeking)
                {
                    if ((q.type == Round.Dogi && s.Speed > 8*24) ||
                        !InCone(facing,Bearing(Delta(q,s)),90)) continue;
                    turns = Mathf.Max(1,DistanceTurns(s,q));
                    if (turns > (UltraManeuverable(s) || Maneuverability(s) <= 45 ? 16 : 8)) continue;
                }
                else
                {
                    turns = PlotIntercept(q,s,Remaining(q),40);
                    if (turns == 0) continue;
                }
                if (threat.target == null || turns < threat.turns || turns == threat.turns && !seeking)
                    threat = new Concern(q,turns,facing,seeking ? MoveState.Entice : MoveState.Avoid);
                if (turns == 1) break;
            }
            return threat;
        }

        Concern CrewConcern(Ship s, int enemyTurn)
        {
            Concern crew = default;
            if (enemyTurn <= 8) return crew;
            foreach (Shot q in shots)
            {
                if (q.type != Round.Crew || q.hp <= 0 || enemyTurn <= 32 && q.owner != s) continue;
                int turns = Mathf.Max(1,DistanceTurns(s,q));
                if (crew.target == null || turns < crew.turns)
                    crew = new Concern(q,turns,0,MoveState.Pursue);
            }
            return crew;
        }

        Concern NearestRock(Ship s)
        {
            Body closest = null;
            int nearest = int.MaxValue;
            foreach (var rock in rocks)
            {
                if (rock.rubble > 0) continue;
                int turns = DistanceTurns(s,rock);
                if (turns >= nearest) continue;
                closest = rock;
                nearest = turns;
            }
            return closest == null ? default : new Concern(closest,nearest,Bearing(closest.velocity),MoveState.Pursue);
        }

        Pilot CyborgPilot(Ship s, Ship other)
        {
            Pilot pilot = default;
            if (s.crew <= 0) return pilot;
            bool probe = s.hull == Probe;
            // Controls last a full battle frame. At 64 Hz the next decision
            // can be two or three simulation ticks away. A thrust becoming
            // ready mid-command must still be requested on this decision.
            bool canThrust = !probe && s.thrustWait <= 1+1e-9;
            int enemyTurn = EnemyTurn(s,other);
            bool hasEnemy = enemyTurn != int.MaxValue;
            var threat = WeaponConcern(s,other,hasEnemy);
            var rock = probe && s.energy < s.Stats.Energy ? NearestRock(s) : default;

            // ship_intelligence works through the concerns in reverse order.
            // An empty probe promotes the asteroid above weapons and ships,
            // but never above a planet. It suppresses thrust to avoid flipping.
            var move = PlanetConcern(s,ref canThrust);
            if (move.target == null && probe && s.energy == 0 && s.secondary <= 0)
                move = rock;
            if (move.target == null && (Maneuverability(s) >= 45 ||
                threat.target is Shot { type: Round.Fighter or Round.Marine })) move = threat;
            if (move.target == null) move = CrewConcern(s,enemyTurn);
            if (move.target == null && hasEnemy)
                move = new Concern(other,enemyTurn,Facing(other.angle),EnemyState(s,other,enemyTurn));
            if (move.target != null)
                Maneuver(s,move.target,move.turns,move.facing,move.state,canThrust,ref pilot);

            if (probe)
            {
                pilot.fire = enemyTurn <= 14;
                pilot.special = rock.target != null && rock.turns <= 14;
            }
            else
            {
                // The Eluder's weapon_wait is zero. Test on every decision,
                // with the actual shot interval enforced by EluderWeapons.
                pilot.fire = threat.target != null && threat.state != MoveState.Avoid && EluderShot(s,threat.target,pilot)
                    || hasEnemy && EluderShot(s,other,pilot);
            }
            return pilot;
        }
    }
}
