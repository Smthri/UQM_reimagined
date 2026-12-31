// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class UmgahInvestigationQuest : Quest
    {
        internal UmgahInvestigationQuest(QuestBook book) : base(book,"umgah") =>
            Listen(Investigation,() => Story["ARILOU_CHECKED_UMGAH"] = 2);

        public int? ReportDay => Due(Investigation);
        public override bool CheckStarted() => Story["ARILOU_CHECKED_UMGAH"] != 0 || ReportDay.HasValue;
        public override bool CheckCompleted() => Story["ARILOU_CHECKED_UMGAH"] == 2;
    }
}
