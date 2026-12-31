// Adapted from gensol.c, starbase.c and comm/commander.
namespace UQM.Campaign
{
    public sealed class StarbaseQuest : Quest
    {
        internal StarbaseQuest(QuestBook book) : base(book,"defend") { }

        public bool Available => Story["STARBASE_AVAILABLE"] != 0;
        public bool WarningDelivered => Story["PROBE_MESSAGE_DELIVERED"] != 0;
        public bool UnderAttack => Story["PROBE_ILWRATH_ENCOUNTER"] != 0 && !CheckCompleted();
        public bool CheckMessenger() => !WarningDelivered && !UnderAttack && !CheckCompleted();
        public bool CheckBriefing() => Story["MOONBASE_ON_SHIP"] != 0 || Book.Assault.RefitBriefing;

        public override bool CheckStarted() => WarningDelivered || UnderAttack ||
            Profile.Patrols?.Groups.Exists(g => g.Race == FleetId.EarthProbe) == true;
        public override bool CheckCompleted() => Story.starbaseDefended || Available;

        // Hayes consumes the alarm flag in the next conversation. Between
        // those calls the defeated Avenger must stay gone, even on reload.
        internal void RepelAttack() => Story.starbaseDefended = true;

        internal void PrepareStation()
        {
            Book.Clock.SkipDays(14);
            if (!Story.CampaignLost) Story["STARBASE_VISITED"] = 0;
        }
    }

    public sealed class StarbasePowerQuest : Quest
    {
        internal StarbasePowerQuest(QuestBook book) : base(book,"power") { }

        public override bool CheckStarted() => Story["STARBASE_VISITED"] != 0;
        public override bool CheckCompleted() => Story["RADIOACTIVES_PROVIDED"] != 0 || Book.Starbase.Available;
    }
}
