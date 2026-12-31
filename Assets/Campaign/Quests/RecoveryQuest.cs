using UQM.PlanetSurface;

namespace UQM.Campaign
{
    // Simple one-site recoveries share the same lifecycle. The permanent
    // discovery flag survives when the item is used, traded or handed over.
    public class RecoveryQuest : Quest
    {
        readonly int star, planet, moon;
        readonly string discovery, aboard;

        protected internal RecoveryQuest(QuestBook book, string id, int star, int planet, int moon,
            string discovery, string aboard = null) : base(book,id)
        {
            this.star = star;
            this.planet = planet;
            this.moon = moon;
            this.discovery = discovery;
            this.aboard = aboard;
        }

        public override bool CheckStarted() => Profile.Worlds.Exists(w => w.Is(star,planet,moon));
        public override bool CheckCompleted() => Story[discovery] != 0;

        protected internal override void OnRecovery(WorldRecord world, InventoryItem item)
        {
            if (item.Kind != 1 || !world.Is(star,planet,moon) || CheckCompleted()) return;
            Story[discovery] = 1;
            if (aboard != null) Story[aboard] = 1;
            Recovered();
        }

        protected virtual void Recovered() { }
    }

    public sealed class HelixQuest : RecoveryQuest
    {
        internal HelixQuest(QuestBook book) : base(book,"helix",441,0,-1,"AQUA_HELIX","AQUA_HELIX_ON_SHIP") { }

        public bool CheckGuards() => !Story.Gone(FleetId.Thraddash) && !Book.Thraddash.Away &&
            !CheckCompleted() && Story["HELIX_UNPROTECTED"] == 0;

        protected override void Recovered()
        {
            Story["HELIX_VISITS"] = 0;
            Story["HELIX_UNPROTECTED"] = 1;
        }
    }

    public sealed class SunDeviceQuest : RecoveryQuest
    {
        internal SunDeviceQuest(QuestBook book) : base(book,"sun",136,0,-1,"SUN_DEVICE","SUN_DEVICE_ON_SHIP") { }
        public bool CheckGuards() => !Story.Gone(FleetId.Mycon) && Story["SUN_DEVICE_UNGUARDED"] == 0;
        internal void DefeatGuards()
        {
            if (Book.Ambush.Lured) Story["SUN_DEVICE_UNGUARDED"] = 1;
        }

        protected override void Recovered() => Story["MYCON_VISITS"] = 0;
    }
}
