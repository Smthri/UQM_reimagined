// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class SyreenVaultQuest : Quest
    {
        internal SyreenVaultQuest(QuestBook book) : base(book,"vault") { }

        public bool HasShuttle => Story["SYREEN_SHUTTLE_ON_SHIP"] != 0;
        public int ReportNumber => CheckCompleted() ? 3 : HasShuttle ? 2 : 1;
        public override bool CheckStarted() => HasShuttle || Story["KNOW_SYREEN_VAULT"] != 0;
        public override bool CheckCompleted() => Story["SHIP_VAULT_UNLOCKED"] != 0;

        protected internal override void OnLanding(WorldRecord world, Visit visit)
        {
            if (world.Is(234,0,0) && visit.Gathered.Exists(i => i.Kind == 1))
                Story["KNOW_SYREEN_VAULT"] = 1;
        }

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (!world.Is(234,0,0) || item.Kind != 1 || !HasShuttle) return;
            Story["SHIP_VAULT_UNLOCKED"] = 1;
            Story["SYREEN_SHUTTLE_ON_SHIP"] = Story["SYREEN_HOME_VISITS"] = 0;
        }
    }
}
