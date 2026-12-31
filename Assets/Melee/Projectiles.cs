using UnityEngine;
using static UQM.Melee.Round;

namespace UQM.Melee
{
    public enum Round
    {
        Bolt, Shell, Nuke, Bubble, Crystal, Shard, Flame, Saw, Gas, Charge, Confuse,
        Missile, Plasma, Marine, Rear, Crew, Napalm, Fusion, Limpet, Fighter, Dogi, Satellite, Generator, Comet, Sentinel
    }

    [System.Serializable]
    public sealed class Shot : Body
    {
        public Round type;
        [System.NonSerialized] public Ship owner;
        public double life, age, cooldown;
        public float speed;
        public int damage, hp;
        public bool held;
        public string Model => type switch {
            Satellite => "satellite", Dogi => "doggy", Fighter => "fighter", _ => null
        };

        // MeleeSave reconnects owner on load. Resolve guidance from the
        // original launcher even after an X-Form has switched configurations.
        internal Weapon Definition => type switch {
            Missile => Fleet.YWing.Weapons.primary,
            Satellite or Shard or Generator => owner.Stats.Weapons.auxiliary,
            Gas or Confuse or Marine or Rear or Crew or Napalm or Limpet or Fighter or Dogi or Sentinel
                => owner.Stats.Weapons.secondary,
            _ => owner.Stats.Weapons.primary
        };
    }

    public sealed partial class Arena
    {
        Shot Launch(Ship s, Round type, float angle, Weapon weapon, float lateral=0)
        {
            var dir = Direction(angle);
            var shot = new Shot {
                arena=this,
                type=type, owner=s, angle=angle, oldAngle=angle, speed=weapon.speed,
                velocity=dir*weapon.speed, life=weapon.lifetime == 0 ? double.MaxValue : weapon.lifetime,
                // Boarding and laser damage are separate from contact damage.
                damage=type is Fighter or Satellite or Marine ? 0 : weapon.damage,
                hp=weapon.hitPoints, radius=weapon.launchRadius>0 ? weapon.launchRadius : weapon.radius
            };
            float muzzle = weapon.muzzle > 0 ? weapon.muzzle : s.radius+shot.radius+1;
            shot.MoveTo(s.position+dir*muzzle+Right(dir)*lateral);
            shots.Add(shot);
            return shot;
        }

        void Satellites(Ship s)
        {
            if (s.hull != Hull.Avatar) return;
            var sat = s.Stats.Weapons.auxiliary;
            for (int i=0; i<sat.count; i++)
                Launch(s,Satellite,i*360f/sat.count,sat);
        }
        Shot First(Ship s, Round type)
        {
            foreach (var q in shots) if (q.owner==s && q.type==type && q.hp>0) return q;
            return null;
        }
        int Count(Ship s, Round type)
        {
            int count=0;
            foreach (var q in shots) if (q.owner==s && q.type==type && q.hp>0) count++;
            return count;
        }
        Shot Held(Ship s)
        {
            foreach (var q in shots) if (q.owner==s && q.held && q.hp>0) return q;
            return null;
        }

        void Laser(Ship s, Ship other, float angle, Weapon weapon, float offset=0)
        {
            var dir = Direction(angle);
            Vector2 origin = s.position+Right(dir)*offset+dir*weapon.muzzle;
            Beam(s,other,origin,dir*weapon.range,weapon.damage);
        }

        bool Beam(Ship s, Ship other, Vector2 origin, Vector2 path, int damage, int tint=0)
        {
            Body target = null;
            float nearest=1;
            void Test(Body b)
            {
                float t = Impacts.Trace(b,Wrap(origin-b.position),path,0);
                if (t <= nearest) { nearest=t; target=b; }
            }
            if (planet) Test(globe);
            if (other.phase <= 0) Test(other);
            foreach (var r in rocks) if (r.rubble<=0) Test(r);
            foreach (var q in shots) if (q.hp>0 && q.owner!=s &&
                (q.owner.hull != Hull.Eluder || q.age >= 1-1e-9)) Test(q);
            if (target == other) Damage(other,damage);
            else if (target is Shot shot) shot.hp -= damage;
            else if (target != null && target != globe) Break(target);
            Emit(Signal.Beam,origin,(int)s.hull,path*nearest,s.hull==Hull.Avatar ? s : null,tint);
            return target != null;
        }

        bool Defense(Body center, Ship s, Ship other, float range, bool all, int strength=1)
        {
            bool fired = false;
            void Zap(Body b)
            {
                Emit(Signal.Beam,center.position,(int)s.hull,Delta(center,b));
                fired=true;
            }
            foreach (var q in shots)
                if (q.hp>0 && q.owner!=s && Delta(center,q).magnitude <= range)
                {
                    Zap(q);
                    q.hp -= strength;
                    if (!all) return true;
                }
            if (other.Targetable && Delta(center,other).magnitude <= range)
            {
                Zap(other);
                Damage(other,strength);
                if (!all) return true;
            }
            foreach (var r in rocks)
                if (r.rubble<=0 && Delta(center,r).magnitude <= range)
                {
                    Zap(r);
                    Break(r);
                    if (!all) return true;
                }
            return fired;
        }

        void Shatter(Shot q)
        {
            Extra(q.owner,1);
            var shard = q.owner.Stats.Weapons.auxiliary;
            for (int i=0; i<shard.count; i++)
            {
                var piece = Launch(q.owner,Shard,q.angle+360f*i/shard.count,shard);
                piece.MoveTo(q.position);
            }
            q.hp=0;
        }

        // process.c ignores collisions on the launch frame. The initial
        // velocity step of initialize_missile ends right at the muzzle.
        static bool Appearing(Shot q) => q.owner.hull == Hull.Eluder &&
            (q.age <= 1+1e-9 || q.age-Frame+q.life <= 1+1e-9);

        void EluderFlight(Shot q, Ship target)
        {
            if (Appearing(q)) return;
            double tickStart = q.age - Frame;
            double start = System.Math.Max(1,tickStart);
            double end = tickStart + System.Math.Min(Frame,q.life);
            double duration = end - start;
            // With spathi.c TRACK_WAIT = 1, steering starts on original
            // frames 3, 5, 7, ... . Split the step at each turn boundary.
            if (q.type == Rear && target.Targetable)
            {
                var missile = q.Definition;
                int period = Mathf.Max(1,missile.period);
                double turnAt = period * System.Math.Ceiling((start - 1e-9) / period);
                if (turnAt < end - 1e-9)
                {
                    double before = System.Math.Max(0,turnAt - start);
                    q.position = Wrap(q.position + q.velocity * (float)(before/24));
                    duration -= before;
                    var to = target.hull == Hull.SaMatra ? AimAtGenerator(q) :
                        Wrap(target.At((float)((turnAt-tickStart)/Frame)) - q.position);
                    float delta = Mathf.DeltaAngle(Facing(q.angle),Facing(Bearing(to)));
                    if (delta != 0)
                    {
                        if (delta == 180) delta = -180*BattleSign();
                        q.angle += Mathf.Sign(delta) * Mathf.Min(missile.trackingAngle,Mathf.Abs(delta));
                        q.velocity = q.Forward * q.speed;
                    }
                }
            }
            q.position = Wrap(q.position + q.velocity * (float)(duration/24));
            Gravity(q);
        }

        void Guide(Shot q, Ship target)
        {
            Ship s = q.owner;
            if (s.hull == Hull.Eluder) { EluderFlight(q,target); return; }
            var weapon = q.Definition;
            var d = target.hull == Hull.SaMatra ? AimAtGenerator(q) : Delta(q,target);
            float? turn = null;
            float aim = Angle(d);
            bool seeking = target.Targetable;
            if (q.held && !s.input.fire)
            {
                q.held = false;
                if (q.type == Crystal) { Shatter(q); return; }
                q.speed=0;
                q.life=weapon.duration;
                q.velocity=default;
            }
            switch (q.type)
            {
                case Generator: return;
                case Sentinel when q.cooldown > 0: return;
                case Sentinel: case Comet: case Missile: case Limpet: turn = weapon.turnRate; break;
                case Satellite:
                    q.angle += weapon.turnRate*Step;
                    q.position = Wrap(s.position+q.Forward*weapon.muzzle);
                    if (q.cooldown<=0 && Defense(q,s,target,weapon.range,false,weapon.damage))
                        q.cooldown+=weapon.period;
                    return;
                case Saw:
                    if (!q.held && d.magnitude < weapon.range && seeking)
                    {
                        q.speed = weapon.maxSpeed;
                        turn = weapon.turnRate;
                    }
                    else if (!q.held) q.velocity=default;
                    break;
                case Nuke:
                    q.speed = Mathf.Min(weapon.maxSpeed,q.speed+weapon.acceleration*Step);
                    turn = weapon.turnRate;
                    break;
                case Bolt when s.hull == Hull.Flagship && s.loadout.Trackers > 0:
                    // Each tracker removes one original tick from the turn interval.
                    turn = weapon.trackingAngle*24/Mathf.Max(1,weapon.period-s.loadout.Trackers);
                    break;
                case Bubble:
                    if (q.cooldown<=0)
                    {
                        q.angle += Range(-weapon.drift,weapon.drift);
                        q.cooldown+=weapon.period;
                    }
                    turn=weapon.turnRate;
                    break;
                case Plasma:
                    int decay = (int)((q.age + 1e-9) / Mathf.Max(1,weapon.period));
                    q.damage = weapon.damage <= 0 ? 0 : Mathf.Clamp(weapon.damage-decay,1,q.hp);
                    q.radius = weapon.radius+decay;
                    turn=weapon.turnRate;
                    break;
                case Crew: case Marine: case Fighter: case Dogi:
                    if (q.type==Crew || q.type==Fighter && q.life<weapon.duration)
                    {
                        aim=Angle(Delta(q,s));
                        seeking=true;
                        if (Impacts.Trace(s,Delta(s,q),Vector2.zero,Impacts.Radius(q))<=1)
                        {
                            s.Rescue(1);
                            Emit(Signal.Extra,s.position,q.type==Crew ? -1 : (int)s.hull*100+3);
                            q.hp=0;
                            return;
                        }
                    }
                    else if (q.type==Fighter && d.magnitude<weapon.range && seeking)
                    {
                        aim+=weapon.spread;
                        if (q.cooldown<=0)
                        {
                            Emit(Signal.Beam,q.position,(int)s.hull,d);
                            Extra(s,2);
                            Damage(target,weapon.damage);
                            q.cooldown+=weapon.period;
                        }
                    }
                    turn=weapon.turnRate;
                    break;
            }
            if (turn is float turnRate)
            {
                if (seeking) q.angle = Mathf.MoveTowardsAngle(q.angle,aim,turnRate*Step);
                q.velocity=q.Forward*q.speed;
            }
            if (q.type!=Napalm && q.type!=Saw) Gravity(q);
            q.position=Wrap(q.position+q.velocity*Step);
        }

        // Swept circles in relative coordinates prevent fast rounds passing
        // through small ships, including at either seam of the world.
        bool Hits(Body a, Body b)
        {
            Vector2 start=Wrap(a.previous-b.previous);
            Vector2 path=Wrap(a.position-b.position-start);
            return Impacts.Trace(b,start,path,Impacts.Radius(a))<=1;
        }

        void HitShip(Shot q, Ship s)
        {
            if (s.phase>0 || !Hits(q,s)) return;
            if (s.hull == Hull.SaMatra)
            {
                if (q.type != Satellite) q.hp = 0;
                return;
            }
            switch (q.type)
            {
                case Generator: return;
                case Comet: case Sentinel: Repel(q,s); return;
                case Satellite: case Fighter: return;
                case Dogi:
                    if (q.cooldown <= 0)
                    {
                        var dogi = q.Definition;
                        s.Energy(-dogi.drain);
                        s.velocity += q.Forward*dogi.impulse;
                        q.angle+=180;
                        q.cooldown+=dogi.period;
                        Extra(q.owner,2);
                    }
                    return;
                case Marine:
                    if (s.shield<=0) { s.boarders++; Extra(q.owner,2); }
                    break;
                case Crew:
                    if (s.hull!=Hull.Probe) { s.Rescue(1); Emit(Signal.Extra,s.position,-1); }
                    break;
                case Confuse: if (s.shield<=0) s.confusion=q.Definition.duration; break;
                case Limpet: if (s.shield<=0) { s.limpets++; Extra(q.owner,2); } break;
                default:
                    Damage(s,q.damage);
                    if (q.type==Shell) s.velocity+=q.Forward*q.Definition.impulse;
                    break;
            }
            q.hp=0;
        }

        void Projectiles()
        {
            int active=shots.Count;
            for (int i=0; i<active; i++)
            {
                var q=shots[i];
                q.Snapshot();
                if (q.hp<=0) continue;
                q.age+=Frame;
                CountDown(ref q.cooldown);
                Guide(q,q.owner==player ? enemy : player);
            }
            for (int i=0; i<active; i++)
            {
                var q=shots[i];
                if (q.hp<=0) continue;
                if (Appearing(q))
                {
                    CountDown(ref q.life);
                    if (q.life<=0) q.hp=0;
                    continue;
                }
                if (planet && Hits(q,globe)) q.hp=0;
                if (q.type!=Satellite && q.hp>0)
                    foreach (var rock in rocks)
                        if (rock.rubble<=0 && Hits(q,rock)) { Break(rock); q.hp--; break; }
                for (int j=0; j<i && q.hp>0; j++)
                {
                    var b=shots[j];
                    // Unlike the cannon, the B.U.T.T. lacks IGNORE_SIMILAR.
                    if (b.hp<=0 || Appearing(b) ||
                        q.owner==b.owner && q.type!=Rear && b.type!=Rear || !Hits(q,b)) continue;
                    if (b.type == Generator || q.type == Generator)
                    {
                        var node = b.type == Generator ? b : q;
                        var hit = node == b ? q : b;
                        node.hp -= hit.damage;
                        if (hit.type != Satellite) hit.hp = 0;
                        continue;
                    }
                    b.hp-=Mathf.Max(1,q.damage);
                    q.hp-=Mathf.Max(1,b.damage);
                }
                if (q.hp>0) HitShip(q,q.owner==player ? enemy : player);
                if (q.hp>0 && (q.type==Rear || q.type==Plasma && q.age>q.Definition.duration)) HitShip(q,q.owner);
                CountDown(ref q.life);
                if (q.life<=0) q.hp=0;
            }
            for (int i=shots.Count-1; i>=0; --i)
                if (shots[i].hp<=0)
                {
                    var q=shots[i];
                    if (q.type==Dogi) Extra(q.owner,3);
                    if (q.life>0) Emit(Signal.Spark,q.position);
                    shots.RemoveAt(i);
                }
        }
    }
}
