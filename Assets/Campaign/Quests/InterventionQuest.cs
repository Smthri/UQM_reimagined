// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class InterventionQuest : Quest
    {
        internal InterventionQuest(QuestBook book) : base(book,"intervention") => Listen(Intervention,Advance);

        public int Phase => Story["UTWIG_SUPOX_MISSION"];
        public bool AtFront => Phase is > 1 and < 5;
        public override bool CheckStarted() => Phase > 0;
        public override bool CheckCompleted() => Phase >= 6;
        public override bool CheckFailed() => Story.Gone(Utwig) && !CheckCompleted();

        void Advance()
        {
            var utwig = Fleet(Utwig);
            var supox = Fleet(Supox);
            int stage = Story["UTWIG_SUPOX_MISSION"];
            if (utwig.strength > 0 && stage < 5)
            {
                if (stage == 1)
                {
                    Schedule(Intervention,days:Routes.interventionHalfDays);
                    utwig.Attrition(utwig.strength / 2,2 * Routes.interventionHalfDays);
                    if (supox.strength > 1) supox.Attrition(supox.strength / 2,2 * Routes.interventionHalfDays);
                    Story["UTWIG_WAR_NEWS"] = Story["SUPOX_WAR_NEWS"] = 0;
                }
                else if (stage == 2)
                {
                    Schedule(Intervention,days:Routes.interventionHalfDays);
                    ++stage; // The original jumps straight from phase 2 to 4.
                }
                else
                {
                    if (stage == 0)
                    {
                        utwig.Travel(Routes.utwigFront,Routes.interventionDays,Intervention);
                        supox.Travel(Routes.supoxFront,Routes.interventionDays);
                    }
                    else
                    {
                        utwig.CeaseFire();
                        supox.CeaseFire();
                        Story["UTWIG_WAR_NEWS"] = Story["SUPOX_WAR_NEWS"] = 0;
                        utwig.Travel(Home(Utwig),Routes.interventionDays,Intervention);
                        supox.Travel(Home(Supox),Routes.interventionDays);
                    }
                    Story["UTWIG_VISITS"] = Story["UTWIG_INFO"] = 0;
                    Story["SUPOX_VISITS"] = Story["SUPOX_INFO"] = 0;
                }
            }
            Story["UTWIG_SUPOX_MISSION"] = stage + 1;
        }
    }
}
