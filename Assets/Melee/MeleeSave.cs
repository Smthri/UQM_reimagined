using System;
using System.IO;
using UQM.Campaign;
using UQM.PlanetSurface;
using UnityEngine;

namespace UQM.Melee
{
    // Campaign duels embed this in BattleSave. Super Melee has no captain
    // and keeps its own slot outside the automatic choice of a campaign.
    [Serializable, Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal sealed partial class MeleeSave
    {
        public int Version, Ticks, Palette;
        public uint RandomState, BattleSeed;
        public bool Planet;
        public Vector2 Gravity, Size;
        public double PreviousTime, Elapsed;
        public GameplayClock Clock;
        public float Ready, Aftermath;
        public Ship Player, Enemy;
        public Body[] Rocks;
        public Shot[] Shots;
        public bool[] FiredByPlayer;

        internal static string FileName => Path.Combine(PlayerProfile.Root,"SuperMelee.json");
        internal static MeleeSave Pending { get; private set; }

        // Only the standalone file owns hardware. Campaign saves keep their
        // existing BattleSave format and always refit from the captain's ship.
        [Serializable]
        sealed class SuperMeleeSlot
        {
            public int Version;
            public MeleeSave Match;
            public Supplies PlayerFlagship, EnemyFlagship;
        }

        internal bool Write()
        {
            try
            {
                object slot = this;
                if (Player.hull == Hull.Flagship || Enemy.hull == Hull.Flagship)
                    slot = new SuperMeleeSlot {
                        Version = 2, Match = this, PlayerFlagship = Player.loadout, EnemyFlagship = Enemy.loadout
                    };
                PlayerProfile.WriteFile(FileName,JsonUtility.ToJson(slot));
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning(e.Message);
                return false;
            }
        }

        static bool Valid(Body b) => b != null && b.radius > 0 && float.IsFinite(b.position.sqrMagnitude) &&
            float.IsFinite(b.velocity.sqrMagnitude) && float.IsFinite(b.angle);
        static bool Fighter(Ship s, Hull? required, Supplies flagship = null)
        {
            if (!Valid(s) || (required.HasValue ? s.hull != required.Value : (uint)s.hull >= Fleet.Stats.Length))
                return false;
            var stats = flagship?.BattleStats ?? s.Stats;
            return s.crew >= 0 && s.crew <= stats.MaxCrew && s.energy >= 0 && s.energy <= stats.Energy;
        }

        internal bool ValidMatch(Supplies flagship = null, Hull? opponent = null, Supplies enemyFlagship = null) =>
            Version == 1 && RandomState != 0 && Ticks >= 0 && Palette is >= 0 and < 6 &&
            Size.x > 0 && Size.y > 0 && float.IsFinite(Size.sqrMagnitude) && float.IsFinite(Gravity.sqrMagnitude) &&
            PreviousTime >= 0 && PreviousTime <= Elapsed && double.IsFinite(Elapsed) && float.IsFinite(Ready) &&
            Aftermath >= 0 && float.IsFinite(Aftermath) &&
            Clock.Remainder is >= 0 and < 1 && Fighter(Player,flagship != null ? Hull.Flagship : null,flagship) &&
            Fighter(Enemy,enemyFlagship != null ? Hull.Flagship : opponent,enemyFlagship) &&
            Rocks?.Length == (opponent == Hull.SaMatra ? 0 : 5) &&
            Array.TrueForAll(Rocks,Valid) && Shots != null && Shots.Length == FiredByPlayer?.Length &&
            Array.TrueForAll(Shots,q => Valid(q) && ((uint)q.type <= (uint)Round.Satellite ||
                opponent == Hull.SaMatra && q.type is Round.Comet or Round.Sentinel));

        internal static MeleeSave Read()
        {
            try
            {
                string json = File.ReadAllText(FileName);
                var slot = JsonUtility.FromJson<SuperMeleeSlot>(json);
                if (slot?.Version == 1)
                {
                    var original = JsonUtility.FromJson<MeleeSave>(json);
                    return original?.ValidMatch() == true ? original : null;
                }
                if (slot?.Version != 2 || slot.Match == null) return null;
                var saved = slot.Match;
                var player = saved.Player?.hull == Hull.Flagship ? slot.PlayerFlagship : null;
                var enemy = saved.Enemy?.hull == Hull.Flagship ? slot.EnemyFlagship : null;
                if (player?.IsValid == false || enemy?.IsValid == false ||
                    !saved.ValidMatch(player,enemyFlagship:enemy)) return null;
                // Load Game also reads the two names before any arena exists.
                if (player != null) saved.Player.FitFlagship(player);
                if (enemy != null) saved.Enemy.FitFlagship(enemy);
                return saved;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }

        internal static bool Select()
        {
            Pending = Read();
            if (Pending == null) return false;
            PlayerProfile.ClearSelection();
            Fleet.Restore(Pending.Player,Pending.Enemy);
            return true;
        }

        internal static MeleeSave Take()
        {
            var saved = Pending;
            Pending = null;
            return saved;
        }
    }

    public sealed partial class Arena
    {
        internal MeleeSave Capture(GameplayClock clock, float ready, float aftermath)
        {
            // Generator HP belongs to the encounter, even between deployments.
            var rounds = Target == null ? shots : shots.FindAll(q => q.type != Round.Generator);
            return new MeleeSave {
                Version = 1, Ticks = ticks, Palette = palette, Planet = planet, Gravity = gravity, Size = Size,
                RandomState = random.state, BattleSeed = battleSeed,
                PreviousTime = previousTime, Elapsed = elapsed, Clock = clock,
                Ready = ready, Aftermath = aftermath,
                Player = player, Enemy = enemy, Rocks = rocks, Shots = rounds.ToArray(),
                FiredByPlayer = rounds.ConvertAll(q => q.owner == player).ToArray()
            };
        }

        internal Arena(MeleeSave saved, EscortDuel duel = null)
        {
            InEncounter = duel != null;
            ticks = saved.Ticks;
            previousTime = saved.PreviousTime;
            elapsed = saved.Elapsed;
            random.state = saved.RandomState;
            // Duels saved before the tactical RNG was added have only RandomState.
            battleSeed = saved.BattleSeed != 0 ? saved.BattleSeed : Math.Max(1u,saved.RandomState & int.MaxValue);
            Size = saved.Size;
            planet = saved.Planet;
            // The encounter owns the address. Older duels without one
            // retain the saved gravity well and Super Melee surface.
            Orbit = planet ? duel?.Planet : null;
            palette = saved.Palette;
            gravity = saved.Gravity;
            if (planet) globe = new Body { arena=this, position=gravity, previous=gravity, radius=GlobeRadius };
            player = saved.Player;
            enemy = saved.Enemy;
            player.arena = enemy.arena = this;
            if (duel?.Loadout != null) player.FitFlagship(duel.Loadout);
            Target = duel?.Target;
            if (Target != null) MountGenerators();
            rocks = saved.Rocks;
            foreach (var rock in rocks) rock.arena = this;
            // JSON stores values. Reconnect each projectile to the actual
            // pilot so targeting, held weapons and point defense still work.
            for (int i = 0; i < saved.Shots.Length; i++)
            {
                var shot = saved.Shots[i];
                shot.arena = this;
                shot.owner = saved.FiredByPlayer[i] ? player : enemy;
                shots.Add(shot);
            }
        }
    }
}
