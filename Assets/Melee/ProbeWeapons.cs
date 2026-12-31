// Derived from The Ur-Quan Masters 0.7.0, copyright Paul Reiche and Fred Ford, 1992-2002.
// GPL-2.0-or-later. See uqm/COPYING, ships/slylandr/slylandr.c, weapon.c and trans.c.
using System;
using UnityEngine;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        // ship.c spends the charge once. slylandr.c then emits a fresh chain
        // every battle frame, even after release, as weapon_counter drops.
        void ProbeWeapons(Ship s, Ship other, Pilot input)
        {
            var stats = s.Stats;
            var lightning = stats.Weapons.primary;
            var harvest = stats.Weapons.secondary;
            bool start = input.fire && s.primary <= 0 && s.energy >= lightning.cost;
            if (start)
            {
                s.Energy(-lightning.cost);
                s.primary += lightning.interval;
                Emit(Signal.Primary,s.position,(int)s.hull);
            }

            // The special is processed after firing, before the new lightning
            // checks collisions. A missed harvest costs no cooldown.
            if (input.special && s.secondary <= 0 && Harvest(s,harvest.range))
            {
                s.Energy(stats.Energy);
                s.secondary += harvest.interval;
                Emit(Signal.Secondary,s.position,(int)s.hull);
            }

            // A Unity timer includes the frame on which the shot is fired.
            // Cross each integer exactly once, keeping the fractional time
            // for the next deadline, including when loading mid-discharge.
            int counter = (int)Math.Ceiling(s.primary - 1e-9) - 1;
            if (counter <= 0 || (!start && s.primary + Frame <= counter + 1 + 1e-9)) return;
            int links = 1 + Math.Min(counter,lightning.interval-1-counter);
            Lightning(s,other,lightning,links,counter);
        }

        bool Harvest(Ship s, float range)
        {
            bool absorbed = false;
            foreach (var rock in rocks)
            {
                if (rock.rubble > 0) continue;
                var d = Delta(s,rock);
                int x = (int)Mathf.Abs(d.x), y = (int)Mathf.Abs(d.y);
                if (x*x + y*y > range*range) continue;
                Break(rock);
                absorbed = true;
            }
            return absorbed;
        }

        void Lightning(Ship s, Ship other, Weapon lightning, int links, int counter)
        {
            Vector2 origin = s.position;
            int angle = (int)(Facing(s.angle) / -22.5f) * 4, tint = 0;
            for (int i=0; i<links; ++i)
            {
                int roll = BattleRandom();
                int facing = (angle+2) >> 2;
                int target = (UqmAngle(Wrap(other.position-origin))+2) >> 2;
                int delta = other.Targetable && other.crew > 0 ? (target-facing)&15 : -1;
                // TrackShip turns the emitter by one facing. Later links
                // inherit the previous travel angle before bending.
                if (delta == 8) facing += BattleSign();
                else if (delta > 0) facing += delta < 8 ? 1 : -1;
                if (i == 0)
                {
                    angle = facing*4;
                    tint = (roll>>8)&3;
                }
                if (delta == -1 || delta == 8) angle += roll & 63;
                else if (delta == 0) angle += (roll & 1) == 0 ? 1 : -1;
                else angle += delta < 8 ? (roll & 15) : -(roll & 15);
                angle &= 63;
                int length = lightning.minLength + (roll>>16) % Math.Max(1,lightning.maxLength-lightning.minLength+1);
                var path = LightningStep(angle,length);
                if (Beam(s,other,origin,path,lightning.damage,tint))
                {
                    // lightning_collision folds the growing half of the burst
                    // onto the shrinking half, then removes all unspent links.
                    s.primary -= counter - i;
                    return;
                }
                origin = Wrap(origin+path);
            }
        }

        // trans.c quarter-wave table in 14-bit fixed point. Laser elements
        // live for one tick so they discard sub-world-unit velocity fractions.
        static readonly int[] QuarterSine = {
            0,1605,3196,4756,6269,7723,9102,10393,11585,
            12664,13622,14449,15136,15678,16069,16305,16384
        };

        static Vector2 LightningStep(int angle, int length)
        {
            int Component(int a)
            {
                int index = a&31;
                int sine = QuarterSine[index <= 16 ? index : 32-index];
                if ((a&32) != 0) sine = -sine;
                long velocity = (sine * (length*4L*32)) >> 14;
                return (int)(velocity/32);
            }
            return new Vector2(Component(angle),-Component(angle-16))*.25f;
        }
    }
}
