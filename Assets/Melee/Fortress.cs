using UnityEngine;
using static UQM.Melee.Round;

namespace UQM.Melee
{
    // lastbat.c. This encounter is shared by successive deployments. Only the
    // generator damage carries over when an escort yields to the bomb carrier.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Fortress
    {
        internal static readonly ShipStats Stats = new("samatra","Sa-Matra","Comets","Sentinels",
            16,1,42,100, 0,0,0,0, 1,6);
        public const int Count = 8, HitPoints = 15;
        internal const float Diameter = 300;
        internal readonly Shot[] Nodes = new Shot[Count];
        public int Generators { get; private set; } = Count;
        public int Health { get; private set; } = Count * HitPoints;

        internal void Update()
        {
            Health = Generators = 0;
            foreach (var node in Nodes)
                if (node.hp > 0)
                {
                    ++Generators;
                    Health += node.hp;
                }
        }
    }

    public sealed partial class Arena
    {
        public readonly Fortress Target;

        void PrepareAssault()
        {
            player.MoveTo(new Vector2(0,-320));
            enemy.MoveTo(Vector2.zero);
            player.oldAngle = player.angle = enemy.oldAngle = enemy.angle = 0;
            MountGenerators();
            enemy.primary = enemy.Stats.Weapons.primary.duration;
            enemy.secondary = enemy.Stats.Weapons.secondary.duration;
        }

        void MountGenerators()
        {
            // The raised pods in the remake differ from lastbat.c's sprite
            // offsets. Use the prefab sockets for projectiles and guidance.
            var layout = SolarSystem.CelestialArt.SaMatra.GetComponentInChildren<SolarSystem.SaMatraShields>();
            for (int i = 0; i < Fortress.Count; ++i)
            {
                int hp = Target.Nodes[i]?.hp ?? Fortress.HitPoints;
                var node = Launch(enemy,Generator,0,enemy.Stats.Weapons.auxiliary);
                node.hp = hp;
                node.MoveTo(enemy.position + layout.Socket(i) * Fortress.Diameter);
                Target.Nodes[i] = node;
                if (hp <= 0) shots.Remove(node);
            }
        }

        Vector2 AimAtGenerator(Body from)
        {
            Vector2 direction = Delta(from,enemy);
            float best = float.PositiveInfinity;
            foreach (var node in Target.Nodes)
                if (node.hp > 0)
                {
                    var d = Delta(from,node);
                    if (d.sqrMagnitude >= best) continue;
                    direction = d;
                    best = d.sqrMagnitude;
                }
            return direction;
        }

        void Repel(Shot q, Ship s)
        {
            if (q.cooldown > 0) return;
            var guard = q.Definition;
            q.cooldown += guard.period;
            if (q.type == Comet) Damage(s,q.damage);
            else
            {
                // Keep the remake's outward push. A head-on approach can
                // cancel a purely additive impulse, so preserve lateral and
                // outward momentum only. Shields do not absorb recoil.
                if (guard.impulse > 0)
                {
                    var away = Delta(enemy,s).normalized;
                    if (away == Vector2.zero) away = q.Forward;
                    float inward = Mathf.Min(0,Vector2.Dot(s.velocity,away));
                    s.velocity = Vector2.ClampMagnitude(s.velocity + away*(guard.impulse-inward),650);
                    DelayControls(s);
                }
                // As in lastbat.c, the spent Sentinel stops until it rearms.
                q.velocity = Vector2.zero;
            }
        }

        void DefendFortress()
        {
            if (Target.Generators > 0)
            {
                CountDown(ref enemy.primary);
                CountDown(ref enemy.secondary);
                void SpawnGuard(Round type, Weapon guard, ref double timer)
                {
                    if (timer > 0) return;
                    timer += guard.interval;
                    if (Count(enemy,type) >= guard.count) return;
                    float angle = Angle(Delta(enemy,player)) + Range(-guard.spread,guard.spread);
                    Launch(enemy,type,angle,guard).MoveTo(Vector2.zero);
                    Emit(type == Comet ? Signal.Primary : Signal.Secondary,enemy.position,(int)Hull.SaMatra);
                }
                var weapons = enemy.Stats.Weapons;
                SpawnGuard(Comet,weapons.primary,ref enemy.primary);
                SpawnGuard(Sentinel,weapons.secondary,ref enemy.secondary);
            }
            if (player.phase > 0) return;
            Vector2 point = Delta(enemy,player);
            bool gate = Mathf.Abs(point.x) < 44 && point.y < 0;
            if (gate && Target.Generators == 0 && player.hull == Hull.Flagship)
            {
                if (point.y >= -63)
                {
                    enemy.crew = 0;
                    enemy.velocity = Vector2.zero;
                    player.phase = 10;
                }
                return;
            }

            // Resolve contact with the stationary shell in scaled coordinates.
            Vector2 radii = new Vector2(146,73) + Vector2.one*player.radius;
            Vector2 local = point / radii;
            if (local.sqrMagnitude >= 1) return;
            if (local.sqrMagnitude < .0001f) local = Vector2.down;
            var normal = (local / radii).normalized;
            player.position = Vector2.Scale(local.normalized,radii) + normal*.5f;
            player.velocity += normal * (110 - Vector2.Dot(player.velocity,normal));
            if (gate && Target.Generators > 0) Damage(player,1);
        }
    }
}
