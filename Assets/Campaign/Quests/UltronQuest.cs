// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class UltronQuest : Quest
    {
        internal UltronQuest(QuestBook book) : base(book,"ultron") { }

        public int Condition => Story["ULTRON_CONDITION"];
        public override bool CheckStarted() => Condition > 0;
        public override bool CheckCompleted() => Condition >= 4 || Story["UTWIG_HAVE_ULTRON"] != 0;

        public bool CheckPart(string part) => !Profile.Deployed && Condition is >= 1 and <= 3 &&
            part is "ROSY_SPHERE" or "AQUA_HELIX" or "CLEAR_SPINDLE" && Story[part + "_ON_SHIP"] != 0;

        // devices.c accepts all six orders of the three components.
        public bool TryFit(string part)
        {
            if (!CheckPart(part)) return false;
            Story[part + "_ON_SHIP"] = 0;
            ++Story["ULTRON_CONDITION"];
            Story["DISCUSSED_ULTRON"] = Story["SUPOX_ULTRON_HELP"] = 0;
            return true;
        }

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (item.Kind == 1 && world.Is(467) && Condition == 0) Story["ULTRON_CONDITION"] = 1;
        }
    }
}
