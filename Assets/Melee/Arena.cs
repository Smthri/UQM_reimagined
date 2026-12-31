using System;
using System.Collections.Generic;
using UnityEngine;

namespace UQM.Melee
{
    // Same order as meleeship.h and Fleet.Stats. Random picks use the 25
    // stock hulls. A flagship needs an explicit build for its side.
    public enum Hull
    {
        Guardian, Skiff, Broodhome, Avatar, Mauler, Cruiser, Avenger, Marauder,
        Trader, XForm, Podship, Nemesis, Fury, Scout, Probe, Eluder, Blade,
        Penetrator, Torch, Drone, Dreadnought, Jugger, Intruder, Terminator, Stinger,
        Flagship, SaMatra, DamagedAvenger
    }

    [Serializable]
    public struct Pilot
    {
        public float turn, turretHeading;
        public bool thrust, fire, special;
    }

    [Serializable]
    public class Body
    {
        internal Arena arena;
        public Vector2 position, previous, velocity;
        public float angle, oldAngle, radius;
        public double rubble; // Non-solid frames remaining before an asteroid respawns.
        public void MoveTo(Vector2 p) => previous = position = arena.Wrap(p);
        public Vector2 At(float t) => previous + arena.Wrap(position - previous) * t;
        public Vector2 Forward => Arena.Direction(angle);
        public void Snapshot()
        {
            previous = position;
            oldAngle = angle;
        }
    }

    [Serializable]
    public sealed class Ship : Body
    {
        // cos(23°) keeps the projected beam of the ship above the 92% collider fit.
        public const float MaxBank=23f;
        public Hull hull;
        internal int BaseIndex => Fleet.BaseIndex(hull);
        internal PlanetSurface.Supplies loadout;
        ShipStats fitted;
        internal void FitFlagship(PlanetSurface.Supplies ship)
        {
            loadout = ship;
            fitted = ship.BattleStats;
        }
        public ShipStats Stats => hull switch {
            Hull.Flagship => fitted, Hull.XForm when alternate => Fleet.YWing, _ => Fleet.StatsFor(hull)
        };
        public int crew, energy, limpets, boarders, switches;
        public double primary, secondary, shield, confusion, phase, recharge, charging, hurt;
        public double thrustWait, turnLock;
        internal double rechargeOvershoot;
        public float turret, oldTurret, strafe, oldBank, bank;
        public bool alternate, cloaked;
        public Pilot input;
        public bool Targetable => !cloaked && phase <= 0;
        // pkunk.c counts down from PHOENIX_LIFE (12) to NORMAL_LIFE (1).
        internal const int PhoenixFrames = 12 - 1;
        internal bool Reforming => hull == Hull.Fury && phase > 0;
        // The last silhouettes stay at the arrival point as the Fury flies away.
        public Vector2 rebirthPosition, rebirthForward;
        public double rebirthTime;
        public string Key => hull == Hull.Guardian && alternate ? "blazer" : Stats.Key;
        // VUX limpet_collision reduces the increment one world unit at a time.
        // A Probe reaches cruising speed in one impulse and an Eluder takes four.
        internal int Increment => Math.Max(4,Stats.ThrustIncrement-limpets);
        public float Speed => hull is Hull.Probe or Hull.Eluder
            ? 6f * (limpets > Stats.ThrustIncrement-4 ? 8 : Increment*(Stats.MaxThrust/Stats.ThrustIncrement))
            : Stats.MaxThrust * 6f / (1 + limpets * .17f);
        internal float TurnRate => hull is Hull.Probe or Hull.Eluder
            ? 540f / Math.Min(256, Stats.TurnWait+1+limpets)
            : 540f / (hull == Hull.Guardian && alternate ? 2 : Stats.TurnWait+1) / (1+.2f*limpets);
        // DeltaEnergy in status.c restarts the battery timer on a successful spend.
        public void Energy(int amount)
        {
            energy = Mathf.Clamp(energy + amount, 0, Stats.Energy);
            if (amount != 0) recharge = Stats.EnergyWait + 1;
        }

        internal void Spend(int cost, ref double cooldown, double interval)
        {
            if (cost != 0)
            {
                // A held weapon can fire as soon as the battery recovers.
                // Start both intervals at that instant within the step.
                cooldown = Math.Min(cooldown,rechargeOvershoot);
                Energy(-cost);
                recharge += cooldown;
            }
            cooldown += interval;
        }
        public void Rescue(int amount)
        {
            if (hull != Hull.Probe) crew = Mathf.Min(crew + amount, Stats.MaxCrew);
        }
    }

    public enum Signal { Extra, Primary, Secondary, Impact, Blast, Beam, Warp, Pulse, Spark, Tractor }
    public struct Cue
    {
        public Signal kind;
        public Vector2 position, line;
        public int value, tint;
        public Ship source;
    }

    // Distances use original display pixels. One unit on a weapon or ability
    // timer is always 1/24 second, independent of the simulation frequency.
    public sealed partial class Arena
    {
        public static int Hz => GameplayTime.Hz;
        public static float Step => (float)GameplayTime.Step;
        public static double Frame => 24 * GameplayTime.Step;
        internal const float GlobeRadius = 33;
        public const float PlanetRadius = GlobeRadius * Impacts.Fit;
        public const float RockRadius = 8.6f; // Tumbling FBX at scale one.
        readonly Body globe;
        public readonly Ship player, enemy;
        public readonly Body[] rocks = new Body[5];
        public readonly List<Shot> shots = new List<Shot>();
        public readonly bool planet, InEncounter;
        internal readonly (SolarSystem.World world, bool shielded)? Orbit;
        public readonly int palette;
        public readonly Vector2 gravity;
        public int ticks { get; private set; }
        double previousTime, elapsed;
        internal double TimeAt(float alpha) => previousTime + (elapsed-previousTime)*alpha;
        // The 16 frames in probe-big.ani depict a half revolution, independent
        // of heading. Use the same interpolated spin for the model and its hitboxes.
        internal float ProbeAngle(float alpha) =>
            (float)(-270 * TimeAt(alpha) % 360);
        public bool Finished => player.crew <= 0 || enemy.crew <= 0;
        public Ship Winner => !Finished ? null : player.crew>0 ? player : enemy.crew>0 ? enemy : null;
        // encount.c pays one eighth of the destroyed ship's cost. In the
        // remake this is per won duel, including the first Starbase defense.
        public int SalvageRU => Winner == player ? Fleet.CostRU(enemy.hull) / 8 : 0;
        public Action<Cue> SignalRaised;
        // Keep arena generation separate from UQM's tactical random sequence.
        Unity.Mathematics.Random random;
        uint battleSeed;

        // libs/math/random.c TFB_Random. The original reads specific bits
        // of each result for lightning length, direction, tint and AI ties.
        int BattleRandom()
        {
            battleSeed = unchecked(16807u * (battleSeed % 127773u) - 2836u * (battleSeed / 127773u));
            if (battleSeed > int.MaxValue) battleSeed -= int.MaxValue;
            else if (battleSeed == 0) battleSeed = 1;
            return (int)battleSeed;
        }
        int BattleSign() => (BattleRandom() & 1)*2-1;
        static readonly int[] Sizes = {21,17,34,38,34,35,38,38,31,25,26,29,28,15,45,27,30,30,22,14,33,34,18,19,24};

        // At maximum zoom the viewport spans half the period on each axis.
        // Match its aspect so both wrap transitions happen at the visible edge.
        public Vector2 Size { get; private set; }
        public void SetAspect(float aspect)
        {
            if (aspect<=0) return;
            float width=Mathf.Max(2048,1024*aspect);
            var size=new Vector2(width,width/aspect);
            if (size==Size) return;
            var old=Size;
            Size=size;
            if (old==Vector2.zero) return;

            // A window resize preserves relative locations around the planet.
            Vector2 scale=new Vector2(size.x/old.x,size.y/old.y);
            Vector2 Resize(Vector2 p) => gravity+Vector2.Scale(p-gravity,scale);
            void Reposition(Body b)
            {
                b.MoveTo(Resize(b.position));
                if (b is Ship s && s.rebirthTime>0) s.rebirthPosition=Wrap(Resize(s.rebirthPosition));
            }
            Reposition(player);
            Reposition(enemy);
            foreach (var rock in rocks) Reposition(rock);
            foreach (var q in shots)
                if (q.type != Round.Generator) Reposition(q);
        }

        public Vector2 Wrap(Vector2 p)
        {
            p.x -= Mathf.Round(p.x / Size.x) * Size.x;
            p.y -= Mathf.Round(p.y / Size.y) * Size.y;
            return p;
        }
        public Vector2 Delta(Body a, Body b) => Wrap(b.position - a.position);
        public static Vector2 Direction(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
        }
        public static float Angle(Vector2 dir) => Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg;
        public static Vector2 Right(Vector2 d) => new Vector2(d.y,-d.x);
        float Range(float low, float high) => random.NextFloat(low,high);
        void Emit(Signal kind, Vector2 p, int value = 0, Vector2 line = default, Ship source = null, int tint = 0) =>
            SignalRaised?.Invoke(new Cue {kind=kind, position=p, value=value, line=line, source=source, tint=tint});

        public Arena(int seed, int first, int second, float aspect=2048f/1600f,
            PlanetSurface.Supplies flagship=null, Fortress target=null, bool inEncounter=false,
            PlanetSurface.Supplies opponentFlagship=null, (SolarSystem.World world, bool shielded)? orbit=null)
        {
            InEncounter = inEncounter;
            SetAspect(aspect);
            if (second == (int)Hull.SaMatra)
            {
                Target = target ?? new Fortress();
                rocks = Array.Empty<Body>();
            }
            random = Unity.Mathematics.Random.CreateFromIndex((uint)(seed & int.MaxValue));
            battleSeed = (uint)Math.Max(1,seed & int.MaxValue);
            // Campaign gravity belongs to the encounter's world. HyperSpace
            // duels in the remake take place in open space.
            Orbit = inEncounter && Target == null ? orbit : null;
            planet = inEncounter ? Orbit.HasValue : Target == null && random.NextInt(2) == 1;
            palette = inEncounter ? 0 : random.NextInt(Models.PlanetVariants);
            gravity = new Vector2(Range(-55,55), (random.NextInt(2)==1 ? 1 : -1)*Range(78,112));
            if (Target != null) gravity = Vector2.zero;
            if (planet) globe = new Body {arena=this, position=gravity, previous=gravity, radius=GlobeRadius};
            player = Spawn(first,flagship);
            enemy = Spawn(second,opponentFlagship);
            Vector2 offset = new Vector2(Range(398,448), Range(-80,80));
            player.MoveTo(-offset);
            enemy.MoveTo(offset);
            player.angle = player.oldAngle = Angle(offset);
            enemy.angle = enemy.oldAngle = Angle(-offset);
            if (Target != null) PrepareAssault();
            player.turret = player.oldTurret = player.angle;
            enemy.turret = enemy.oldTurret = enemy.angle;
            Satellites(player);
            Satellites(enemy);
            for (int i = 0; i < rocks.Length; i++)
            {
                var rock = rocks[i] = new Body {arena=this, radius=Range(7,11)*(RockRadius/11)};
                Scatter(rock, i < 3);
                if (i < 3) rock.velocity *= .65f;
            }
        }

        Ship Spawn(int index, PlanetSurface.Supplies flagship=null)
        {
            if (index < 0) index = random.NextInt(Sizes.Length);
            bool fitted = index == (int)Hull.Flagship;
            if (fitted && flagship == null) throw new ArgumentNullException(nameof(flagship));
            var s = new Ship {arena=this, hull=(Hull)index};
            s.radius = fitted ? 19 : s.hull == Hull.SaMatra ? 106 : Sizes[s.BaseIndex]*.4f;
            if (fitted) s.FitFlagship(flagship);
            s.energy = s.Stats.InitialEnergy;
            s.crew = s.Stats.Crew;
            return s;
        }

        void Scatter(Body rock, bool near = false)
        {
            Vector2 p;
            do
            {
                p = near ? new Vector2(Range(-235,235), Range(-120,120))
                         : new Vector2(Range(-.5f,.5f)*Size.x, Range(-.5f,.5f)*Size.y);
            } while (Wrap(p-player.position).magnitude < 62 || Wrap(p-enemy.position).magnitude < 62 ||
                     planet && Wrap(p-gravity).magnitude < 60);
            rock.MoveTo(p);
            rock.velocity = Direction(Range(0,360)) * Range(96,264);
        }

        void Break(Body rock)
        {
            if (rock.rubble>0) return;
            Emit(Signal.Spark, rock.position);
            rock.rubble = 5; // misc.c spawn_rubble
        }

        void Respawn(Body rock)
        {
            // misc.c spawn_asteroid starts at a seam, moving 4–11 pixels/frame.
            int edge = random.NextInt(2);
            Vector2 p = default;
            p[edge] = -.5f*Size[edge];
            p[1-edge] = Range(-.5f,.5f)*Size[1-edge];
            rock.MoveTo(p);
            rock.velocity = Direction(random.NextInt(16)*22.5f)*(random.NextInt(4,12)*24);
        }

        void Gravity(Body b)
        {
            if (!planet) return;
            var d = Wrap(gravity-b.position);
            if (d.sqrMagnitude <= 255*255) b.velocity += d.normalized * (144 * Step);
        }

        // Planet impact takes one quarter of remaining crew, at least one.
        void PlanetCollision(Ship s)
        {
            if (!planet || s.phase > 0) return;
            if (!Impacts.Contact(globe,s,out var n,out var overlap)) return;
            s.position = Wrap(s.position+n*(overlap+.5f));
            float speed = Vector2.Dot(s.velocity,n);
            s.velocity += n*(Mathf.Max(112, -speed)-speed);
            Rebound(s);
            Damage(s, Mathf.Max(1,s.crew/4));
        }

        // collide.c delays the next turn by one frame and thrust by three.
        // Without this a Probe cancels its own rebound on the very next tick.
        static void Rebound(Body body)
        {
            if (body is not Ship s || s.hull is not (Hull.Probe or Hull.Eluder)) return;
            DelayControls(s);
        }

        static void DelayControls(Ship s)
        {
            if (s.turnLock <= Frame) s.turnLock = Frame + 1;
            if (s.thrustWait < 3+Frame) s.thrustWait = Math.Max(Frame,s.thrustWait) + 3;
        }

        bool Bounce(Body a, float ma, Body b, float mb)
        {
            if (!Impacts.Contact(a,b,out var n,out var overlap)) return false;
            float impulse = Mathf.Max(0, Vector2.Dot(a.velocity-b.velocity,n)*1.85f);
            if (impulse>0) { Rebound(a); Rebound(b); }
            a.velocity -= impulse*n*mb/(ma+mb);
            b.velocity += impulse*n*ma/(ma+mb);
            a.position = Wrap(a.position - n*(overlap+.1f)*mb/(ma+mb));
            b.position = Wrap(b.position + n*(overlap+.1f)*ma/(ma+mb));
            return true;
        }

        void Damage(Ship s, int amount)
        {
            if (s.phase > 0 || s.crew <= 0 || s.hull == Hull.SaMatra) return;
            if (s.shield > 0)
            {
                if (s.hull == Hull.Jugger) { s.Energy(amount); Extra(s,1); }
                Emit(Signal.Spark,s.position);
                return;
            }
            s.crew = Mathf.Max(0,s.crew-amount);
            s.hurt = 3;
            Emit(Signal.Impact,s.position,amount);
        }

        void Death(Ship s)
        {
            if (s.crew > 0) return;
            Emit(Signal.Blast,s.position,source:s);
            if (s.hull == Hull.Fury && random.NextInt(2) == 1)
            {
                s.crew = s.Stats.Crew;
                s.energy = s.Stats.Energy;
                s.limpets = s.boarders = 0;
                s.input = default;
                s.bank = s.oldBank = 0;
                s.oldAngle = s.angle;
                Relocate(s,Ship.PhoenixFrames);
                s.rebirthPosition = s.position;
                s.rebirthForward = s.Forward;
                s.rebirthTime = elapsed;
                Extra(s,1);
            }
        }

        void Relocate(Ship s,int duration)
        {
            var other = s == player ? enemy : player;
            do s.MoveTo(other.position + Direction(Range(0,360))*Range(100,480));
            while (planet && Wrap(s.position-gravity).magnitude < 80);
            s.velocity = default;
            s.phase = duration;
        }

        // Test interval crossings so a frequency change keeps the same deadlines.
        // The bots also evaluate their first action at the start of the match.
        bool Every(double seconds) => ticks == 0 ||
            Math.Floor((elapsed + 1e-9) / seconds) > Math.Floor((previousTime + 1e-9) / seconds);

        // Carry overshoot into a repeating cooldown, discarding it once idle.
        // Avoid an extra step when a boundary has only roundoff left on it.
        static void CountDown(ref double timer)
        {
            timer = timer > 0 ? timer - Frame : 0;
            if (Math.Abs(timer) < 1e-9) timer = 0;
        }

        bool InGravityWell(Ship s) => planet && Wrap(gravity-s.position).sqrMagnitude <= 255*255;

        // ship.c inertial_thrust, also used for the Eluder pilot's prediction.
        // One world unit per battle frame is six display pixels per second.
        Vector2 EluderVelocity(Ship s, float angle)
        {
            Vector2 velocity = s.velocity, forward = Direction(angle);
            float increment = s.Increment*6, limit = s.Speed;
            Vector2 desired = velocity + forward*increment;
            float current = velocity.magnitude;
            if (desired.sqrMagnitude <= limit*limit || desired.sqrMagnitude < velocity.sqrMagnitude ||
                InGravityWell(s) && desired.sqrMagnitude <= (18*24)*(18*24))
                return desired;

            // Allow half of a UQM travel-angle unit for the continuous heading.
            if (Mathf.Abs(Mathf.DeltaAngle(Angle(velocity),angle)) <= 360f/128)
                return current > limit ? velocity : forward*limit;
            // At maximum speed, angled thrust removes one increment along
            // the old course and adds half an increment along the new course.
            Vector2 bent = velocity + increment*(forward*.5f - velocity.normalized);
            return bent.sqrMagnitude <= limit*limit || bent.sqrMagnitude < velocity.sqrMagnitude
                ? bent : velocity;
        }

        void Fly(Ship s, Pilot input)
        {
            var stats = s.Stats;
            CountDown(ref s.primary);
            CountDown(ref s.secondary);
            CountDown(ref s.shield);
            CountDown(ref s.phase);
            CountDown(ref s.hurt);
            CountDown(ref s.confusion);
            CountDown(ref s.recharge);
            CountDown(ref s.thrustWait);
            CountDown(ref s.turnLock);
            s.rechargeOvershoot = Math.Min(0,s.recharge);
            if (s.Reforming) return;
            bool blazing = s.hull == Hull.Guardian && s.alternate;
            if (s.recharge <= 0)
            {
                s.recharge += stats.EnergyWait+1;
                s.energy = Mathf.Clamp(s.energy + (blazing ? -stats.Weapons.secondary.drain : stats.Regen),0,stats.Energy);
                if (blazing && s.energy == 0) { s.alternate = blazing = false; s.velocity = default; }
            }
            if (s.boarders > 0)
            {
                var marine = Fleet.Stats[(int)Hull.Nemesis].Weapons.secondary;
                if (Every(marine.period/24.0))
                    for (int i = s.boarders; i > 0; --i)
                    {
                        int roll = random.NextInt(8);
                        if (roll == 0) s.boarders--;
                        else if (roll < 5) Damage(s,marine.damage);
                    }
            }
            float turn=Mathf.Clamp(input.turn,-1,1);
            bool strafing=s.hull==Hull.Blade && input.special && s.confusion<=0;
            s.strafe=strafing ? turn : 0;
            float steering=s.confusion>0 ? 1 : strafing ? 0 : turn;
            if (s.turnLock>0) steering=0;
            // slylandro_preprocess flips the course once per press, even on
            // a simultaneous turn. The rotating collector keeps spinning.
            if (s.hull==Hull.Probe && input.thrust && !s.input.thrust)
                s.oldAngle=s.angle=Mathf.Repeat(s.angle,360)-180;
            if (steering!=0) s.angle=Mathf.Repeat(s.angle+steering*s.TurnRate*Step+180,360)-180;
            // The model rolls around its bow. Physics and gun bearings stay in the arena plane.
            s.oldBank=s.bank;
            s.bank=Mathf.Lerp(s.bank,steering*Ship.MaxBank,1-Mathf.Exp(-15*Step));
            s.oldTurret=s.turret;
            if (s.hull==Hull.Nemesis) s.turret=input.turretHeading;
            var f=s.Forward;
            // During Sentinel recoil even ships with non-inertial drives coast.
            if (s.thrustWait>0) s.strafe=0;
            else if (blazing) s.velocity=f*stats.Weapons.secondary.speed;
            else if (s.hull==Hull.Probe)
            {
                s.velocity=f*s.Speed;
                if (s.limpets>0) s.thrustWait+=Math.Min(256,1+s.limpets);
            }
            else if (s.hull==Hull.Eluder)
            {
                if (input.thrust)
                {
                    s.velocity=EluderVelocity(s,s.angle);
                    s.thrustWait+=Math.Min(256,stats.ThrustWait+1+s.limpets);
                }
            }
            else if (s.hull==Hull.Skiff) s.velocity=input.thrust ? f*s.Speed : Vector2.zero;
            else if (input.thrust || s.strafe!=0)
            {
                float accel=144f*stats.ThrustIncrement/(stats.ThrustWait+1)/(1+.18f*s.limpets);
                // Turning alone leaves momentum unchanged, including recoil and slingshots.
                float cap=Mathf.Max(s.Speed,s.velocity.magnitude);
                Vector2 thrust=input.thrust ? f : Vector2.zero;
                if (s.strafe!=0) thrust=Vector2.ClampMagnitude(thrust-Right(f)*s.strafe,1);
                s.velocity=Vector2.ClampMagnitude(s.velocity+thrust*(accel*Step),cap);
            }
            if (s.hull != Hull.Skiff && s.hull != Hull.Probe) Gravity(s);
            s.velocity = Vector2.ClampMagnitude(s.velocity,650);
            s.position = Wrap(s.position + s.velocity*Step);
            PlanetCollision(s);
        }

        public void Tick(Pilot left, Pilot right)
        {
            if (Finished) return;
            ++ticks;
            previousTime = elapsed;
            elapsed += GameplayTime.Step;
            player.Snapshot();
            enemy.Snapshot();
            Fly(player,left);
            if (Target == null) Fly(enemy,right);
            if (player.hull!=Hull.Probe) Weapons(player,enemy,left);
            if (Target != null) DefendFortress();
            else if (enemy.hull!=Hull.Probe) Weapons(enemy,player,right);
            if (Target == null && player.phase <= 0 && enemy.phase <= 0 &&
                Bounce(player,player.Stats.Mass,enemy,enemy.Stats.Mass))
            {
                if (player.hull == Hull.Guardian && player.alternate) Damage(enemy,player.Stats.Weapons.secondary.damage);
                if (enemy.hull == Hull.Guardian && enemy.alternate) Damage(player,enemy.Stats.Weapons.secondary.damage);
            }
            for (int i=0; i < rocks.Length; i++)
            {
                var rock = rocks[i];
                if (rock.rubble>0)
                {
                    CountDown(ref rock.rubble);
                    if (rock.rubble<=0) Respawn(rock);
                    continue;
                }
                rock.Snapshot();
                Gravity(rock);
                rock.position = Wrap(rock.position + rock.velocity*Step);
                rock.angle += Step*(i%2==0 ? 80 : -120);
                if (planet && Impacts.Contact(globe,rock,out _,out _)) { Break(rock); continue; }
                if (player.phase <= 0) Bounce(rock,3,player,player.Stats.Mass);
                if (enemy.phase <= 0) Bounce(rock,3,enemy,enemy.Stats.Mass);
                for (int j=0; j<i; j++) if (rocks[j].rubble<=0) Bounce(rock,3,rocks[j],3);
            }
            // Harvest uses next.location for both the Probe and its fuel.
            if (player.hull==Hull.Probe) Weapons(player,enemy,left);
            if (enemy.hull==Hull.Probe) Weapons(enemy,player,right);
            Projectiles();
            if (Target != null) Target.Update();
            Death(player);
            Death(enemy);
        }
    }
}
