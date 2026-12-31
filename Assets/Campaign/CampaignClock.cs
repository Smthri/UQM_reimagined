// Campaign clock and fleet movement adapted from UQM clock.c and gameev.c.
// Copyright Paul Reiche, Fred Ford and UQM contributors. GPL-2.0-or-later.
using System;
using System.Collections.Generic;

namespace UQM.Campaign
{
    // Clock ordering is shared by all quests. Each quest owns the actual
    // reaction to a dated event or an immediate fleet arrival.
    public sealed class CampaignClock
    {
        static readonly DateTime Epoch = new(2155,2,17);
        public const int SecondsPerDay = 24;
        static readonly double MaxSeconds = (DateTime.MaxValue - Epoch).Days * SecondsPerDay;

        readonly QuestBook quests;
        readonly Dictionary<string,Action> handlers = new();
        CampaignState Story => quests.Story;
        List<CampaignState.Pending> Orders => Story.events;
        double error;

        public int Days => (int)(Story.elapsedSeconds / SecondsPerDay);
        public DateTime Date => DateOf(Days);
        public static DateTime DateOf(int day) => Epoch.AddDays(day);
        internal event Action DayStarted;

        internal CampaignClock(QuestBook quests) => this.quests = quests;
        internal void Register(string id, Action handler) => handlers.Add(id,handler);

        internal void Start()
        {
            DayStarted?.Invoke();
            quests.War.SetDeadline();
        }

        // clock.c uses 24 seconds per interplanetary day. Compensate each
        // fractional addition so different tick rates reach midnight together.
        public void Advance(double seconds)
        {
            if (Story.CampaignLost || seconds == 0) return;
            double before = Story.elapsedSeconds;
            double increment = seconds - error;
            double next = before + increment;
            if (!double.IsFinite(next) || seconds < 0 || next > MaxSeconds)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            error = (next - before) - increment;
            double midnight = Math.Round(next / SecondsPerDay) * SecondsPerDay;
            if (Math.Abs(next - midnight) < 1e-8)
            {
                next = midnight;
                error = 0;
            }

            // Publish each intervening date before its callbacks. A time
            // skip can start several journeys, or even end the campaign.
            for (int day = Days + 1, end = (int)(next / SecondsPerDay); day <= end; ++day)
            {
                Story.elapsedSeconds = day * SecondsPerDay;
                AdvanceDay();
                if (Story.CampaignLost) return;
                var captain = quests.Profile;
                if (captain.Transit.Active && !captain.Transit.Quasi) captain.Encounters.Daily(captain);
            }
            Story.elapsedSeconds = next;
        }

        // MoveGameClockDays resets the clock to the start of the destination day.
        public void SkipDays(int days)
        {
            if (days == 0) return;
            error = 0;
            Advance(((double)Days + days) * SecondsPerDay - Story.elapsedSeconds);
        }

        internal bool Valid
        {
            get
            {
                if (!double.IsFinite(Story.elapsedSeconds) || Story.elapsedSeconds < 0 ||
                    Story.elapsedSeconds > MaxSeconds) return false;
                if (Story.fleets?.Length != AlienRegion.All.Length || Orders == null) return false;
                for (int race = 0; race < Story.fleets.Length; ++race)
                    if (Story.fleets[race]?.ValidFor(race) != true) return false;
                int last = int.MaxValue;
                foreach (var order in Orders)
                {
                    if (order.day <= Days || order.day > last || string.IsNullOrEmpty(order.id) ||
                        !handlers.ContainsKey(order.id)) return false;
                    last = order.day;
                }
                return true;
            }
        }

        internal void Cancel(string id) => Orders.RemoveAll(order => order.id == id);

        internal int? Due(string id)
        {
            for (int i = Orders.Count - 1; i >= 0; --i)
                if (Orders[i].id == id) return Orders[i].day;
            return null;
        }

        // The earliest order is last, with equal dates in FIFO order when
        // popped. Most days have nothing due and only check the last date.
        void Queue(string id, int day)
        {
            if (!handlers.ContainsKey(id)) throw new InvalidOperationException("Unknown UQM event " + id);
            int i = Orders.Count;
            while (i > 0 && Orders[i - 1].day <= day) --i;
            Orders.Insert(i,new CampaignState.Pending { id = id, day = day });
        }

        internal void Schedule(string id, int months = 0, int days = 0, int years = 0)
        {
            if (months == 0 && days == 0 && years == 0) handlers[id]();
            else Queue(id,RelativeDay(months,days,years));
        }

        // ValidateEvent carries surplus days into the following month. A
        // straight AddMonths would silently clamp a 31st to the last day.
        int RelativeDay(int months, int days, int years)
        {
            if (months == 0 && years == 0) return Days + days;
            var start = Date;
            var first = new DateTime(start.Year, start.Month, 1).AddMonths(years * 12 + months);
            return (first - Epoch).Days + start.Day - 1 + days;
        }

        void AdvanceDay()
        {
            DayStarted?.Invoke();
            // The repeating growth event is queued just one day ahead. All
            // dated orders precede it, with ties in their original FIFO order.
            while (Orders.Count > 0 && Orders[^1].day <= Days)
            {
                var next = Orders[^1];
                Orders.RemoveAt(Orders.Count - 1);
                handlers[next.id]();
            }

            // Arrival handlers run inside the race loop. A fleet receiving new
            // orders before its own turn can already act on them today.
            var fleets = Story.fleets;
            for (int race = 0; race < fleets.Length; ++race)
            {
                if (Story.FleetStrength(race) is 0 or AlienRegion.Infinite) continue;
                var fleet = fleets[race];
                string arrival = fleet.Tick();
                if (fleet.strength <= 0) Story.SetGone(race);
                else if (!string.IsNullOrEmpty(arrival)) handlers[arrival]();
            }
        }
    }
}
