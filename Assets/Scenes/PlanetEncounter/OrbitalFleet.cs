using UQM.Campaign;
using UQM.Melee;

namespace UQM.Dialogue
{
    // encount.c draws six ranks for INFINITE_FLEET. Combat in the remake
    // resolves one skirmish there, so this is a display count only.
    internal readonly struct OrbitalFleet
    {
        public readonly AlienRegion First, Second;
        public readonly bool Fortified;
        public readonly int Count;

        public OrbitalFleet(PlayerProfile captain, DialogueRequest request)
        {
            this = default;
            // Planetary transmitters can answer without ships.
            if (request.Group is "slylandro" or "chmmr" ||
                request.Group == "talkingpet" && captain.Story.Gone(FleetId.Umgah)) return;

            var force = ContactBattle.Opposition(captain,request,0);
            First = force.type == Hull.Marauder ? AlienRegion.All[FleetId.KohrAh] : AlienRegion.ForChannel(request.Group);
            if (First == null) return;
            if (force.remnants) Second = AlienRegion.All[FleetId.KohrAh];
            // The Marauder at the Zoq-Fot-Pik homeworld is a lone attacker.
            // The other finite garrisons share their counts with ContactBattle.
            Fortified = request.Fleet == null && request.Group != "kohrah" && force.count == 1 &&
                request.Context is EncounterContext.Home or EncounterContext.GuardedSite or EncounterContext.SaMatra;
            Count = Fortified ? 60 : force.count;
        }
    }
}
