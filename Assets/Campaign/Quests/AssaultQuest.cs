// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
namespace UQM.Campaign
{
    public sealed class AssaultQuest : Quest
    {
        internal AssaultQuest(QuestBook book) : base(book,"assault") { }

        public bool Diverted => Story["URQUAN_MESSED_UP"] != 0;
        public bool Refitted => Story["CHMMR_BOMB_STATE"] >= 2;
        public bool RefitBriefing => Story["CHMMR_BOMB_STATE"] == 2;
        public bool BombReady => Story["CHMMR_BOMB_STATE"] == 3;
        public bool CheckBlockade() => !CheckCompleted() && !Diverted;
        public bool CheckDiversion() => CheckBlockade() && BombReady && Book.Pet.Aboard;
        public override bool CheckStarted() => Story["AWARE_OF_SAMATRA"] != 0 ||
            Story["CHMMR_BOMB_STATE"] > 0 || Diverted;
        public override bool CheckCompleted() => Story.SaMatraDestroyed;
        public override bool CheckFailed() => Story.CampaignLost;

        internal void CompleteRefit()
        {
            Book.Clock.SkipDays(14);
            // When the station is available its briefing finishes the refit.
            if (!Story.CampaignLost && !Book.Starbase.Available) Story["CHMMR_BOMB_STATE"] = 3;
        }

        internal void Win()
        {
            if (CheckCompleted()) return;
            Story.SaMatraDestroyed = true;
            Book.War.EndMarch();
            Profile.RecordVictory();
        }
    }
}
