// Derived from The Ur-Quan Masters 0.7.0, copyright Paul Reiche and Fred Ford, 1992-2002.
// GPL-2.0-or-later. See uqm/COPYING, src/uqm/cyborg.c and src/uqm/trans.c.
using UnityEngine;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        // trans.c ARCTAN, with the vertical axis flipped for the arena.
        // The AI uses 64 angles and 16 facing sectors. The ships still turn
        // continuously, so a sector boundary never snaps a transform.
        static readonly byte[] AtanTable = {
            0,0,1,1,1,2,2,2,2,3,3,3,4,4,4,4,5,5,5,5,6,6,6,6,7,7,7,7,7,7,8,8,8
        };

        static int UqmAngle(Vector2 d)
        {
            float x = Mathf.Abs(d.x), y = Mathf.Abs(d.y);
            if (x == 0 && y == 0) return 0;
            int index = Mathf.FloorToInt(Mathf.Min(x,y) / Mathf.Max(x,y) * 32 + .5f);
            int a = x > y ? 16 - AtanTable[index] : AtanTable[index];
            if (d.x < 0) a = -a;
            if (d.y < 0) a = 32 - a;
            return a & 63;
        }

        static float Bearing(Vector2 d) => -UqmAngle(d) * (360f / 64);
        static float Facing(float angle) => -Mathf.Floor(-angle / 22.5f + .5f) * 22.5f;
        static bool InCone(float heading, float aim, float tolerance = 45) =>
            Mathf.Abs(Mathf.DeltaAngle(heading,aim)) <= tolerance;
        static bool BeyondSpeed(Ship s) => s.velocity.magnitude > s.Speed + .001f;
        static bool AtSpeed(Ship s) => s.velocity.magnitude >= s.Speed - .001f;
        static float TurnHeading(Ship s, float turn) => s.angle + turn * (s.TurnRate / 24);

        // cyborg.c Pursue. Try to meet a fleeing opponent after the wrap
        // instead of following a dangerous stern.
        float PursueHeading(Ship s, Body target, int turns, float toward)
        {
            if (target is not Ship other || other.Stats.Mass > 10 ||
                other.velocity == Vector2.zero) return toward;
            int agility = Maneuverability(s);
            if (!(agility >= 150 && WeaponRange(s) > 50 ||
                turns >= 24 && (s.Speed * 2/3 < other.Speed || BeyondSpeed(other)))) return toward;
            float away = toward + 180;
            if (agility >= 45 && FiresTowards(other,away,67.5f,out _)) return away;
            float travel = Bearing(other.velocity);
            if (turns >= 24 && InCone(toward,travel) &&
                (InCone(away,Facing(s.angle)) ||
                 InCone(travel,Bearing(s.velocity)) &&
                 (AtSpeed(s) && !BeyondSpeed(s) || DontChase(other)))) return away;
            return toward;
        }

        // cyborg.c routes AVOID through Entice, flanking the path of the
        // incoming threat at a three-facing offset.
        float FlankHeading(Ship s, float facing, float away)
        {
            float delta = Mathf.DeltaAngle(facing,away);
            if (Facing(delta) == 0)
            {
                delta = Mathf.DeltaAngle(facing,Facing(s.angle));
                if (delta == 0 || delta == 180) return facing - BattleSign()*67.5f;
            }
            return facing + (delta == 180 || delta < 0 ? -67.5f : 67.5f);
        }

        static float PlanetHeading(Ship s, float toward, ref bool canThrust)
        {
            float course = Facing(s.angle), travel = Bearing(s.velocity);
            float offset = Mathf.Abs(Mathf.DeltaAngle(course,Facing(toward)));
            if (offset <= 90 && offset > 45)
                return InCone(course,travel,90) ? s.angle : travel;
            canThrust = false;
            if (offset > 90) return toward;
            if (offset == 0 && !InCone(Facing(travel),Facing(toward),0)) return travel;
            return toward + 180;
        }

        float EnticeHeading(Ship s, Body target, int turns, float facing, float toward,
                            ref bool canThrust, out bool thrustAlongNose)
        {
            float away = toward + 180;
            float range = WeaponRange(s);
            thrustAlongNose = false;
            bool inCone = InCone(facing,away);
            if (target is Ship other)
            {
                if (FiresTowards(other,away,45,out inCone) && range < 1000 && turns <= 32)
                    return away;
                if (turns <= 8 && s.Speed <= other.Speed) return toward;
            }
            if (!AtSpeed(s) && PlotIntercept(s,target,40,100) != 0)
                return InCone(toward,Facing(s.angle)) || !inCone ? away : s.angle;

            int intercept = PlotIntercept(s,target,10,range * .75f);
            if (intercept == 0) return toward;
            bool inertial = s.Speed != s.Increment * 6;
            float travel = Bearing(s.velocity);
            if (inertial && AtSpeed(s) &&
                (InCone(away,travel,56.25f) || PlotIntercept(s,target,30,100) == 0))
            {
                canThrust = false;
                return toward;
            }
            if (!inertial && intercept != 1) return toward;
            thrustAlongNose = InCone(toward,travel,56.25f);
            return away;
        }

        void Maneuver(Ship s, Body target, int turns, float facing, MoveState state,
                      bool canThrust, ref Pilot pilot)
        {
            Vector2 separation = Delta(s,target) + (target.velocity - s.velocity) * (turns / 24f);
            float toward = Bearing(Wrap(separation));
            bool thrustAlongNose = false;
            float course;
            if (state == MoveState.Pursue) course = PursueHeading(s,target,turns,toward);
            else if (state == MoveState.Avoid) course = FlankHeading(s,facing,toward + 180);
            else if (target == globe) course = PlanetHeading(s,toward,ref canThrust);
            else course = EnticeHeading(s,target,turns,facing,toward,ref canThrust,out thrustAlongNose);

            // TurnShip and ThrustShip use the predicted facing after the turn.
            float delta = Mathf.DeltaAngle(Facing(s.angle),Facing(course));
            if (s.turnLock <= Frame + 1e-9 && delta != 0)
                pilot.turn = delta == 180 ? BattleSign() : Mathf.Sign(delta);
            if (!canThrust) return;
            float nose = Facing(TurnHeading(s,pilot.turn));
            float desired = thrustAlongNose ? nose : Facing(course);
            if (AtSpeed(s) && !InGravityWell(s) && InCone(desired,Facing(Bearing(s.velocity)),0)) return;
            pilot.thrust = InCone(desired,nose,BeyondSpeed(s) ? 90 : 0);
        }
    }
}
