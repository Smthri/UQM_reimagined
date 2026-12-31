using System;
using UQM.AnimatedImages;
using UnityEngine;

namespace UQM.PlanetSurface
{
    // The indices come from elemdata.h and the life table in lander.c. Energy
    // models are stable IDs from the world data, independent of prefab names.
    [CreateAssetMenu(menuName = "UQM/Surface images", fileName = "Surface Images")]
    public sealed class SurfaceImages : ScriptableObject
    {
        [Serializable]
        struct Landmark
        {
            public string model;
            public SpriteTrack image;
        }

        [Tooltip("Indexed by element ID in elemdata.h. Category only determines the palette and price.")]
        [SerializeField] SpriteTrack[] minerals;
        [SerializeField] SpriteTrack mineralPreview;
        [SerializeField] SpriteTrack[] species;
        [SerializeField] Landmark[] landmarks;
        [SerializeField] SpriteTrack sample, wreck, exploredBase;
        [SerializeField] SpriteTrack quake, lightning, lava;

        public SpriteTrack Sample => sample;
        public SpriteTrack Wreck => wreck;
        public SpriteTrack ExploredBase => exploredBase;
        internal SpriteTrack MineralPreview => mineralPreview;

        public SpriteTrack Contact(Site site) => site.Kind switch
        {
            0 => minerals[site.Type],
            1 => Energy(site.Model ?? "ruins"),
            2 => species[site.Type],
            _ => throw new ArgumentOutOfRangeException(nameof(site))
        };

        SpriteTrack Energy(string model)
        {
            foreach (var contact in landmarks)
                if (contact.model == model) return contact.image;
            throw new ArgumentException("Unmapped energy site " + model, nameof(model));
        }

        public SpriteTrack Hazard(Cue kind) => kind switch
        {
            Cue.Quake => quake,
            Cue.Lightning => lightning,
            Cue.Lava => lava,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
