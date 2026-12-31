// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class DeepChildrenQuest : Quest
    {
        internal DeepChildrenQuest(QuestBook book) : base(book,"children") { }

        public override bool CheckStarted() => Story["KNOW_ABOUT_SHATTERED"] > 0;
        public override bool CheckCompleted() => Story["KNOW_ABOUT_SHATTERED"] == 3;

        static int Casing(WorldRecord world) => world.PlanetIndex == 0 && world.MoonIndex == -1 ?
            world.StarId switch { 157 => 0, 124 => 1, 166 => 2, _ => -1 } : -1;

        protected internal override void OnSurvey(WorldRecord world)
        {
            if (Casing(world) >= 0 && !CheckStarted()) Story["KNOW_ABOUT_SHATTERED"] = 1;
        }

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            var index = Casing(world);
            if (item.Kind == 1 && index >= 0) Story["EGG_CASE" + index + "_ON_SHIP"] = 1;
        }
    }
}
