// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class ThraddashQuest : Quest
    {
        internal ThraddashQuest(QuestBook book) : base(book,"thraddash") => Listen(Raid,Advance);

        public int Phase => Story["THRADD_MISSION"];
        public bool Away => Phase is >= 1 and <= 3;
        public override bool CheckStarted() => Phase > 0;
        public override bool CheckCompleted() => Phase >= 4;
        public override bool CheckFailed() => Story.Gone(Thraddash) && !CheckCompleted();

        void Advance()
        {
            var fleet = Fleet(Thraddash);
            int stage = Story["THRADD_MISSION"];
            if (fleet.strength > 0 && stage < 3)
            {
                if (stage == 2)
                {
                    fleet.CeaseFire();
                    fleet.Travel(Home(Thraddash),Routes.thraddashDays,Raid);
                }
                else
                {
                    int days = stage == 0 ? Routes.thraddashDays : Routes.thraddashBattleDays;
                    if (stage == 1) fleet.Attrition(fleet.strength / 2,days);
                    fleet.Travel(Routes.thraddashRaid,days,Raid);
                }
            }
            Story["THRADD_MISSION"] = stage + 1;
            if (stage == 3 && Story["ILWRATH_FIGHT_THRADDASH"] != 0) Book.Ilwrath.ResumeBattle();
        }
    }
}
