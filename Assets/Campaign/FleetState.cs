// Campaign clock and fleet movement adapted from UQM clock.c and gameev.c.
// Copyright Paul Reiche, Fred Ford and UQM contributors. GPL-2.0-or-later.
using System;
using UnityEngine;
using static UQM.Campaign.FleetId;
using static UQM.Campaign.CampaignEvent;

namespace UQM.Campaign
{
    // Location and strength belong to the captain. Changes of orders can
    // occur anywhere along a journey, including during a second mission.
    [Serializable]
    internal sealed class FleetState
    {
        public Vector2Int location, destination, knownLocation;
        public int strength, knownStrength, days, loss, fraction, error = 127;
        public string arrival;

        public FleetState(AlienRegion region)
        {
            location = region.Home;
            strength = region.InitialStrength;
        }

        public FleetState Snapshot() => (FleetState)MemberwiseClone();

        static bool OnMap(Vector2Int point) => point.x is >= 0 and <= 9999 && point.y is >= 0 and <= 9999;
        public bool ValidFor(int race) => OnMap(location) && OnMap(destination) && OnMap(knownLocation) &&
            (AlienRegion.All[race].InitialStrength == AlienRegion.Infinite
                ? strength is 0 or AlienRegion.Infinite : strength is >= 0 and <= 2794) &&
            knownStrength is >= 0 and <= 2794 && days is >= 0 and <= 255 &&
            loss is >= 0 and <= 128 && fraction is >= 0 and <= 255 && error is >= 0 and <= 255 &&
            (string.IsNullOrEmpty(arrival) || days > 0 && (race,arrival) is (Pkunk,Migration) or
                (Thraddash,Raid) or (Ilwrath,Invasion) or (Mycon,Ambush) or (Utwig,Intervention) or (KohrAh,DeathMarch));

        public void Discover()
        {
            if (knownStrength > 0 || strength is 0 or AlienRegion.Infinite) return;
            knownLocation = location;
            knownStrength = 1; // build.c SPHERE_TRACKING starts with a dot.
        }

        public void Travel(Vector2Int target, int duration, string onArrival = null)
        {
            destination = target;
            days = duration;
            arrival = onArrival;
        }

        public void Attrition(int amount, int duration, bool keepRemainder = false)
        {
            loss = amount / duration;
            fraction = (amount % duration << 8) / duration;
            if (!keepRemainder) error = 127;
        }

        public void CeaseFire() => loss = fraction = 0;

        public void StandDown()
        {
            days = 0;
            arrival = null;
            destination = location;
        }

        public void Remove()
        {
            strength = 0;
            StandDown();
            CeaseFire();
        }

        // The C implementation uses signed integer division towards zero
        // and an unsigned byte accumulator for fractional losses.
        public string Tick()
        {
            strength -= loss + (error <= fraction ? 1 : 0);
            error = (error - fraction) & 255;
            if (strength <= 0 || days == 0) return null;
            location += (destination - location) / days;
            if (--days != 0) return null;
            string next = arrival;
            arrival = null;
            return next;
        }
    }
}
