using System;
using UnityEngine;

namespace UQM
{
    // One project setting for the custom simulation loops. The Unity physics
    // timestep and the original game's frame units are separate from this rate.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class GameplayTime : ScriptableObject
    {
        const int Minimum = 24, Maximum = 240;
        [Tooltip("Simulation ticks per second for flight, encounters, landings and combat. Durations are measured in seconds.")]
        [Range(Minimum, Maximum)]
        [SerializeField] int ticksPerSecond = 64;

        static GameplayTime settings;
        static GameplayTime Settings => settings ? settings : settings = Resources.Load<GameplayTime>("Gameplay Time");

        public static int Hz
        {
            get => Settings.ticksPerSecond;
            set => Settings.ticksPerSecond = Mathf.Clamp(value, Minimum, Maximum);
        }
        public static double Step => 1.0 / Hz;

        // Scaled deltaTime drops elapsed time above maximumDeltaTime. Account
        // for the entire frame, including fixed-rate recordings and slow frames.
        public static float Delta => PauseMenu.Blocked ? 0 : Time.timeScale *
            (Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime);
    }

    [Serializable]
    public struct GameplayClock
    {
        // Store seconds, so changing frequency does not rescale pending time.
        public double Remainder;
        public readonly float Alpha => Mathf.Clamp01((float)(Remainder * GameplayTime.Hz));

        public int Advance(double seconds)
        {
            Remainder += seconds;
            int hz = GameplayTime.Hz;
            int count = (int)Math.Floor(Remainder * hz + 1e-9);
            Remainder = Math.Max(0, Remainder - count / (double)hz);
            return count;
        }
    }
}
