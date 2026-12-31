// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class CasterQuest : Quest
    {
        internal CasterQuest(QuestBook book) : base(book,"caster") { }

        public override bool CheckStarted() => Book.Spathi.Shielded || Story.HasCaster;
        public override bool CheckCompleted() => Story["UMGAH_BROADCASTERS"] != 0 ||
            Story["BURVIXESE_BROADCASTERS"] != 0;

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (item.Kind != 1) return;
            if (world.Is(222,0,0)) Story["UMGAH_BROADCASTERS"] = Story["UMGAH_BROADCASTERS_ON_SHIP"] = 1;
            if (world.Is(304,0,0)) Story["BURVIXESE_BROADCASTERS"] = Story["BURV_BROADCASTERS_ON_SHIP"] = 1;
        }
    }
}
