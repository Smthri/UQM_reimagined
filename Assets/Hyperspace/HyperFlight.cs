using System;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Hyperspace
{
    // Map units are tenths of a coordinate. Fuel is stored in hundredths.
    // Keep sub-tick time and unbilled distance when saving mid-flight.
    [Serializable]
    public struct HyperFlight
    {
        public const int Manual = -1, Gate = -2;
        // These are the original ship stat units and drive pulse cadence.
        // The scene updates flight, contacts and the calendar on the global clock.
        const float Radius = 5, PulsesPerSecond = 24;
        // HyperSpace runs 50% faster than QuasiSpace. Charging by distance
        // raises fuel use per second by the same factor without changing range.
        const float BaseSpeedPerThrust = 2 * PulsesPerSecond / 16;
        readonly float SpeedPerThrust => Quasi ? BaseSpeedPerThrust : 1.5f * BaseSpeedPerThrust;
        readonly float MaxSavedSpeed => 32 * SpeedPerThrust + .001f; // All eleven drive pairs.
        public bool Active, DistressSent, Quasi;
        public int Course, Departure;
        public Vector2 Position, Velocity;
        public float Heading, Bank;
        public GameplayClock Clock;
        public double Phase, Fraction;

        public readonly int NaturalGate => Quasi ? QuasiSpace.Gate : Gate;
        public readonly bool IsDestination(int id) => Quasi ? QuasiSpace.Contains(id) :
            id == Gate || id is >= 0 and < QuasiSpace.First;

        public bool Valid => !Active || ((Course == Manual || IsDestination(Course)) &&
            (Departure == Manual || IsDestination(Departure)) &&
            Position.x >= 0 && Position.x <= 9999 && Position.y >= 0 && Position.y <= 9999 &&
            Velocity.sqrMagnitude <= MaxSavedSpeed * MaxSavedSpeed && float.IsFinite(Heading) && float.IsFinite(Bank) &&
            Clock.Remainder >= 0 && Clock.Remainder < 1 && Phase >= 0 && Phase < 1 && Fraction >= 0 && Fraction < 1);

        public static HyperFlight Depart(StarHeader star, int course = Manual, float heading = 0) => new() {
            Active = true, Departure = star.id, Position = StarCatalog.Position(star),
            Heading = heading, Course = course
        };

        public static HyperFlight ThroughPortal(int id, float heading = 0) => new() {
            Active = true, Quasi = id == Gate, Course = Manual, Heading = heading,
            Departure = id == Gate ? QuasiSpace.Gate : id == QuasiSpace.Gate ? Gate : Manual,
            Position = id == Gate ? QuasiSpace.Center : QuasiSpace.Exit(id)
        };

        public static Vector2 Target(int id) => id == Gate ? StarCatalog.Portal :
            QuasiSpace.Contains(id) ? QuasiSpace.Position(id) : StarCatalog.Position(StarCatalog.Find(id));

        public readonly bool InRange(int id) => (Position - Target(id)).sqrMagnitude <= Radius * Radius;

        // Keep enough precision to distinguish routes just above an integer
        // cost, e.g. Sol to Gamma Krueger at 1539.0013 chart steps.
        static double Distance(Vector2 a, Vector2 b)
        {
            double x = (double)a.x - b.x, y = (double)a.y - b.y;
            return Math.Sqrt(x*x + y*y);
        }

        public static int FuelCost(Vector2 origin, int id)
        {
            if (QuasiSpace.Contains(id)) return 0;
            double distance = Distance(origin, Target(id));
            return distance <= Radius ? 0 : (int)Math.Ceiling(distance);
        }

        public void Cancel()
        {
            Course = Manual;
            Velocity = default;
        }

        // Like the original, a plotted course ignores other systems and
        // manual flight needs sustained thrust. Use small fixed steps for
        // collision tests even during a slow frame or at full engine power.
        public int Advance(double dt, Supplies ship, float turn, float power, bool brake, out float burn,
            bool portalOpen = false)
        {
            if (!portalOpen && Course == NaturalGate) Cancel();
            if (turn != 0 || power != 0 || brake) Course = Manual;
            // Exhaust follows the control even between simulation ticks.
            burn = brake || (!Quasi && ship.Fuel == 0) ? 0 : Course == Manual ? power :
                Velocity.sqrMagnitude > 0 ? 1 : 0;
            double remaining = dt * PulsesPerSecond;
            while (remaining > 0)
            {
                // The helm moves every simulation step. Sample its direction
                // at the exact instant of each original drive impulse.
                double portion = Math.Min(remaining, 1 - Phase);
                Steer(ship, turn, (float)portion);
                remaining -= portion;
                Phase += portion;
                if (Phase < 1 - 1e-10) break;
                Phase = 0;
                int arrival = DrivePulse(ship, brake, portalOpen, ref burn);
                if (arrival != Manual) return arrival;
            }
            return Manual;
        }

        void Steer(Supplies ship, float turn, float portion)
        {
            float turnStep = 22.5f * portion / (1 + ship.TurnWait);
            if (Course != Manual)
            {
                Vector2 delta = Target(Course) - Position;
                float bearing = Mathf.Atan2(-delta.x, delta.y) * Mathf.Rad2Deg;
                turn = Mathf.Clamp(Mathf.DeltaAngle(Heading, bearing) / turnStep, -1, 1);
            }
            Heading = Mathf.Repeat(Heading + turn * turnStep, 360);
            Bank = Mathf.Lerp(Bank, turn * Melee.Ship.MaxBank, 1 - Mathf.Pow(.55f, portion));
        }

        int DrivePulse(Supplies ship, bool brake, bool portalOpen, ref float burn)
        {
            float speed = ship.HyperSpaceThrust * SpeedPerThrust;
            float change = 4 * SpeedPerThrust / (ship.ThrustWait + 1);
            bool automatic = Course != Manual;
            Vector2 target = automatic ? Target(Course) : default;
            Vector2 delta = target - Position;
            Vector2 forward = Quaternion.Euler(0, 0, Heading) * Vector3.up;
            bool aligned = automatic && Vector2.Dot(forward, delta.normalized) >= .999f;
            if (automatic)
            {
                // Turn before accelerating. Limit the final step so a fast
                // ship doesn't fly through the selected star.
                if (!aligned)
                {
                    Velocity = Vector2.MoveTowards(Velocity, Vector2.zero, change * 3);
                    burn = 0;
                }
                else
                {
                    float cruise = Mathf.Min(Velocity.magnitude + change, speed);
                    Velocity = delta.normalized * Mathf.Min(cruise, delta.magnitude * PulsesPerSecond);
                    burn = 1;
                }
            }
            else if (brake || burn == 0)
                Velocity = Vector2.MoveTowards(Velocity, Vector2.zero, change * (brake ? 3 : 1));
            else
                Velocity = Vector2.ClampMagnitude(Velocity + forward * (change * burn), speed);

            Vector2 movement = Velocity / PulsesPerSecond;
            if (!Quasi) movement = Vector2.ClampMagnitude(movement, Mathf.Max(0, (float)(ship.Fuel - Fraction)));
            Vector2 next = Position + movement;
            if (next.x < 0 || next.x > 9999) Velocity.x = 0;
            if (next.y < 0 || next.y > 9999) Velocity.y = 0;
            next = new Vector2(Mathf.Clamp(next.x, 0, 9999), Mathf.Clamp(next.y, 0, 9999));
            // A straight plotted leg pays for the reduction in range. This
            // avoids adding thousands of rounded float vector lengths.
            if (aligned && (next - target).sqrMagnitude < .001f) next = target;
            if (!Quasi)
            {
                Fraction += aligned ? Distance(Position, target) - Distance(next, target) : Distance(Position, next);
                // Near the upper edge of the map one float step can be almost
                // 0.001. Don't strand the ship on an unspendable last fraction.
                int cost = ship.Fuel - Fraction < .001 ? ship.Fuel : (int)(Fraction + 1e-8);
                ship.Fuel -= cost;
                Fraction = ship.Fuel == 0 ? 0 : Math.Max(0, Fraction - cost);
            }
            Position = next;

            // Explicit selection works immediately. Flying out of a portal
            // or away from the homeworld must not trigger another visit.
            if (Departure != Manual && !InRange(Departure))
                Departure = Manual;
            if (automatic)
            {
                if (Position == target || (!Quasi && ship.Fuel == 0 && InRange(Course)))
                {
                    int reached = Course;
                    if (!Quasi && Fraction > 1e-8 && ship.Fuel > 0) --ship.Fuel;
                    Fraction = 0;
                    Cancel();
                    return reached;
                }
            }
            else if (portalOpen && Departure != NaturalGate && InRange(NaturalGate))
                return NaturalGate;
            else if (Velocity != Vector2.zero)
            {
                if (Quasi)
                {
                    for (int id = QuasiSpace.First; id <= QuasiSpace.Home; ++id)
                        if (id != Departure && InRange(id)) return id;
                }
                else
                    foreach (var star in StarCatalog.All)
                        if (star.id != Departure && (Position - StarCatalog.Position(star)).sqrMagnitude <= Radius * Radius)
                            return star.id;
            }
            if (!Quasi && ship.Fuel == 0)
            {
                Cancel();
                burn = 0;
            }
            return Manual;
        }
    }
}
