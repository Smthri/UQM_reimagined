// Adapted from UQM gameev.c, copyright Paul Reiche, Fred Ford and UQM contributors.
// GPL-2.0-or-later. Coordinates are in tenths of one chart unit.
using System;
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class KohrAhWarQuest : Quest
    {
        internal KohrAhWarQuest(QuestBook book) : base(book,"war")
        {
            Listen(Victory,Deadline);
            Listen(DeathMarch,Advance);
        }

        public bool Frenzy => Story["KOHR_AH_FRENZY"] != 0;
        public int? DeadlineDay => Due(DeathMarch) ?? Due(Victory);
        public override bool CheckStarted() => DeadlineDay.HasValue || Frenzy;
        public override bool CheckCompleted() => Story.SaMatraDestroyed;
        public override bool CheckFailed() => Story.CampaignLost;

        internal void SetDeadline() => Schedule(Victory,years:4);

        // The remake allows flight after victory. Cancel even a march
        // already in progress so the Marauders cannot finish one last leg.
        internal void EndMarch()
        {
            Book.Clock.Cancel(Victory);
            Book.Clock.Cancel(DeathMarch);
            Fleet(KohrAh).StandDown();
        }

        void Deadline()
        {
            if (Book.Intervention.CheckStarted()) Schedule(DeathMarch,years:1);
            else Advance();
        }

        void Advance()
        {
            if (CheckCompleted() || CheckFailed()) return;
            if (!Frenzy && Profile.CurrentStar == 313)
            {
                Schedule(DeathMarch,days:7);
                return;
            }
            var fleet = Fleet(KohrAh);
            var target = Home(Earthling); // Sol is always last.
            int nearest = int.MaxValue;
            for (int race = 0; race < Story.fleets.Length; ++race)
            {
                if (race is KohrAh or UrQuan || Story.FleetStrength(race) == AlienRegion.Infinite) continue;
                var other = Fleet(race).location;
                int distance = (other - fleet.location).sqrMagnitude;
                if (distance == 0) Story.SetGone(race);
                else if (Story.FleetStrength(race) != 0 && (distance < nearest || race == Druuge))
                {
                    nearest = distance;
                    target = other;
                    if (race == Druuge) break;
                }
            }
            if (target == fleet.location)
            {
                Story["KOHR_AH_KILLED_ALL"] = 1;
                return;
            }

            Story["KOHR_AH_FRENZY"] = 1;
            Story["KOHR_AH_VISITS"] = Story["KOHR_AH_REASONS"] = Story["KOHR_AH_PLEAD"] = 0;
            Story["KOHR_AH_INFO"] = Story["URQUAN_VISITS"] = 0;
            int duration = Math.Clamp((int)Math.Sqrt((target - fleet.location).sqrMagnitude) / Routes.marchUnitsPerDay, 1, 255);
            fleet.Travel(target,duration,DeathMarch);
        }
    }
}
