// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
namespace UQM.Campaign
{
    public sealed class ChmmrQuest : Quest
    {
        internal ChmmrQuest(QuestBook book) : base(book,"procyon") { }

        public bool Unleashed => Story["CHMMR_UNLEASHED"] != 0;
        public bool CheckGuards() => !Unleashed && Story["SUN_DEVICE_ON_SHIP"] != 0 &&
            !Book.Ilwrath.Diverted && !Story.Gone(FleetId.Ilwrath);
        public override bool CheckStarted() => Story["CHMMR_HOME_VISITS"] != 0 ||
            Story["CHMMR_EMERGING"] != 0 || Story["SUN_DEVICE_ON_SHIP"] != 0;
        public override bool CheckCompleted() => Unleashed;
    }
}
