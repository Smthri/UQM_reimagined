// Campaign state adapted from UQM globdata.h, gameev.c and build.c.
// Copyright Paul Reiche, Fred Ford and UQM contributors. GPL-2.0-or-later.
using System;
using System.Collections.Generic;
using UnityEngine;
using static UQM.Campaign.FleetId;

namespace UQM.Campaign
{
    // One saveable state for dialogue, quests and fleet simulation. The log
    // only records information the player has received.
    [Serializable]
    public sealed partial class CampaignState : ISerializationCallbackReceiver
    {
        [Serializable] struct Field { public string key; public int value; }
        [Serializable] internal struct Pending { public string id; public int day; }

        [SerializeField] List<Field> values = new();
        [SerializeField] int allies = 1 << Earthling;
        [SerializeField] int extinct;
        [SerializeField] int tracked;
        [SerializeField] internal double elapsedSeconds;
        [SerializeField] internal List<Pending> events = new();
        [SerializeField] internal FleetState[] fleets = Array.ConvertAll(AlienRegion.All,r => new FleetState(r));
        // Hayes still needs PROBE_ILWRATH_ENCOUNTER after the fight. Keep
        // the guard dead between the victory and his next conversation.
        [SerializeField] internal bool starbaseDefended;
        [SerializeField] bool saMatraDestroyed;
        [SerializeField] internal int crewCost = 3;
        [SerializeField] internal int[] prices = { 10, 10, 10, 40, 15, 10, 0, 40, 0, 40, 0, 0, 0, 0 };

        // Unity serializes lists. Gameplay reads these fields frequently,
        // including every frame during flight, so keep a sparse lookup.
        [NonSerialized] Dictionary<string,int> flags = new();
        [NonSerialized] bool invalidFields;

        public int this[string key]
        {
            get => flags.TryGetValue(key,out int value) ? value : 0;
            set
            {
                int mask = Mask(key);
                if (mask == 0) throw new ArgumentException("Unknown UQM state " + key, nameof(key));
                value &= mask;
                if (value == 0) flags.Remove(key);
                else flags[key] = value;
            }
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
            values.Clear();
            foreach (var pair in flags) values.Add(new Field { key = pair.Key, value = pair.Value });
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            flags = new Dictionary<string,int>(values?.Count ?? 0);
            invalidFields = values == null;
            if (invalidFields) return;
            foreach (var field in values)
                if (field.value == 0 || (field.value & Mask(field.key)) != field.value ||
                    !flags.TryAdd(field.key,field.value))
                    invalidFields = true;
        }

        // Dialogue can be interrupted before a decision commits. It works
        // on its own copy, including the orders issued by its callbacks.
        internal CampaignState Snapshot()
        {
            var copy = (CampaignState)MemberwiseClone();
            copy.flags = new(flags);
            copy.values = new();
            copy.prices = (int[])prices.Clone();
            copy.events = new(events);
            copy.fleets = Array.ConvertAll(fleets,f => f.Snapshot());
            return copy;
        }

        public bool CampaignLost => this["KOHR_AH_KILLED_ALL"] != 0;
        public bool SaMatraDestroyed { get => saMatraDestroyed; internal set => saMatraDestroyed = value; }
        public bool HasTaaloShield => this["TAALO_PROTECTOR_ON_SHIP"] != 0;
        public bool HasCaster => this["UMGAH_BROADCASTERS_ON_SHIP"] != 0 || this["BURV_BROADCASTERS_ON_SHIP"] != 0;
        public bool PetAboard => this["TALKING_PET_ON_SHIP"] != 0;
        public bool Hypnotized => this["PLAYER_HYPNOTIZED"] != 0;
        public int Credits => this["MELNORME_CREDIT0"] | this["MELNORME_CREDIT1"] << 8;

        internal bool Valid => !invalidFields && prices?.Length == 14 && crewCost >= 0 &&
            !Array.Exists(prices,p => p < 0 || p > 255) && (extinct & allies) == 0 &&
            this["NEW_ALLIANCE_NAME"] <= 4;

        internal Vector2Int FleetLocation(int race) => fleets[race].location;
        internal int FleetStrength(int race) => Gone(race) || race == Spathi && this["SPATHI_SHIELDED_SELVES"] != 0
            ? 0 : fleets[race].strength;

        // The chart animates from the previous report. Encounters always
        // use the current fleet, even when the chart hasn't been opened.
        internal (Vector2 center, float radius) ChartReport(int race)
        {
            var fleet = fleets[race];
            int current = FleetStrength(race);
            if (current > 0) fleet.Discover();
            var previous = (fleet.knownLocation, AlienRegion.RadiusFor(fleet.knownStrength));
            fleet.knownLocation = fleet.location;
            fleet.knownStrength = current;
            return previous;
        }

        internal bool Gone(int race) => (extinct & 1 << race) != 0;
        internal bool Tracking(int race) => (tracked & 1 << race) != 0;
        internal void Track(int race)
        {
            tracked |= 1 << race;
            if (FleetStrength(race) > 0) fleets[race].Discover();
        }

        internal bool Allied(int race) => (allies & 1 << race) != 0;
        internal void Ally(int race, bool on)
        {
            if (on && !Gone(race)) allies |= 1 << race;
            else allies &= ~(1 << race);
        }

        internal void SetGone(int race)
        {
            extinct |= 1 << race;
            Ally(race,false);
            fleets[race].Remove();
        }
    }
}
