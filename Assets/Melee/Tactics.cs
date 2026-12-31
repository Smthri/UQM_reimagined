using UnityEngine;
using static UQM.Melee.Hull;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        public Pilot Bot(Ship s, Ship other)
        {
            // Run the ported decisions on the original 24 Hz battle clock.
            // Keep applying the pilot's controls between decisions, also after loading.
            if (s.hull is Probe or Eluder)
            {
                if (!Every(1.0/24)) return s.input;
                return s.hull == Probe ? CyborgPilot(s,other) : EluderPilot(s,other);
            }

            Vector2 d = Delta(s,other);
            float distance = d.magnitude;
            var weapons = s.Stats.Weapons;
            var primary = weapons.primary;
            bool wing = s.hull==XForm && s.alternate;
            float range = s.hull switch {
                Hull.Avatar => primary.range + primary.muzzle,
                Skiff or Intruder => primary.range,
                XForm when !wing => primary.range,
                Drone => primary.range + 7,
                _ => primary.aiRange
            };
            // The Cruiser leads for an accelerating projectile. The Avenger
            // points directly at the target as its flame inherits ship velocity.
            float speed = primary.aiSpeed > 0 ? primary.aiSpeed :
                s.hull is Avenger or DamagedAvenger ? 0 : primary.speed;
            float lead = speed==0 ? 0 : Mathf.Min(distance/speed,.95f);
            Vector2 aim = d + other.velocity*lead;
            if (s.hull == Flagship && !InEncounter)
                aim = FlagshipAim(s,aim,weapons,ref range);
            float error = Mathf.Abs(Mathf.DeltaAngle(s.angle, Angle(aim)));
            bool aligned = error < 6 + 45*other.radius/Mathf.Max(distance,1);
            bool fire = other.Targetable && distance < range && (aligned || s.hull==Skiff);
            bool threat = false;
            Vector2 evade = default;
            foreach (Shot q in shots)
            {
                if (q.owner==s || q.type==Round.Crew) continue;
                Vector2 sep=Delta(s,q), rel=q.velocity-s.velocity;
                float eta=-Vector2.Dot(sep,rel)/Mathf.Max(1,rel.sqrMagnitude);
                if (sep.magnitude < 64 || eta>0 && eta<.38f && (sep+rel*eta).magnitude<s.radius+q.radius+6)
                {
                    threat=true;
                    evade=Right(sep.normalized);
                    break;
                }
            }
            bool special = false;
            float ideal = Mathf.Min(range*.62f,245);
            switch (s.hull)
            {
                case Guardian:
                    special = distance<150 && s.energy>=8 && aligned;
                    if (s.alternate && weapons.secondary.speed>0)
                        aim=d+other.velocity*(distance/weapons.secondary.speed);
                    break;
                case Skiff: special=threat && s.energy>=6 && Every(.46875); break;
                case Broodhome:
                    var shard = Held(s);
                    if (shard!=null) fire=Delta(shard,other).magnitude>72 && shard.age<36;
                    special=s.energy==s.Stats.Energy && Count(s,Round.Dogi)<2;
                    break;
                case Hull.Avatar: special=distance>120 && distance<450 && s.energy>14; break;
                case Mauler: special=s.energy<5 && s.crew>2; break;
                case Flagship: special=s.loadout.Defense > 0 && (threat || distance<weapons.secondary.range-4); break;
                case Cruiser: special=threat || distance<weapons.secondary.range-4; break;
                case Avenger: special=!s.cloaked && distance>110; break;
                case Marauder:
                    var saw=Held(s);
                    if (saw!=null) fire=saw.age<30 && Delta(saw,other).magnitude>95;
                    special=distance<90;
                    break;
                case Trader:
                    special=other.confusion<=0 && distance<330 && aligned && s.energy>=32;
                    if (s.charging>0) fire=!aligned || distance>430 || s.charging<primary.period+1 && distance>180;
                    break;
                case XForm:
                    // The Y-Wing needs five seconds for a half-turn. Save
                    // energy for a close pass and let missiles correct their aim.
                    special=s.energy==s.Stats.Energy && (wing ? distance<270 : distance>470);
                    if (wing) fire=other.Targetable && distance>270 && distance<range && error<55;
                    ideal=90;
                    break;
                case Podship: special=s.crew<=16; break;
                case Nemesis:
                    fire=other.Targetable && distance<range;
                    special=s.crew>6 && distance<400 && Every(2.5);
                    break;
                case Fury: special=s.energy<11; break;
                case Scout:
                    special=(s.switches<weapons.secondary.count-1 || distance<85 && s.crew<=3) && Every(.1875);
                    if (s.crew<=3) ideal=20;
                    break;
                case Blade:
                    float side=Vector2.Dot(Right(s.Forward),evade);
                    if (threat && Mathf.Abs(side)>.45f)
                        return new Pilot {special=true, turn=-Mathf.Sign(side), fire=fire};
                    break;
                case Penetrator: special=other.hull!=Probe && distance<147 && other.crew>1; break;
                case Torch: special=(distance>320 && aligned || distance<75) && s.energy>7; break;
                case Drone: special=distance>100 && error>140; break;
                case Dreadnought: special=distance<570 && s.crew>12 && Count(s,Round.Fighter)<4; break;
                case Jugger: case Terminator: special=threat && s.energy>0; break;
                case Intruder: special=distance<360 && s.energy>10; break;
                case Stinger: special=aligned && distance<weapons.secondary.range+2; ideal=36; break;
            }
            if (!other.Targetable) aim=Direction(s.angle+20);
            Vector2 desired=d.normalized*Mathf.Clamp((distance-ideal)/65,-1,1);
            // Don't keep backing away from the exact location of a cloaked
            // ship. This can hold both pilots just outside flamethrower range.
            if (other.cloaked) desired=Vector2.zero;
            if (threat) desired+=evade*.85f;
            if (planet)
            {
                Vector2 toPlanet=Wrap(gravity-s.position);
                if ((toPlanet-s.velocity*.42f).magnitude < 105 || toPlanet.magnitude<94)
                {
                    desired=Right(toPlanet.normalized)-toPlanet.normalized*.9f;
                }
            }
            // Line up to thrust or coast while lining up a shot. The Orz can do both.
            Vector2 correction=desired-s.velocity/s.Speed;
            bool move=correction.magnitude>.25f && (s.hull==Nemesis || distance>range ||
                threat || (!fire && s.primary>0));
            if (wing) move=false;
            Vector2 nose=move ? correction : aim;
            float delta=Mathf.DeltaAngle(s.angle,Angle(nose));
            float rate=540f/(s.Stats.TurnWait+1);
            return new Pilot {
                turn=Mathf.Clamp(delta/(rate*Step),-1,1),
                turretHeading=Angle(aim), fire=fire, special=special,
                thrust=wing ? error<28 && distance>240 && s.velocity.magnitude<145 :
                    Vector2.Dot(s.Forward,correction)>.1f
            };
        }

        // Line up the nearest fitted barrel. Spread and broadside mounts
        // fire symmetrically, so only the side facing the target matters.
        static Vector2 FlagshipAim(Ship ship, Vector2 aim, ShipWeapons weapons, ref float range)
        {
            float target = Angle(aim);
            float delta = Mathf.DeltaAngle(ship.angle,target);
            float best = float.PositiveInfinity, bearing = 0;
            void Consider(int slot, float offset)
            {
                if (weapons.Gun(ship.loadout.ModuleSlots[slot]) == null) return;
                float error = Mathf.Abs(Mathf.Abs(delta)-offset);
                if (error >= best) return;
                best = error;
                bearing = offset;
            }
            Consider(15,0);
            Consider(14,weapons.primary.spread);
            Consider(13,90);
            Consider(0,180);
            if (float.IsInfinity(best)) range = weapons.secondary.range;
            return bearing == 0 ? aim : Direction(target-Mathf.Sign(delta)*bearing);
        }
    }
}
