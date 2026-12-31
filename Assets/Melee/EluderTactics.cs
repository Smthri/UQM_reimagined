// Derived from The Ur-Quan Masters 0.7.0, copyright Paul Reiche and Fred Ford, 1992-2002.
// GPL-2.0-or-later. See uqm/COPYING, src/uqm/cyborg.c and ships/spathi/spathi.c.
using UnityEngine;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        readonly Shot predictedBolt = new Shot { type = Round.Bolt };

        // cyborg.c ship_weapons advances the pilot one frame and constructs
        // a test missile. initialize_missile starts one step behind its muzzle.
        bool EluderShot(Ship s, Body target, Pilot pilot)
        {
            var gun = s.Stats.Weapons.primary;
            float heading = TurnHeading(s,pilot.turn);
            Vector2 forward = Direction(heading);
            Vector2 velocity = pilot.thrust ? EluderVelocity(s,heading) : s.velocity;
            predictedBolt.arena = this;
            predictedBolt.owner = s;
            predictedBolt.life = gun.lifetime;
            predictedBolt.radius = gun.radius;
            predictedBolt.MoveTo(s.position + velocity / 24 + forward * (gun.muzzle - gun.speed / 24));
            predictedBolt.velocity = forward * gun.speed;
            float margin = target is Ship { cloaked: true } ? 40 : 0;
            return PlotIntercept(predictedBolt,target,gun.lifetime,margin) > 0;
        }

        // spathi.c spathi_intelligence runs the standard pilot first, then
        // checks the rear arc using that pilot's predicted facing and travel.
        Pilot EluderPilot(Ship s, Ship other)
        {
            Pilot pilot = CyborgPilot(s,other);
            pilot.special = false;
            int turns = EnemyTurn(s,other);
            if (s.secondary > 0 || turns > 24) return pilot;

            float direction = Facing(Bearing(Delta(s,other)));
            float heading = TurnHeading(s,pilot.turn);
            if (!InCone(Facing(heading) + 180,direction,90)) return pilot;
            if (turns > 8 && !InCone(direction + 180,Facing(Bearing(other.velocity)),90)) return pilot;
            Vector2 travel = pilot.thrust ? EluderVelocity(s,heading) : s.velocity;
            pilot.special = !(BeyondSpeed(s) || InGravityWell(s)) ||
                InCone(direction,Facing(Bearing(travel)) + 180,90);
            return pilot;
        }
    }
}
