// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class IlwrathQuest : Quest
    {
        internal IlwrathQuest(QuestBook book) : base(book,"ilwrath") => Listen(Invasion,ResumeBattle);

        public bool Diverted => Story["ILWRATH_DECEIVED"] != 0;
        public bool AtWar => Story["ILWRATH_FIGHT_THRADDASH"] != 0;
        public override bool CheckStarted() => Diverted || Fleet(Ilwrath).days > 0;
        public override bool CheckCompleted() => AtWar && Story.Gone(Ilwrath) && Story.Gone(Thraddash);
        public override bool CheckFailed() => Story.Gone(Ilwrath) && !CheckCompleted();

        internal void ResumeBattle()
        {
            var invaders = Fleet(Ilwrath);
            var defenders = Fleet(Thraddash);
            if (invaders.location == Routes.ilwrathBattle)
            {
                Story.SetGone(Ilwrath);
                Story.SetGone(Thraddash);
                return;
            }
            if (invaders.strength == 0) return;
            if (!AtWar && invaders.destination != Routes.ilwrathApproach)
            {
                invaders.Travel(Routes.ilwrathApproach,Routes.ilwrathDays,Invasion);
                return;
            }
            if (invaders.days == 0)
            {
                Story["ILWRATH_FIGHT_THRADDASH"] = Story["HELIX_UNPROTECTED"] = 1;
                Story["THRADD_VISITS"] = 0;
                Story.Ally(Thraddash, false);
                // The Ilwrath war carries over any fractional losses from the raid.
                invaders.Attrition(invaders.strength,Routes.ilwrathBattleDays,keepRemainder:true);
                defenders.Attrition(defenders.strength,Routes.ilwrathBattleDays,keepRemainder:true);
                invaders.Travel(Routes.ilwrathBattle,Routes.ilwrathBattleDays - 1,Invasion);
            }
            int raid = Story["THRADD_MISSION"];
            if (raid == 0 || raid > 3)
                defenders.Travel(Routes.ilwrathBattle,invaders.days + 1);
            else if (raid < 3)
            {
                defenders.Travel(Home(Thraddash),Routes.thraddashRecallDays,Raid);
                Story["THRADD_MISSION"] = 3;
            }
        }
    }
}
