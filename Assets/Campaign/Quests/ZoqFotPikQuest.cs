// Adapted from genzfpscout.c and comm/zoqfot.
using static UQM.Campaign.FleetId;

namespace UQM.Campaign
{
    public sealed class ZoqFotPikQuest : Quest
    {
        internal ZoqFotPikQuest(QuestBook book) : base(book,"zoq") { }

        // genzfpscout.c keeps a group reference from the first visit to
        // Rigel. Hayes stops sending directions then, even before a hail.
        public bool ScoutLocated => Story["ZOQFOT_GRPOFFS0"] != 0;
        internal void LocateScout() => Story["ZOQFOT_GRPOFFS0"] = 1;

        public bool Met => Story["MET_ZOQFOT"] != 0;
        public bool CheckScout() => !Met && !Story.Gone(ZoqFotPik);
        public override bool CheckStarted() => ScoutLocated || Met || Story["ZOQFOT_HOME_VISITS"] != 0;
        public override bool CheckCompleted() => Story.Allied(ZoqFotPik);
        public override bool CheckFailed() => Story.Gone(ZoqFotPik) || Story["ZOQFOT_HOSTILE"] != 0;
    }
}
