using System;
using System.Collections.Generic;
using UnityEngine;

namespace UQM.PlanetSurface
{
    [Serializable]
    public sealed class InventoryItem
    {
        public int Kind, Index, Type, Category, Amount, ReportNumber;
        public string Name, Report;
        public float X, Y;

        internal static InventoryItem From(Site site, bool takeoff) => new() {
            Kind = site.Kind, Index = site.Index, Type = site.Type, Category = site.Category,
            Name = site.Name, ReportNumber = site.ReportNumber,
            Amount = site.Kind != 1 ? site.Retrieved : site.Landmark && !takeoff ? 0 : 1,
            X = site.Position.x, Y = site.Position.y, Report = site.Report
        };

        internal void AddTo(List<InventoryItem> inventory)
        {
            var stack = inventory.Find(i => i.Kind == Kind && i.Name == Name);
            if (stack == null)
                inventory.Add(new InventoryItem {
                    Kind = Kind, Index = -1, Type = Type, Category = Category, Name = Name, Amount = Amount
                });
            else stack.Amount += Amount;
        }
    }

    // One dispatch. Even on a loss, depleted sites stay depleted as in lander.c.
    [Serializable]
    public sealed class Visit
    {
        public string Star, World, Date;
        public int StarId, PlanetIndex, MoonIndex, Minerals, Bio, Casualties, FuelCost;
        public bool Lost;
        public List<InventoryItem> Gathered;
    }

    [Serializable]
    public sealed class WorldRecord
    {
        public string Star, World;
        public int StarId, PlanetIndex, MoonIndex, Scans;
        public Vector2 Target = new(Expedition.Width / 2f, Expedition.Height / 2f);
        public List<BulldozerWreck> Wrecks = new();

        // Rebuild the summaries from the log. No second copy of the pickups in the save.
        [NonSerialized] public int Landings, Losses, Casualties, FuelCost, Minerals, Bio;
        [NonSerialized] internal uint RetrievedLife;
        internal bool ClearedEvilOnes => (StarId,PlanetIndex,MoonIndex) == (222,0,-1) && RetrievedLife == uint.MaxValue;
        public List<InventoryItem> Gathered => gathered ??= new();
        List<InventoryItem> gathered;
        internal readonly List<InventoryItem> Reports = new();

        internal bool Is(int star, int planet = 0, int moon = -1) =>
            StarId == star && PlanetIndex == planet && MoonIndex == moon;

        internal bool Matches(Visit visit) => StarId == visit.StarId &&
            PlanetIndex == visit.PlanetIndex && MoonIndex == visit.MoonIndex;

        internal void Include(Visit visit, List<InventoryItem> inventory)
        {
            ++Landings;
            Casualties += visit.Casualties;
            FuelCost += visit.FuelCost;
            // A transmission already received survives the loss of the lander.
            foreach (var item in visit.Gathered)
            {
                if (item.Kind == 2 && (uint)item.Index < 32 && item.Amount > 0)
                    RetrievedLife |= 1u << item.Index;
                if (!string.IsNullOrWhiteSpace(item.Report) && !Reports.Exists(r => r.Report == item.Report))
                    Reports.Add(item);
            }
            if (visit.Lost)
            {
                ++Losses;
                return;
            }
            Minerals += visit.Minerals;
            Bio += visit.Bio;
            foreach (var item in visit.Gathered)
            {
                if (item.Amount == 0) continue;
                item.AddTo(Gathered);
                item.AddTo(inventory);
            }
        }
    }
}
