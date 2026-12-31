// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class YehatQuest : Quest
    {
        internal YehatQuest(QuestBook book) : base(book,"yehat") => Listen(Rebellion,Split);

        public bool CivilWar => Story["YEHAT_CIVIL_WAR"] != 0;
        public bool CheckReinforcements() => CivilWar && !Story.Gone(Yehat) && Profile.Ship.Fleet.Length < 12;
        public override bool CheckStarted() => Story["YEHAT_VISITS"] != 0 || Story["YEHAT_HOME_VISITS"] != 0;
        public override bool CheckCompleted() => CivilWar;
        public override bool CheckFailed() => !CivilWar && Story.Gone(Yehat);

        void Split()
        {
            Fleet(Rebels).strength = Fleet(Yehat).strength = Story.FleetStrength(Yehat) * 2 / 3;
            Fleet(Rebels).location = Routes.rebelBase;
            Story.Track(Rebels);
        }
    }
}
