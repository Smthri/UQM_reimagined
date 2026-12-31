// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;
using UQM.Hyperspace;

namespace UQM.Campaign
{
    public sealed class PortalQuest : Quest
    {
        internal PortalQuest(QuestBook book) : base(book,"portal") => book.Clock.DayStarted += UpdateGate;

        public bool GateOpen => Story["ARILOU_SPACE"] != 0;
        public bool HasSpawner => Story["PORTAL_SPAWNER_ON_SHIP"] != 0;
        public bool WarpPodRecovered => Story["PORTAL_KEY"] != 0;
        public override bool CheckStarted() => Story["MET_ARILOU"] != 0 || WarpPodRecovered;
        public override bool CheckCompleted() => HasSpawner;

        void UpdateGate() => Story["ARILOU_SPACE"] = StarCatalog.PortalOpen(Book.Clock.Date) ? 1 : 0;

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (item.Kind == 1 && world.Is(409,6) && !WarpPodRecovered)
                Story["PORTAL_KEY"] = Story["PORTAL_KEY_ON_SHIP"] = 1;
        }
    }
}
