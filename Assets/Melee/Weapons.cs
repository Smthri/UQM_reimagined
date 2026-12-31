using UnityEngine;
using static UQM.Melee.Hull;
using static UQM.Melee.Round;

namespace UQM.Melee
{
    public sealed partial class Arena
    {
        void Weapons(Ship s, Ship other, Pilot input)
        {
            if (s.Reforming) return;
            bool pressed = input.special && !s.input.special;
            s.input = input;
            if (s.phase > 0 || s.crew <= 0) return;
            if (s.confusion > 0) input.special = false;
            if (s.hull == Probe) { ProbeWeapons(s,other,input); return; }
            if (s.hull == Eluder) { EluderWeapons(s,input); return; }
            if (s.hull == Jugger && !input.special) s.shield = s.secondary = 0;
            if (input.special && s.secondary <= 0 && Special(s,other,pressed))
                Emit(Signal.Secondary,s.position,(int)s.hull);
            if ((s.hull == Jugger && s.shield > 0) ||
                (s.hull == Guardian && s.alternate) || s.phase > 0 || s.crew <= 0) return;

            // A transformation can change the primary in this same tick.
            var stats = s.Stats;
            var gun = stats.Weapons.primary;
            if (s.hull == Trader && s.charging > 0)
            {
                if (input.fire) { s.charging += Frame; return; }
                int level = Mathf.Min(gun.count,(int)((s.charging+1e-9)/gun.period));
                var shot = Launch(s,Charge,s.angle,gun);
                shot.damage <<= level;
                shot.hp <<= level;
                shot.radius += shot.damage*gun.radiusPerDamage;
                shot.MoveTo(s.position+shot.Forward*(s.radius+shot.radius+1));
                Emit(Signal.Primary,s.position,(int)s.hull);
                s.charging = 0;
                return;
            }
            if (!input.fire || s.primary > 0) return;
            int cost = stats.PrimaryCost;
            if (s.energy < cost) return;
            if ((s.hull == Broodhome || s.hull == Marauder) && Held(s) != null) return;
            if (s.hull == Flagship && !s.loadout.HasGuns) return;
            if (s.cloaked)
            {
                s.cloaked = false;
                if (other.Targetable) s.angle = Angle(Delta(s,other));
                Extra(s,2);
            }
            s.Spend(cost,ref s.primary,gun.interval);
            if (s.hull == XForm && s.alternate) Extra(s,2);
            else if (s.hull != Trader) Emit(Signal.Primary,s.position,(int)s.hull);
            float a = s.angle;
            switch (s.hull)
            {
                case Flagship:
                    // sis_ship.c InitWeaponSlots, using the save's spine numbering.
                    void Fire(int slot, float bearing)
                    {
                        var mount = stats.Weapons.Gun(s.loadout.ModuleSlots[slot]);
                        if (mount == null) return;
                        var shot = Launch(s,Bolt,a+bearing,mount);
                        shot.MoveTo(s.position+shot.Forward*(slot == 13 ? gun.sideMuzzle : gun.muzzle));
                    }
                    Fire(15,0);
                    Fire(14,-gun.spread); Fire(14,gun.spread);
                    Fire(13,-90); Fire(13,90);
                    Fire(0,180);
                    break;
                case Guardian: Launch(s,Bubble,a+Range(-gun.spread,gun.spread),gun); break;
                case Skiff: Laser(s,other,other.Targetable ? Angle(Delta(s,other)) : a,gun); break;
                case Broodhome: Launch(s,Crystal,a,gun).held = true; break;
                case Hull.Avatar: case Intruder: Laser(s,other,a,gun); break;
                case Mauler:
                    Launch(s,Shell,a,gun);
                    s.velocity = Vector2.ClampMagnitude(s.velocity-s.Forward*gun.impulse,gun.maxSpeed);
                    break;
                case Cruiser: Launch(s,Nuke,a,gun); break;
                case Avenger: case DamagedAvenger:
                    Launch(s,Flame,a+Range(-gun.spread,gun.spread),gun).velocity += s.velocity;
                    break;
                case Marauder:
                    if (Count(s,Saw)>=gun.count) First(s,Saw).hp = 0;
                    Launch(s,Saw,a,gun).held = true;
                    break;
                case Trader: s.charging = Frame; break;
                case XForm:
                    for (int i=-1; i<=1; i+=2)
                        if (s.alternate) Launch(s,Missile,a+i*gun.spread,gun,gun.lateral*i);
                        else Laser(s,other,a,gun,gun.lateral*i);
                    break;
                case Podship: Launch(s,Plasma,a,gun); break;
                case Nemesis: Launch(s,Shell,s.turret,gun); break;
                case Fury:
                    for (int i=-1; i<=1; ++i) Launch(s,Bolt,a+i*gun.spread,gun);
                    break;
                case Scout: case Hull.Blade: case Penetrator: case Torch:
                    Launch(s,Bolt,a,gun);
                    break;
                case Drone:
                    // One contact per pulse, regardless of how much of the ship
                    // overlaps the broad end of the cone. Intercept incoming shots.
                    var toEnemy = Delta(s,other);
                    float bearing = Mathf.Clamp(Mathf.DeltaAngle(a,Angle(toEnemy)),-gun.spread,gun.spread);
                    Laser(s,other,a+bearing,gun);
                    foreach (var incoming in shots)
                    {
                        if (incoming.owner==s) continue;
                        var toShot = Delta(s,incoming);
                        if (toShot.magnitude<gun.range+Impacts.Radius(incoming) &&
                            Mathf.Abs(Mathf.DeltaAngle(a,Angle(toShot)))<gun.spread+5)
                            incoming.hp-=gun.damage;
                    }
                    break;
                case Dreadnought: Launch(s,Fusion,a,gun); break;
                case Jugger:
                    for (int i=0; i<gun.count; ++i)
                        Launch(s,Bolt,a,gun,(i-(gun.count-1)*.5f)*gun.lateral);
                    break;
                case Terminator:
                    Launch(s,Bolt,a,gun,-gun.lateral);
                    Launch(s,Bolt,a,gun,gun.lateral);
                    break;
                case Stinger: Launch(s,Bolt,a+Range(-gun.spread,gun.spread),gun); break;
            }
        }

        void Extra(Ship s,int sample) => Emit(Signal.Extra,s.position,(int)s.hull*100+sample);

        // ship_postprocess fires the cannon before spathi_postprocess spends
        // the remaining energy. The latter sees an already-decremented timer.
        void EluderWeapons(Ship s, Pilot input)
        {
            var weapons = s.Stats.Weapons;
            var gun = weapons.primary;
            var missile = weapons.secondary;
            if (input.fire && s.primary <= 0 && s.energy >= gun.cost)
            {
                s.Spend(gun.cost,ref s.primary,gun.interval);
                Launch(s,Bolt,s.angle,gun);
                Emit(Signal.Primary,s.position,(int)s.hull);
            }
            if (input.special && s.secondary <= 0 && s.energy >= missile.cost)
            {
                s.Spend(missile.cost,ref s.secondary,missile.interval);
                Launch(s,Rear,s.angle+180,missile);
                Emit(Signal.Secondary,s.position,(int)s.hull);
            }
        }

        bool Special(Ship s, Ship other, bool pressed)
        {
            var stats = s.Stats;
            var special = stats.Weapons.secondary;
            int cost = stats.SecondaryCost;
            if (s.hull != Mauler && s.hull != Fury && s.energy < cost) return false;
            int wait = special.interval;
            Vector2 d = Delta(s,other);
            switch (s.hull)
            {
                case Flagship:
                    if (s.loadout.Defense == 0 ||
                        !Defense(s,s,other,special.range,true,special.damage*s.loadout.Defense)) return false;
                    break;
                case Guardian:
                    if (s.alternate) return false;
                    s.alternate = true;
                    s.recharge = stats.EnergyWait+1;
                    cost = 0;
                    break;
                case Skiff:
                    Emit(Signal.Warp,s.position);
                    Relocate(s,special.duration);
                    Emit(Signal.Warp,s.position);
                    break;
                case Broodhome:
                    if (Count(s,Dogi) >= special.count) return false;
                    Launch(s,Dogi,s.angle+180,special);
                    break;
                case Hull.Avatar:
                    if (!other.Targetable || other.hull == SaMatra) return false;
                    other.velocity -= d.normalized*Mathf.Floor(special.impulse/Mathf.Max(1,other.Stats.Mass));
                    Emit(Signal.Tractor,other.position,line:-d,source:s);
                    break;
                case Mauler:
                    if (s.crew<=1 || s.energy == stats.Energy) return false;
                    --s.crew;
                    cost = -cost;
                    break;
                case Cruiser:
                    if (!Defense(s,s,other,special.range,true,special.damage)) return false;
                    break;
                case Avenger:
                    if (!pressed) return false;
                    s.cloaked = !s.cloaked;
                    break;
                case Marauder:
                    for (int i=0; i<special.count; ++i) Launch(s,Gas,s.angle+360f*i/special.count,special);
                    break;
                case Trader: Launch(s,Confuse,s.angle,special); break;
                case XForm:
                    if (!pressed) return false;
                    s.alternate = !s.alternate;
                    break;
                case Podship:
                    if (s.crew >= stats.MaxCrew) return false;
                    s.Rescue(special.count);
                    break;
                case Nemesis:
                    if (s.crew <= 1 || Count(s,Marine)+other.boarders >= special.count) return false;
                    --s.crew;
                    Launch(s,Marine,s.angle+180,special);
                    break;
                case Fury:
                    cost = -cost;
                    break;
                case Scout:
                    wait = 0;
                    if (!pressed) return false;
                    if (++s.switches >= special.count)
                    {
                        s.crew = 0;
                        int Blast(float distance) => Mathf.Max(0,special.damage-(int)(distance*special.damage/special.range));
                        if (d.magnitude < special.range) Damage(other,Blast(d.magnitude));
                        if (Target != null)
                            foreach (var node in Target.Nodes)
                                node.hp -= Blast(Delta(s,node).magnitude);
                        Emit(Signal.Pulse,s.position,Mathf.RoundToInt(special.range));
                    }
                    break;
                case Hull.Blade: return false; // Fly redirects the turn controls to the lateral jets.
                case Penetrator:
                    // The song still spends energy, but AbandonShip cannot
                    // remove crew from a mechanical Slylandro Probe.
                    if (other.hull == Probe) break;
                    if (d.magnitude > special.range || other.crew <= 1 || other.shield>0) return false;
                    int count = Mathf.Min(other.crew-1,special.count-(int)(d.magnitude*special.count/special.range));
                    for (int i=0; i<count; i++)
                    {
                        var person = Launch(s,Crew,Angle(-d)+Range(-special.spread,special.spread),special);
                        person.MoveTo(other.position+person.Forward*(other.radius+6));
                        other.crew--;
                    }
                    Emit(Signal.Pulse,s.position,Mathf.RoundToInt(special.range));
                    break;
                case Torch:
                    s.velocity = Vector2.ClampMagnitude(s.velocity+s.Forward*special.impulse,special.maxSpeed);
                    Launch(s,Napalm,s.angle+180,special);
                    break;
                case Drone:
                    s.position = Wrap(s.position-s.Forward*special.range);
                    s.velocity = default;
                    s.recharge = stats.EnergyWait+1;
                    break;
                case Dreadnought:
                    if (s.crew <= 1) return false;
                    for (int i=-1; i<=1 && s.crew>1; i+=2)
                    {
                        s.crew--;
                        Launch(s,Fighter,s.angle+i*special.spread,special);
                    }
                    break;
                case Jugger:
                    s.shield += wait;
                    break;
                case Intruder: Launch(s,Limpet,s.angle+180,special); break;
                case Terminator:
                    if (s.shield>0) return false;
                    s.shield+=special.duration;
                    break;
                case Stinger: Laser(s,other,s.angle,special); break;
                default: return false;
            }
            s.Spend(cost,ref s.secondary,wait);
            return true;
        }
    }
}
