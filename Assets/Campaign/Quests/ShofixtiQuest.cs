// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using System;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class ShofixtiQuest : Quest
    {
        internal ShofixtiQuest(QuestBook book) : base(book,"shofixti") => Listen(Return,Repopulate);

        public bool Recruited => Story["SHOFIXTI_RECRUITED"] != 0;
        public int? ReturnDay => Due(Return);
        public bool CheckSurvivor() => !Recruited && (Story["SHOFIXTI_KIA"] == 0 ||
            Story["SHOFIXTI_BRO_KIA"] == 0 && Story["MAIDENS_ON_SHIP"] != 0);
        public override bool CheckStarted() => Recruited || Story["SHOFIXTI_VISITS"] != 0 ||
            Story["SHOFIXTI_KIA"] != 0 || Story["MAIDENS_ON_SHIP"] != 0;
        public override bool CheckCompleted() => Story.Allied(FleetId.Shofixti);
        public override bool CheckFailed() => Story["SHOFIXTI_BRO_KIA"] != 0 && !Recruited;

        internal void SurvivorLost()
        {
            if (Story["SHOFIXTI_KIA"] == 0)
            {
                Story["SHOFIXTI_KIA"] = 1;
                Story["SHOFIXTI_VISITS"] = 0;
            }
            else Story["SHOFIXTI_BRO_KIA"] = 1;
        }

        void Repopulate()
        {
            Story.Ally(FleetId.Shofixti,true);
            Story.crewCost = Math.Max(1,Story.crewCost - 2);
            Story["CREW_PURCHASED0"] = Story["CREW_PURCHASED1"] = 0;
        }
    }
}
