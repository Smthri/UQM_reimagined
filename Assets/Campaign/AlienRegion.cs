using System.Collections.Generic;
using UQM.Melee;
using UQM.Title;
using UnityEngine;

namespace UQM.Campaign
{
    // Fleet order, encounter percentages, speeds and makeup from races.h.
    // Ship descriptors round each initial radius down to a multiple of 11
    // before converting to fleet strength. The chart uses tenths throughout.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class AlienRegion
    {
        public const int Infinite = 20000;
        public readonly int Race, SystemChance, HyperChance, Speed;
        public readonly string Group;
        public readonly Hull Hull;
        public readonly Color Color;
        public readonly float HyperSpeed;
        internal readonly Vector2Int Home;
        internal readonly int InitialStrength;
        readonly string name;
        public string Name => !GameLanguage.Russian ? name : Race switch {
            FleetId.Rebels => "Мятежники йехатов", FleetId.EarthProbe => "Зонд ур-кванов",
            _ => ShipLabels.Russian(Fleet.StatsFor(Hull)).race
        };

        AlienRegion(int race, Hull hull, string group, string name, int x, int y, int radius,
            int speed, int hyper, int system, int rgb)
        {
            Race = race;
            Group = group;
            this.name = name;
            Hull = hull;
            Home = new Vector2Int(x,y);
            InitialStrength = radius == Infinite ? Infinite : radius / 11 * 2;
            Speed = speed * 2;
            HyperSpeed = (race == FleetId.Thraddash ? 50 : speed) * (24f / 32);
            SystemChance = system;
            HyperChance = hyper;
            Color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        public static readonly AlienRegion[] All = {
            //   Fleet ID               Combat hull          Channel       Name                X     Y   Radius  Speed HS  IP   map tint
            new(FleetId.Arilou,     Hull.Skiff,        "arilou",     "Arilou",          438, 6372,  250,   40, 20,  0, 0x65afff),
            new(FleetId.Chmmr,      Hull.Avatar,       "chmmr",      "Chmmr",             0,    0,    0,   27,  0,  0, 0x9accff),
            new(FleetId.Earthling,  Hull.Cruiser,      "human",      "Earthling",      1752, 1450,    0,   24,  0,  0, 0x719dff),
            new(FleetId.Orz,        Hull.Nemesis,      "orz",        "Orz",            3608, 2637,  333,   40, 20, 20, 0xff8de8),
            new(FleetId.Pkunk,      Hull.Fury,         "pkunk",      "Pkunk",           502,  401,  666,   40, 40, 20, 0x5ce6ec),
            new(FleetId.Shofixti,   Hull.Scout,        "shofixti",   "Shofixti",          0,    0,    0,   35,  0,  0, 0xff9f5c),
            new(FleetId.Spathi,     Hull.Eluder,       "spathi",     "Spathi",         2549, 3600, 1000,   48, 20, 10, 0xffad65),
            new(FleetId.Supox,      Hull.Blade,        "supox",      "Supox",          7468, 9246,  333,   40, 40, 20, 0xffc76c),
            new(FleetId.Thraddash,  Hull.Torch,        "thraddash",  "Thraddash",      2535, 8358,  833,   28, 60, 20, 0x55dfea),
            new(FleetId.Utwig,      Hull.Jugger,       "utwig",      "Utwig",          8534, 8797,  666,   30, 40, 20, 0x65f3db),
            new(FleetId.Vux,        Hull.Intruder,     "vux",        "VUX",            4412, 1558,  900,   21, 40, 20, 0x729bff),
            new(FleetId.Yehat,      Hull.Terminator,   "yehat",      "Yehat",          4970,   40,  750,   30, 60, 40, 0xb996ff),
            new(FleetId.Melnorme,   Hull.Trader,       "melnorme",   "Melnorme",       4999, 4999,Infinite,40,  0,  0, 0x6cecff),
            new(FleetId.Druuge,     Hull.Mauler,       "druuge",     "Druuge",         9500, 2792, 1400,   20, 30, 20, 0xff735d),
            new(FleetId.Ilwrath,    Hull.Avenger,      "ilwrath",    "Ilwrath",          48, 1700, 1410,   25, 60, 60, 0xef75ed),
            new(FleetId.Mycon,      Hull.Podship,      "mycon",      "Mycon",          6392, 2200, 1070,   27, 40, 20, 0xff7cca),
            new(FleetId.Slylandro,  Hull.Probe,        "probe",      "Slylandro",       333, 9812,Infinite,60,  2,  5, 0xffad65),
            new(FleetId.Umgah,      Hull.Drone,        "umgah",      "Umgah",          1798, 6000,  833,   18, 30, 20, 0xbe83ff),
            new(FleetId.UrQuan,     Hull.Dreadnought,  "urquan",     "Ur-Quan",        5750, 6000, 2666,   30, 70, 40, 0x65df88),
            new(FleetId.ZoqFotPik,  Hull.Stinger,      "zoqfotpik",  "Zoq-Fot-Pik",    3761, 5333,  320,   40,  0,  0, 0xff8470),
            new(FleetId.Syreen,     Hull.Penetrator,   "syreen",     "Syreen",            0,    0,    0,   36,  0,  0, 0x8ba5ff),
            new(FleetId.KohrAh,     Hull.Marauder,     "kohrah",     "Kohr-Ah",        6000, 6250, 2666,   30, 70, 40, 0xc5c7dd),
            new(FleetId.Rebels,     Hull.Terminator,   "yehatrebels","Yehat rebels",   4970,   40,    0,   30, 60, 40, 0xf187ff),
            new(FleetId.EarthProbe, Hull.Drone,        "urquan",     "Ur-Quan drone",     0,    0,    0,   90,  0,  0, 0x65df88)
        };

        static readonly Dictionary<string,AlienRegion> channels = new();

        static AlienRegion()
        {
            // The messenger at Earth shares the Ur-Quan channel.
            foreach (var fleet in All)
                if (fleet.Race != FleetId.EarthProbe) channels.Add(fleet.Group,fleet);
            channels.Add("safeones",All[FleetId.Spathi]);
            channels.Add("talkingpet",All[FleetId.Umgah]);
            channels.Add("slylandro",All[FleetId.Slylandro]);
        }

        internal static AlienRegion ForChannel(string group) =>
            group != null && channels.TryGetValue(group,out var region) ? region : null;

        public bool Known(PlayerProfile p) => p.Story.Tracking(Race) || p.Story.Allied(Race);
        public int Ships()
        {
            int count = 1;
            if (Race is not (FleetId.Melnorme or FleetId.Slylandro) && (InitialStrength > 0 || Race == FleetId.Rebels))
                for (int i = 0; i < 4; ++i)
                    if (Random.Range(0,2) != 0) ++count;
            return count;
        }

        // The chart, local patrols and HyperSpace all read the same saved fleet.
        public Vector2 Center(PlayerProfile p) => p.Story.FleetLocation(Race);

        internal static int RadiusFor(int strength) => strength == Infinite ? Infinite : strength * 11 / 2;
        public float Radius(PlayerProfile p) => RadiusFor(p.Story.FleetStrength(Race));
    }
}
