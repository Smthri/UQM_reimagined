namespace UQM.Campaign
{
    // Indices into the supplied ship roster (uqm/races.h).
    internal static class FleetId
    {
        internal const int Arilou = 0, Chmmr = 1, Earthling = 2, Orz = 3, Pkunk = 4, Shofixti = 5,
            Spathi = 6, Supox = 7, Thraddash = 8, Utwig = 9, Vux = 10, Yehat = 11,
            Melnorme = 12, Druuge = 13, Ilwrath = 14, Mycon = 15, Slylandro = 16, Umgah = 17,
            UrQuan = 18, ZoqFotPik = 19, Syreen = 20, KohrAh = 21, Rebels = 22, EarthProbe = 23;
    }

    // These names cross the dialogue and save-file boundaries.
    internal static class CampaignEvent
    {
        internal const string Migration = "ADVANCE_PKUNK_MISSION", Raid = "ADVANCE_THRADD_MISSION",
            Invasion = "ADVANCE_ILWRATH_MISSION", Ambush = "ADVANCE_MYCON_MISSION",
            Intervention = "ADVANCE_UTWIG_SUPOX_MISSION", Victory = "KOHR_AH_VICTORIOUS_EVENT",
            DeathMarch = "KOHR_AH_GENOCIDE_EVENT";
        internal const string Distress = "ZOQFOT_DISTRESS_EVENT", MissedRescue = "ZOQFOT_DEATH_EVENT",
            Investigation = "ARILOU_UMGAH_CHECK", Shield = "SPATHI_SHIELD_EVENT",
            Return = "SHOFIXTI_RETURN_EVENT", Rebellion = "YEHAT_REBEL_EVENT", Recall = "SLYLANDRO_RAMP_DOWN";
    }
}
