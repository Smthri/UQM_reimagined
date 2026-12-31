using System;
using UQM.Campaign;
using UQM.Hyperspace;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Dialogue
{
    // The flight scene may be absent after a manual load. Its group lists
    // stay frozen while the channel is open, so an index identifies the
    // exact patrol even when several groups of the same race are nearby.
    [Serializable]
    public sealed class EncounterFleet
    {
        enum Origin { None, Patrol, HyperSpace }
        [SerializeField] Origin origin;
        internal bool Present => origin != Origin.None;
        [SerializeField] int index, race;
        // HyperSpace removes an interceptor from the map at first contact.
        // A hostile group rejoins the list at the pre-deployment checkpoint.
        [SerializeField] HyperEncounters.Group detached;

        public EncounterFleet(PlayerProfile p, SystemPatrolState.Group patrol)
        {
            origin = Origin.Patrol;
            index = p.Patrols.Groups.IndexOf(patrol);
            race = patrol.Race;
        }

        public EncounterFleet(HyperEncounters.Group interceptor)
        {
            origin = Origin.HyperSpace;
            index = -1;
            race = interceptor.Race;
            detached = interceptor;
        }

        public bool Valid(PlayerProfile p, string group)
        {
            // JsonUtility may materialize an empty inline object for a
            // conversation with no fleet, such as a call to the station.
            if (origin == Origin.None) return true;
            if ((uint)race >= AlienRegion.All.Length || AlienRegion.All[race].Group != group) return false;
            if (origin == Origin.Patrol)
                return p.Flight.Saved && p.Flight.Star == p.CurrentStar && p.Patrols?.Star == p.CurrentStar &&
                    (uint)index < p.Patrols.Groups.Count && p.Patrols.Groups[index].Race == race;
            if (origin != Origin.HyperSpace || !p.Transit.Active || index < -1 || index >= p.Encounters.Groups.Count)
                return false;
            var wake = index < 0 ? detached : p.Encounters.Groups[index];
            return wake?.ValidFlight == true && wake.Race == race;
        }

        public Action<int> Survivors(PlayerProfile p) => Survivors(p, null);

        internal Action<int> Survivors(PlayerProfile p, Action<SystemPatrolState.Group> removeModel)
        {
            if (origin == Origin.None) return null;
            if (origin == Origin.HyperSpace)
            {
                var wake = index < 0 ? detached : p.Encounters.Groups[index];
                return left => {
                    p.Encounters.Battle(wake, left);
                    index = p.Encounters.Groups.IndexOf(wake);
                    detached = null;
                };
            }
            var contact = p.Patrols.Groups[index];
            var star = StarCatalog.Find(p.Patrols.Star);
            return remaining => {
                contact.Ships = remaining;
                if (contact.Available && star.special != "SAMATRA") contact.Summon();
                if (remaining != 0) return;
                p.Patrols.Destroyed |= SystemPatrolState.UniqueShip(star);
                p.Patrols.Groups.Remove(contact);
                removeModel?.Invoke(contact);
            };
        }

        public bool Complete(PlayerProfile p, DialogueOutcome outcome)
        {
            if (origin == Origin.Patrol && outcome is DialogueOutcome.Victory or DialogueOutcome.Battle)
            {
                p.Patrols.Alert(race);
                return p.Save();
            }
            // One-shot contacts do not resume pursuit after withdrawal.
            if (origin == Origin.HyperSpace && outcome == DialogueOutcome.Battle && index >= 0 &&
                race is FleetId.Melnorme or FleetId.Slylandro)
            {
                p.Encounters.Groups.RemoveAt(index);
                return p.Save();
            }
            return true;
        }
    }
}
