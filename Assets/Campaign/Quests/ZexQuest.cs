// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class ZexQuest : Quest
    {
        internal ZexQuest(QuestBook book) : base(book,"zex") { }

        public override bool CheckStarted() => Story["KNOW_ZEX_WANTS_MONSTER"] != 0 || Story["VUX_BEAST"] != 0;
        public override bool CheckCompleted() => Story["SHOFIXTI_MAIDENS"] != 0;
        public bool CheckGuards() => !Story.Gone(FleetId.Vux) && Story["ZEX_IS_DEAD"] == 0;

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (world.Is(496) && item.Kind == 2 && item.Type == 25)
                Story["VUX_BEAST"] = Story["VUX_BEAST_ON_SHIP"] = 1;
            if (world.Is(118) && item.Kind == 1)
                Story["SHOFIXTI_MAIDENS"] = Story["MAIDENS_ON_SHIP"] = 1;
        }
    }
}
