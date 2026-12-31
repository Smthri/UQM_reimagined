using System;
using UQM.PlanetSurface;
using UnityEngine;

namespace UQM.SolarSystem
{
    // solarsys.c ProcessShipControls runs at 30 Hz with THRUST_WAIT = 1.
    // Integrate the distance on each side of a tick so even a long render
    // frame never applies a fresh impulse to time that has already elapsed.
    [Serializable]
    public struct DriveClock
    {
        // Original drive pulse cadence, independent of the simulation rate.
        const int PulsesPerSecond = 30;
        // Map UQM's 56 to 20 units/s. Scaling the thrust increment and
        // the limit together keeps the original 5 + drive pairs firings.
        internal const float SpeedScale = 20f / 56;
        const float Impulse = Supplies.ThrustImpulse * SpeedScale;
        internal const float Acceleration = Impulse * (PulsesPerSecond / 2f);
        public double Phase;
        public bool Waiting;

        public Vector2 Advance(double seconds, ref Vector2 velocity, Supplies ship,
            float heading, float turn, float power, bool brake, Vector2? course)
        {
            float topSpeed = ship.MaxVelocity * SpeedScale;
            if (course.HasValue) course = Vector2.ClampMagnitude(course.Value, topSpeed);
            Vector2 distance = default;
            double remaining = seconds * PulsesPerSecond;
            while (remaining + 1e-10 >= 1 - Phase)
            {
                double step = 1 - Phase;
                distance += velocity * (float)(step / PulsesPerSecond);
                remaining = Math.Max(0, remaining - step);
                Phase = 0;
                if (brake)
                {
                    velocity = Vector2.MoveTowards(velocity, Vector2.zero, 70f / PulsesPerSecond);
                    Waiting = false;
                }
                else if (Waiting) Waiting = false;
                else if (course.HasValue)
                {
                    velocity = Vector2.MoveTowards(velocity, course.Value, Impulse);
                    Waiting = true;
                }
                else if (power != 0)
                {
                    // Sample continuous steering at the instant the drive fires.
                    float angle = heading - turn * ship.DegreesPerSecond * (float)(remaining / PulsesPerSecond);
                    Vector2 forward = Quaternion.Euler(0, 0, angle) * Vector3.up;
                    velocity = Vector2.ClampMagnitude(velocity + forward * (power * Impulse), topSpeed);
                    Waiting = true;
                }
            }
            Phase += remaining;
            return distance + velocity * (float)(remaining / PulsesPerSecond);
        }
    }

    // A survey pauses the whole system. Its checkpoints keep the approach
    // from immediately before entering orbit, including the planet's phase.
    [Serializable]
    public struct FlightState
    {
        public bool Saved;
        public bool FromStarbase;
        public int Star, Destination;
        public double Elapsed;
        public GameplayClock Clock;
        public DriveClock Drive;
        public Vector2 Position, Velocity, Offset, Focus;
        public float Heading, Bank, Zoom, SunZoom;

        static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);
        public bool IsValid => !Saved || (Star >= 0 && Destination >= -1 &&
            double.IsFinite(Elapsed) && Elapsed >= 0 && Clock.Remainder >= 0 && Clock.Remainder < 1 &&
            Drive.Phase >= 0 && Drive.Phase < 1 &&
            Finite(Position) && Finite(Velocity) &&
            Finite(Offset) && Finite(Focus) && float.IsFinite(Heading) && float.IsFinite(Bank) &&
            Zoom >= 0 && Zoom <= 1 && SunZoom >= 0 && SunZoom <= 1);
    }

    public sealed partial class SolarSystemScene
    {
        internal void Checkpoint()
        {
            if (Visiting != null) return;
            CaptureFlight();
            Profile.Save();
        }

        public bool SaveGame()
        {
            if (Visiting != null) return false;
            CaptureFlight();
            return Profile.SaveManual();
        }

        void CaptureFlight()
        {
            Profile.Flight = new FlightState {
                Saved = true, Star = Current.id, Destination = Destination,
                Elapsed = elapsed, Clock = clock, Drive = driveClock, Position = position, Velocity = velocity, Offset = offset,
                Focus = focus, Heading = heading, Bank = bank, Zoom = Zoom, SunZoom = SunZoom
            };
        }

        void RestoreFlight()
        {
            var state = Profile.Flight;
            if (!state.Saved || state.Star != Current.id) return;
            elapsed = state.Elapsed;
            clock = state.Clock;
            if (state.FromStarbase && Current.special == "SOL")
            {
                // Rejoin Earth's orbit even after a remote Chmmr refit. The
                // next normal flight snapshot replaces this arrival marker.
                system.Place(elapsed, 1, default);
                Destination = 2;
                offset = new Vector2(-2.55f, -.6f);
                position = PlanetPosition(Destination) + offset;
                velocity = system.planets[Destination].Velocity * 4;
                Zoom = 1;
                heading = -77;
                focus = -offset * .47f;
                return;
            }
            driveClock = state.Drive;
            position = state.Position;
            velocity = state.Velocity;
            heading = state.Heading;
            bank = state.Bank;
            Zoom = state.Zoom;
            SunZoom = state.SunZoom;
            focus = state.Focus;
            offset = state.Offset;
            if (state.Destination < Current.planets.Length) Destination = state.Destination;
        }
    }
}
