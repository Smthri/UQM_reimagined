// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UnityEngine;

namespace UQM.Campaign
{
    public sealed class TalkingPetQuest : Quest
    {
        internal TalkingPetQuest(QuestBook book) : base(book,"pet") { }

        public static readonly Vector2Int Wake = new(5288,4892);
        public bool Aboard => Story.PetAboard;
        public bool Hypnotized => Story.Hypnotized;
        public override bool CheckStarted() => Story["LEARNED_TALKING_PET"] != 0 ||
            Story["TALKING_PET_HOME_VISITS"] != 0 || Hypnotized || Story["UMGAH_ZOMBIE_BLOBBIES"] != 0;
        public override bool CheckCompleted() => Aboard || Story["TALKING_PET"] != 0;

        public bool CheckHomeEncounter() => Story["UMGAH_ZOMBIE_BLOBBIES"] != 0 ||
            Story.Gone(FleetId.Umgah) && !CheckCompleted();

        public bool CheckNearbyShip() => Profile.Transit.Active ? Profile.Encounters.Groups.Count != 0 :
            Profile.Patrols?.Star == Profile.CurrentStar && Profile.Patrols.Groups.Exists(g => g.Available);

        internal void LoseControl(Vector2Int start)
        {
            // genpet.c advances time before entering HyperSpace. The jump
            // and the costs are committed together by the dialogue checkpoint.
            Profile.Clock.SkipDays(15);
            if (Story.CampaignLost) return;
            Profile.Ship.Fuel -= (int)Vector2Int.Distance(start,Wake) + 50;
            if (Profile.Ship.Fuel < 500) Profile.Ship.Fuel = Random.Range(5,10) * 100;
            Profile.WakeInHyperspace(Wake);
        }
    }
}
