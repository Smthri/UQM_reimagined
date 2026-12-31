// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class MyconAmbushQuest : Quest
    {
        internal MyconAmbushQuest(QuestBook book) : base(book,"ambush") => Listen(Ambush,Advance);

        public bool Lured => Story["MYCON_FELL_FOR_AMBUSH"] != 0;
        public override bool CheckStarted() => Story["MYCON_AMBUSH"] != 0 || Lured || Fleet(Mycon).days > 0;
        public override bool CheckCompleted() => Story["MYCON_KNOW_AMBUSH"] != 0;
        public override bool CheckFailed() => Story.Gone(Mycon) && !CheckCompleted();

        void Advance()
        {
            var fleet = Fleet(Mycon);
            if (fleet.strength == 0) return;
            if (fleet.loss != 0 || fleet.fraction != 0)
            {
                Story["MYCON_KNOW_AMBUSH"] = 1;
                fleet.Travel(Home(Mycon),Routes.myconDays);
                fleet.CeaseFire();
            }
            else if (fleet.location != Routes.organon) fleet.Travel(Routes.organon,Routes.myconDays,Ambush);
            else
            {
                Schedule(Ambush,days:Routes.myconBattleDays);
                fleet.Attrition(fleet.strength / 2,Routes.myconBattleDays);
            }
        }
    }
}
