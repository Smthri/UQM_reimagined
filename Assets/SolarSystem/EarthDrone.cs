using UQM.Campaign;
using UnityEngine;
using static UQM.SolarSystem.SystemPatrolState;

namespace UQM.SolarSystem
{
    public sealed partial class SolarSystemScene
    {
        Group messenger;
        internal bool Intercepting => messenger?.Order == Orders.Intercept;

        // gensol.c starts one messenger in Earth's orbital view. Once in
        // flight it is a regular saved patrol, including its departure.
        void CheckMessenger()
        {
            if (messenger != null || Current.special != "SOL" || Nearest != 2 ||
                !InOrbitRange(Nearby) || !Profile.Quests.Starbase.CheckMessenger()) return;

            Vector2 offset = Vector2.Perpendicular(position - Nearby.Position).normalized;
            var group = new Group {
                Race = FleetId.EarthProbe, Ships = 1, Planet = 2, Task = Mission.Orbit,
                Order = Orders.Intercept,
                Position = Nearby.Position + (offset == Vector2.zero ? Vector2.up : offset) * 2
            };
            Profile.Patrols.Groups.Add(group);
            ShowPatrol(group);
        }

        // The drone spins as it flies. Keep closing even when the flagship
        // turns away during the approach.
        void ApproachFlagship(Group drone, float dt)
        {
            Vector2 delta = position - drone.Position;
            float speed = 1.65f + Mathf.Max(0,Vector2.Dot(velocity,delta.normalized)) * TravelScale;
            drone.Position = Vector2.MoveTowards(drone.Position,position,speed * dt);
        }
    }
}
