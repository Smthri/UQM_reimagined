using System.Collections.Generic;
using UQM.Campaign;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.PlanetSurface
{
    // Autosaves retain completed sweeps. Manual saves can resume mid-beam.
    public sealed class Survey
    {
        public readonly string Star;
        public readonly World World;
        public readonly Expedition Trip;
        public readonly PlayerProfile Profile;
        internal List<InventoryItem> Pending = new();
        readonly WorldRecord record;
        internal bool Pluto => record.StarId == 82 && record.PlanetIndex == 8 && record.MoonIndex == -1;
        public IReadOnlyList<InventoryItem> Reports => record.Reports;
        public Vector2 Target { get => record.Target; set => record.Target = value; }
        public int Channel { get; private set; } = -1;
        const double ScanDuration = 1.75;
        double swept;
        public float Progress => (float)(swept / ScanDuration);
        public bool Scanning => Channel >= 0;
        int last;

        public Survey(string star, World world, Supplies ship)
            : this(world, ship, new WorldRecord { Star = star, World = world.name }, null) { }

        internal Survey(World world, Supplies ship, WorldRecord chart, PlayerProfile profile)
        {
            Star = chart.Star;
            World = world;
            record = chart;
            Profile = profile;
            Trip = new Expedition(world, ship, record.Wrecks ??= new(), profile?.Quests, record.StarId);
        }

        internal SurfaceSave Capture(PlanetSurfaceScene.Mode mode, float flight, float explosion,
            ReportPanel.Bookmark report, bool scanMenu)
        {
            var state = new SurfaceSave {
                Present = true, Record = Profile.Worlds.IndexOf(record), SceneMode = mode,
                Flight = flight, Explosion = explosion, ScanMenu = scanMenu,
                Report = report, Pending = Pending,
                Channel = Channel, Last = last, Swept = swept
            };
            Trip.Capture(state);
            return state;
        }

        internal bool Restore(SurfaceSave state)
        {
            if (!state.Valid || !Trip.Restore(state)) return false;
            if (state.Report.Page > 0 && !state.Active && (uint)state.Report.Archive >= Reports.Count) return false;
            Pending = state.Pending;
            Channel = state.Channel;
            last = state.Last;
            swept = state.Swept;
            return true;
        }

        public void Scan(int kind = -1)
        {
            if (Scanning || World.shielded || Trip.Active) return;
            Channel = Mathf.Max(kind, 0);
            last = kind < 0 ? 2 : kind;
            swept = 0;
        }

        public void Sweep(float dt, bool skip)
        {
            if (!Scanning) return;
            swept += dt;
            while (skip || swept >= ScanDuration - 1e-7)
            {
                record.Scans |= 1 << Channel;
                Channel = Channel == last ? -1 : Channel + 1;
                // Carry unused time into the next beam, even on a slow frame.
                if (skip || !Scanning) { swept = 0; break; }
                swept = System.Math.Max(0, swept - ScanDuration);
            }
        }

        public bool Known(int kind) => (record.Scans & (1 << kind)) != 0 || Channel == kind;

        public bool Visible(Site site) => (!site.Collected || site.Landmark) && !site.Wrecked && (Channel == site.Kind
            ? site.Position.y <= Progress * Expedition.Height : Known(site.Kind));

        public int Count(int kind)
        {
            int n = 0;
            foreach (var site in Trip.Sites)
                if (site.Kind == kind && Visible(site)) n++;
            return n;
        }
    }
}
