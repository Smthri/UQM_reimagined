using System;
using UQM.Campaign;
using UnityEngine;

namespace UQM.SolarSystem
{
    // The catalog only reads headers. Deserialize the worlds of the active star on demand.
    [Serializable]
    public class StarHeader
    {
        public int id, x, y;
        public string name, starColor, starSize, special;
        [NonSerialized] public TextAsset asset;
        public string Coordinates => FormattableString.Invariant($"{x / 10f:0.0} : {y / 10f:0.0}");

        // Shared by the home patrol draw and the orbital conversation.
        internal int HomeRace => special switch {
            "ORZ" => FleetId.Orz, "PKUNK" => FleetId.Pkunk, "SPATHI" => FleetId.Spathi,
            "SUPOX" => FleetId.Supox, "THRADD" => FleetId.Thraddash, "UTWIG" => FleetId.Utwig,
            "VUX" => FleetId.Vux, "YEHAT" => FleetId.Yehat, "DRUUGE" => FleetId.Druuge,
            "ILWRATH" => FleetId.Ilwrath, "MYCON" => FleetId.Mycon, "TALKING_PET" => FleetId.Umgah,
            _ => -1
        };

        public static StarHeader[] Catalog()
        {
            var files = Resources.LoadAll<TextAsset>("StarSystems");
            var stars = Array.ConvertAll(files, file => {
                var header = JsonUtility.FromJson<StarHeader>(file.text);
                header.asset = file;
                return header;
            });
            Array.Sort(stars, (a, b) => string.CompareOrdinal(a.name, b.name));
            return stars;
        }
    }

    [Serializable]
    public sealed class StarSystem : StarHeader
    {
        public Planet[] planets;

        public static StarSystem Read(TextAsset file)
        {
            var star = JsonUtility.FromJson<StarSystem>(file.text);
            star.asset = file;
            return star;
        }
    }

    [Serializable]
    public class World
    {
        public string name, type, color, orbitReport;
        public int typeId, size, radius, x, y, temperature, ringClass;
        public uint seed;
        public bool shielded;
        public float periodSeconds;
        public SurfaceData surface;

        internal bool IsStarbase => typeId == 255;
    }

    [Serializable]
    public sealed class SurfaceData
    {
        // Hundredths of Earth values (distance in hundredths of an AU).
        public int gravity, atmosphere, radius, mass, distance;
        // Celsius, degrees, tenths of an hour, zero-based hazard classes.
        public int temperature, tilt, rotation, weather, tectonics;
        public SurfaceNode[] minerals, energy, life;
    }

    [Serializable]
    public sealed class SurfaceNode
    {
        // Source map is 242 by 75, with the origin at the north-west corner.
        public int x, y, type, amount;
        public string name;
        public int category; // Mineral group, from common (0) to exotic (7).
        public int hp, attributes; // Packed UQM lifeform behavior, awareness, speed and danger.
        public string model, report;
        public bool takeoff;
        public int casualties;
    }

    [Serializable]
    public sealed class Planet : World
    {
        public World[] moons;
    }
}
