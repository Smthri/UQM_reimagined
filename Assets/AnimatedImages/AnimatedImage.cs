using UnityEngine;

namespace UQM.AnimatedImages
{
    // A shared playback clock. The owner can supply its own delta (e.g. speech),
    // or let the prefab follow gameplay time and the global pause menu.
    [DisallowMultipleComponent]
    public sealed class AnimatedImage : MonoBehaviour
    {
        [SerializeField] ImageTrack track;
        [Tooltip("Use gameplay time. Disable when a scene or simulation supplies the time.")]
        [SerializeField] bool automatic = true;
        [SerializeField, Min(0)] float speed = 1;

        public ImageTrack Track => track;
        public bool Automatic { get => automatic; set => automatic = value; }
        public bool Paused { get; set; }
        public float Speed { get => speed; set => speed = Mathf.Max(0, value); }

        void Update()
        {
            if (automatic) Advance(GameplayTime.Delta);
        }

        public void Advance(float seconds)
        {
            if (Paused || !isActiveAndEnabled || !track || !track.isActiveAndEnabled) return;
            if (seconds <= 0 || speed <= 0 || !float.IsFinite(seconds * speed)) return;
            track.Advance(seconds * speed);
        }
    }
}
