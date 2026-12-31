// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using System;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    public sealed class ProbeQuest : Quest
    {
        internal ProbeQuest(QuestBook book) : base(book,"probes")
        {
            book.Clock.DayStarted += UpdatePressure;
            Listen(Recall,ReducePressure);
        }

        public int Multiplier => Story["SLYLANDRO_MULTIPLIER"];
        public bool Recalling => Story["DESTRUCT_CODE_ON_SHIP"] != 0;
        public int? NextRecallDay => Due(Recall);
        public override bool CheckStarted() => Story["PLAYER_KNOWS_PROBE"] != 0 || Recalling;
        public override bool CheckCompleted() => Recalling && Multiplier == 0;

        void UpdatePressure()
        {
            if (!Recalling) Story["SLYLANDRO_MULTIPLIER"] = Math.Min(4,1 + Book.Clock.Days / 182);
        }

        void ReducePressure()
        {
            if (Multiplier > 0 && --Story["SLYLANDRO_MULTIPLIER"] > 0) Schedule(Recall,days:23);
        }
    }
}
