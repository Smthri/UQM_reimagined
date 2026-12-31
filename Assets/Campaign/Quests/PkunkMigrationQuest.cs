// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using System;
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class PkunkMigrationQuest : Quest
    {
        internal PkunkMigrationQuest(QuestBook book) : base(book,"migration") => Listen(Migration,Advance);

        public bool Traveling => Fleet(Pkunk).days > 0;
        public bool Returning => Traveling && (Story["PKUNK_MISSION"] & 1) == 0;
        public int? DepartureDay => Due(Migration);
        public override bool CheckStarted() => DepartureDay.HasValue || Story["PKUNK_MISSION"] != 0;
        public override bool CheckCompleted() => Story["YEHAT_ABSORBED_PKUNK"] != 0;
        public override bool CheckFailed() => Story.Gone(Pkunk) && !CheckCompleted();

        void Advance()
        {
            var fleet = Fleet(Pkunk);
            if (fleet.strength == 0) return;
            int stage = Story["PKUNK_MISSION"];
            bool outbound = (stage & 1) != 0;
            if (fleet.days == 0 && stage != 0)
            {
                if (outbound || fleet.location == Routes.pkunkMeeting)
                {
                    Story["YEHAT_ABSORBED_PKUNK"] = 1;
                    Story.SetGone(Pkunk);
                    Story.Track(Yehat);
                    ++Story["PKUNK_MISSION"];
                    return;
                }
                if (fleet.location == Home(Pkunk) && Story["PKUNK_ON_THE_MOVE"] != 0)
                {
                    Story["PKUNK_ON_THE_MOVE"] = 0;
                    Schedule(Migration,months:3);
                    return;
                }
            }
            Story["PKUNK_ON_THE_MOVE"] = 1;
            Story["PKUNK_SWITCH"] = 0;
            ++Story["PKUNK_MISSION"];
            // Turning back on the departure day should not strand them forever.
            int duration = Math.Max(1,Routes.pkunkDays - fleet.days);
            fleet.Travel(outbound ? Home(Pkunk) : Routes.pkunkMeeting,duration,Migration);
        }
    }
}
