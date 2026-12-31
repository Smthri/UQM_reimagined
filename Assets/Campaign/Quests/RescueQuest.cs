// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class RescueQuest : Quest
    {
        internal RescueQuest(QuestBook book) : base(book,"rescue")
        {
            Listen(Distress,SendDistress);
            Listen(MissedRescue,Expire);
        }

        public bool UnderAttack => Story["ZOQFOT_DISTRESS"] == 1 && !Story.Gone(ZoqFotPik);
        public int? DeadlineDay => UnderAttack ? Due(MissedRescue) : null;
        public bool CheckHomeworld() => !Story.Gone(ZoqFotPik);
        public override bool CheckStarted() => UnderAttack || Due(Distress).HasValue;
        public override bool CheckCompleted() => Story.Allied(ZoqFotPik) && !CheckStarted();
        public override bool CheckFailed() => Story.Gone(ZoqFotPik);

        void SendDistress()
        {
            if (Profile.CurrentStar == 293) Schedule(Distress,days:7);
            else
            {
                Story["ZOQFOT_DISTRESS"] = 1;
                Schedule(MissedRescue,months:6);
            }
        }

        void Expire()
        {
            if (Profile.CurrentStar == 293) Schedule(MissedRescue,days:7);
            else if (Story["ZOQFOT_DISTRESS"] != 0)
            {
                Story["ZOQFOT_DISTRESS"] = 2;
                Story.SetGone(ZoqFotPik);
            }
        }
    }
}
