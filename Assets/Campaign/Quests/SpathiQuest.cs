// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class SpathiQuest : Quest
    {
        internal SpathiQuest(QuestBook book) : base(book,"spathi") => Listen(Shield,Withdraw);

        public bool Shielded => Story["SPATHI_SHIELDED_SELVES"] != 0;
        public bool Cleared => Story["SPATHI_CREATURES_ELIMINATED"] != 0;
        public int? WithdrawalDay => Due(Shield);
        public bool CheckCouncil() => !Shielded && !Story.Gone(Spathi);
        public override bool CheckStarted() => Story["SPATHI_QUEST"] != 0 ||
            Story["SPATHI_CREATURES_EXAMINED"] != 0 || WithdrawalDay.HasValue;
        public override bool CheckCompleted() => Shielded || Story.Allied(Spathi);
        public override bool CheckFailed() => Story.Gone(Spathi) && !Shielded;

        protected internal override void OnLanding(WorldRecord world, Visit visit)
        {
            // genspa.c counts distinct depleted sites even on a lander loss.
            if ((world.StarId,world.PlanetIndex,world.MoonIndex) != (222,0,-1) || world.RetrievedLife == 0) return;
            Story["SPATHI_CREATURES_EXAMINED"] = 1;
            if (world.ClearedEvilOnes) Story["SPATHI_CREATURES_ELIMINATED"] = 1;
        }

        void Withdraw()
        {
            if (Profile.CurrentStar == 222) Schedule(Shield,days:7);
            else if (Story.FleetStrength(Spathi) > 0)
            {
                Story["SPATHI_SHIELDED_SELVES"] = 1;
                Story.Ally(Spathi,false);
                Fleet(Spathi).Remove();
            }
        }
    }
}
