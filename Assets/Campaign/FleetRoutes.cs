using UnityEngine;

namespace UQM.Campaign
{
    // Shared routes from gameev.c. Positions, losses and remaining travel
    // days are stored in each captain's FleetState, never in this asset.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FleetRoutes : ScriptableObject
    {
        static FleetRoutes routes;
        internal static FleetRoutes Current => routes ? routes : routes = Resources.Load<FleetRoutes>("Fleet Routes");

        [Header("Destinations in tenths of a chart unit")]
        [SerializeField] internal Vector2Int pkunkMeeting;
        [SerializeField] internal Vector2Int thraddashRaid;
        [SerializeField] internal Vector2Int ilwrathApproach;
        [SerializeField] internal Vector2Int ilwrathBattle;
        [SerializeField] internal Vector2Int organon;
        [SerializeField] internal Vector2Int utwigFront;
        [SerializeField] internal Vector2Int supoxFront;
        [SerializeField] internal Vector2Int rebelBase;
        [Header("Travel times in days")]
        [SerializeField, Range(1,255)] internal int pkunkDays;
        [SerializeField, Range(1,255)] internal int thraddashDays;
        [SerializeField, Range(1,255)] internal int thraddashRecallDays;
        [SerializeField, Range(1,255)] internal int ilwrathDays;
        [SerializeField, Range(1,255)] internal int myconDays;
        [SerializeField, Range(1,255)] internal int interventionDays;
        [Header("Combat times in days")]
        [SerializeField, Range(1,255)] internal int thraddashBattleDays;
        [SerializeField, Range(2,255)] internal int ilwrathBattleDays;
        [SerializeField, Range(1,255)] internal int myconBattleDays;
        [SerializeField, Range(1,127)] internal int interventionHalfDays;
        [Header("Kohr-Ah")]
        [SerializeField, Min(1)] internal int marchUnitsPerDay;
    }
}
