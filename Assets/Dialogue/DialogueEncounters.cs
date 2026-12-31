using System.Collections.Generic;
using UQM.Campaign;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Dialogue
{
    public static class DialogueEncounters
    {
        // The generateOrbital callbacks in uqm/planets/generate replace the
        // survey of one specific body. -1 means the primary, 0 its first moon.
        // SPHERE_TRACKING can discover an unknown race on the first visit.
        static DialogueRequest? OrbitalContact(StarHeader star, int planet, QuestBook quests)
        {
            var story = quests.Story;
            DialogueRequest At(string group, int moon = -1, EncounterContext context = EncounterContext.Home)
                => DialogueRequest.At(star,group,context,planet,moon);
            const EncounterContext guard = EncounterContext.GuardedSite;
            switch (star.special, planet)
            {
                case ("SOL",2):
                    if (quests.Starbase.UnderAttack)
                        return At("ilwrath",0,EncounterContext.EarthProbe);
                    return At(quests.Starbase.Available ? "starbase" : "commander",0);
                case ("SYREEN",0): return At("syreen",0);
                case ("SAMATRA",4) when !quests.Assault.CheckCompleted():
                    return At("urquan",0,EncounterContext.SaMatra);
                case ("SPATHI",0):
                    if (quests.Spathi.CheckCouncil()) return At("safeones",0);
                    break;
                case ("SLYLANDRO",3): return At("slylandro");
                case ("ZOQFOT",0) when quests.Rescue.CheckHomeworld():
                    return At(quests.Rescue.UnderAttack ? "kohrah" : "zoqfotpik");
                case ("TALKING_PET",0):
                    if (quests.Pet.CheckHomeEncounter()) return At("talkingpet");
                    if (!story.Gone(FleetId.Umgah)) return At("umgah");
                    break;
                case ("CHMMR",1):
                    if (quests.Chmmr.Unleashed) return At("chmmr");
                    if (quests.Chmmr.CheckGuards())
                        return At("ilwrath",-1,guard);
                    break;
                case ("TAALO_PROTECTOR",1) when !story.Gone(FleetId.Orz) && story["TAALO_UNPROTECTED"] == 0 &&
                    story["TAALO_PROTECTOR"] == 0 && !story.HasTaaloShield: return At("orz",2,guard);
                case ("BOMB",5):
                    if (quests.Bomb.Sentries) return At("utwig",1,guard);
                    if (quests.Bomb.Ambush) return At("druuge",1,guard);
                    break;
                case ("SUN_DEVICE",0) when quests.SunDevice.CheckGuards():
                    return At("mycon",-1,guard);
                case ("MAIDENS",0) when quests.Zex.CheckGuards():
                    return At("vux",-1,guard);
                case ("AQUA_HELIX",0) when quests.Helix.CheckGuards():
                    return At("thraddash",-1,guard);
                case (_,0) when star.HomeRace >= 0 && !story.Gone(star.HomeRace):
                    return At(AlienRegion.All[star.HomeRace].Group);
            }
            return null;
        }

        public static DialogueRequest? OrbitAt(StarHeader star, int planet, int moon, PlayerProfile profile) =>
            OrbitalContact(star,planet,profile.Quests) is { } contact && contact.Orbit?.moon == moon ? contact : null;

        // UseCaster also reaches Procyon II through its shield. Once the
        // Chmmr are free the same Home channel is an ordinary planetary hail.
        internal static bool InvokesDevice(PlayerProfile profile, DialogueRequest request) =>
            request.Context is EncounterContext.Broadcast or EncounterContext.RemoteBroadcast or EncounterContext.SunDevice ||
            request.Group == "chmmr" && request.Context == EncounterContext.Home &&
                !profile.Quests.Chmmr.Unleashed && profile.Story.HasCaster;

        // 'planet' is the primary being approached. Station, guard and moon
        // calls share the same range as the existing satellite scan buttons.
        public static IEnumerable<DialogueRequest> Contacts(StarHeader star, int planet, PlayerProfile p)
        {
            var story = p.Story;
            DialogueRequest Call(string group, EncounterContext context = EncounterContext.Home) =>
                DialogueRequest.At(star,group,context);
            if (p.Quests.Pet.Aboard)
                yield return Call("talkingpet", star.special == "SAMATRA" && !p.Quests.Assault.CheckCompleted() ?
                    EncounterContext.SaMatra : EncounterContext.Space);
            if (star.special?.StartsWith("MELNORME",System.StringComparison.Ordinal) == true)
                yield return Call("melnorme",EncounterContext.Space);
            // devices.c distinguishes the Ilwrath home broadcast from a passing fleet.
            if (!story.Gone(FleetId.Ilwrath) && story.HasCaster)
            {
                if (star.special == "ILWRATH") yield return Call("ilwrath",EncounterContext.RemoteBroadcast);
                else if (p.Patrols?.Star == star.id && p.Patrols.Groups.Exists(g => g.Race == FleetId.Ilwrath && g.Available))
                    yield return Call("ilwrath",EncounterContext.Broadcast);
            }
            if (planet < 0) yield break;
            var orbit = OrbitalContact(star,planet,p.Quests);
            if (orbit.HasValue) yield return orbit.Value;

            // Optional calls and device actions never take over a survey.
            DialogueRequest Hail(string group, EncounterContext context = EncounterContext.Home) =>
                DialogueRequest.At(star,group,context,planet);
            switch (star.special, planet)
            {
                case ("SOL",8) when story["FOUND_PLUTO_SPATHI"] == 1:
                    yield return Hail("spathi",EncounterContext.Pluto);
                    break;
                case ("SHOFIXTI",0) when p.Quests.Shofixti.CheckSurvivor():
                    yield return Hail("shofixti",EncounterContext.Space); break;
                case ("YEHAT",0) when p.Quests.Yehat.CivilWar && !story.Gone(FleetId.Rebels):
                    yield return Hail("yehatrebels",EncounterContext.Space); break;
                case ("START_COLONY",0): yield return Hail("urquan",EncounterContext.Colony); break;
                case ("ZOQ_SCOUT",0) when p.Quests.ZoqFotPik.CheckScout(): yield return Hail("zoqfotpik",EncounterContext.Space); break;
                case ("CHMMR",1) when !orbit.HasValue:
                    if (story["SUN_DEVICE_ON_SHIP"] != 0) yield return Call("chmmr",EncounterContext.SunDevice);
                    if (story.HasCaster) yield return Hail("chmmr");
                    break;
                // The remake also offers a direct channel before the Arilou investigation.
                case ("TALKING_PET",0) when orbit?.Group == "umgah" && !story.PetAboard:
                    yield return Hail("talkingpet"); break;
            }
        }

        // Both flight scenes check this before allowing input, including when
        // loading the checkpoint taken between the Pet and the Ur-Quan.
        internal static DialogueRequest? ForcedCall(PlayerProfile p)
        {
            if (p.Story.CampaignLost) return new DialogueRequest("kohrah");
            if (p.Quests.Pet.Hypnotized) return new DialogueRequest("urquan",EncounterContext.Space,TalkingPetQuest.Wake);
            return null;
        }

        // A reply may hand the channel directly to another speaker. Keep these
        // transitions separate from phrase callbacks and from combat resolution.
        internal static DialogueRequest? FollowUp(DialogueSession session)
        {
            var p = session.Profile;
            var req = session.Request;
            if (req.Context == EncounterContext.Outtakes) return null;
            if (req.Group == "talkingpet" && session.Outcome == DialogueOutcome.Compelled)
            {
                p.Quests.Pet.LoseControl(req.Position);
                if (p.Story.CampaignLost) return ForcedCall(p);
                return new DialogueRequest("urquan",EncounterContext.Space,TalkingPetQuest.Wake,req.Cyborg);
            }
            if (req.Group == "yehatrebels" && req.Context == EncounterContext.FinalBattle)
                return new DialogueRequest("talkingpet",EncounterContext.FinalBattle,req.Position,req.Cyborg);
            var station = p.Quests.Starbase;
            if (req.Group == "chmmr" && p.Quests.Assault.RefitBriefing)
            {
                p.Quests.Assault.CompleteRefit();
                if (p.Story.CampaignLost) return ForcedCall(p);
                if (station.Available)
                    return new DialogueRequest("starbase",EncounterContext.Home,AlienRegion.All[FleetId.Earthling].Home);
            }
            if (req.Group == "commander")
            {
                if (station.UnderAttack)
                    return req.AtSameSite("ilwrath",EncounterContext.EarthProbe);
                if (station.Available)
                {
                    station.PrepareStation();
                    if (p.Story.CampaignLost) return ForcedCall(p);
                    return new DialogueRequest("starbase",EncounterContext.Home,req.Position);
                }
            }
            return null;
        }
    }
}
