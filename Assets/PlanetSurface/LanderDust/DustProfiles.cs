using System;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.PlanetSurface
{
    [CreateAssetMenu(menuName = "UQM/Lander dust", fileName = "Lander Dust")]
    public sealed class DustProfiles : ScriptableObject
    {
        // These values are stored on the asset and passed to LanderDust.shader.
        internal enum Grain
        {
            Grit = 0, Metal = 1, Crystal = 2, Ember = 3, Spray = 4, Spore = 5, Prism = 6, Filings = 7
        }

        [Serializable]
        internal struct Profile
        {
            public string name;
            public Grain grain;
            public Color powder, flecks;
            [Tooltip("Distance between pairs of puffs, in surface units.")]
            [Min(.35f)] public float spacing;
            [Tooltip("Seconds before the dust settles, modified by local gravity.")]
            [Min(.1f)] public float lifetime;
            [Min(.1f)] public float radius;
            [Tooltip("Distance the plumes fan out on each side.")]
            public float spread;
            [Tooltip("Sideways roll as the dust disperses.")]
            public float curl;
        }

        [SerializeField] Shader shader;
        [Tooltip("Indexed by rocky world type in planets/plandata.h, from Oolite to Maroon.")]
        [SerializeField] Profile[] types;

        internal LanderDust Create(Transform root, Vector2 center, World world)
        {
            // Only the rocky worlds have landing sites. Gas giants still have a survey view.
            if (world.surface == null || world.shielded || (uint)world.typeId >= types.Length) return null;
            return new LanderDust(root, center, world, types[world.typeId], shader);
        }
    }
}
