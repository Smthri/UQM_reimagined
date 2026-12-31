using System;
using UQM.AnimatedImages;
using UnityEngine;

namespace UQM.Title
{
    [RequireComponent(typeof(IntroIllustration))]
    public sealed class IntroTrack : ImageTrack
    {
        IntroIllustration art;
        double elapsed;

        void Awake() => art = GetComponent<IntroIllustration>();

        void OnEnable()
        {
            elapsed = 0;
            art.Show(0);
        }

        public override void Advance(float seconds)
        {
            if (!art.Loop) return;
            elapsed += seconds;
            double index = Math.Floor(elapsed * art.Loop.FramesPerSecond + 1e-6);
            art.Show((int)(index % art.Loop.Count));
        }
    }
}
