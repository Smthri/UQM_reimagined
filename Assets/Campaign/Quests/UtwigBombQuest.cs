// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class UtwigBombQuest : Quest
    {
        internal UtwigBombQuest(QuestBook book) : base(book,"bomb") { }

        public bool Sentries => !CheckCompleted() && !Story.Gone(FleetId.Utwig) && Story["UTWIG_HAVE_ULTRON"] == 0;
        public bool Ambush => !CheckCompleted() && !Sentries && !Story.Gone(FleetId.Druuge) && Story["BOMB_UNPROTECTED"] == 0;
        public bool CheckDetonation() => !Profile.Deployed && Story["UTWIG_BOMB_ON_SHIP"] != 0 &&
            !Book.Assault.Refitted;
        public override bool CheckStarted() => Story["REFUSED_ULTRON_AT_BOMB"] != 0 ||
            Story["UTWIG_HAVE_ULTRON"] != 0 || Story["BOMB_UNPROTECTED"] != 0;
        public override bool CheckCompleted() => Story["UTWIG_BOMB"] != 0;

        internal void DefeatAmbush() => Story["BOMB_UNPROTECTED"] = 1;

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (item.Kind != 1 || !world.Is(474,5,1)) return;
            Story["UTWIG_BOMB"] = Story["UTWIG_BOMB_ON_SHIP"] = 1;
            Story["DRUUGE_MANNER"] = 1;
            Story["DRUUGE_VISITS"] = Story["DRUUGE_HOME_VISITS"] = 0;
        }
    }
}
