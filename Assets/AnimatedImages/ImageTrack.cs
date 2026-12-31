using UnityEngine;

namespace UQM.AnimatedImages
{
    // An image may have a linear sequence or its own layered animation schedule.
    [RequireComponent(typeof(AnimatedImage)), DisallowMultipleComponent]
    public abstract class ImageTrack : MonoBehaviour
    {
        public abstract void Advance(float seconds);
    }
}
