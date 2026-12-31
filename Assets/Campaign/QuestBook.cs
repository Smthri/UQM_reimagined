using System.Collections.Generic;
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    // The live book follows Profile.Story across dialogue commits. During a
    // conversation, a second book can issue orders against a private snapshot.
    public sealed class QuestBook
    {
        readonly CampaignState staged;
        readonly Dictionary<string,Quest> quests = new();
        internal CampaignState Story => staged ?? Profile.Story;
        internal CampaignClock Clock { get; }
        public PlayerProfile Profile { get; }
        public IEnumerable<Quest> All => quests.Values;
        public Quest Find(string id) => quests.TryGetValue(id,out var q) ? q : null;

        public StarbaseQuest Starbase { get; }
        public StarbasePowerQuest Power { get; }
        public ZoqFotPikQuest ZoqFotPik { get; }
        public KohrAhWarQuest War { get; }
        public PkunkMigrationQuest Migration { get; }
        public ThraddashQuest Thraddash { get; }
        public IlwrathQuest Ilwrath { get; }
        public MyconAmbushQuest Ambush { get; }
        public InterventionQuest Intervention { get; }
        public RescueQuest Rescue { get; }
        public ShofixtiQuest Shofixti { get; }
        public SpathiQuest Spathi { get; }
        public YehatQuest Yehat { get; }
        public ProbeQuest Probes { get; }
        public TalkingPetQuest Pet { get; }
        public AssaultQuest Assault { get; }
        public UltronQuest Ultron { get; }
        public UtwigBombQuest Bomb { get; }
        public ChmmrQuest Chmmr { get; }
        public SyreenVaultQuest Vault { get; }
        public PortalQuest Portal { get; }
        public ZexQuest Zex { get; }
        public HelixQuest Helix { get; }
        public SunDeviceQuest SunDevice { get; }

        internal QuestBook(PlayerProfile profile, CampaignState staged = null)
        {
            Profile = profile;
            this.staged = staged;
            Clock = new CampaignClock(this);
            Starbase = Add(new StarbaseQuest(this));
            Power = Add(new StarbasePowerQuest(this));
            ZoqFotPik = Add(new ZoqFotPikQuest(this));
            War = Add(new KohrAhWarQuest(this));
            Migration = Add(new PkunkMigrationQuest(this));
            Thraddash = Add(new ThraddashQuest(this));
            Ilwrath = Add(new IlwrathQuest(this));
            Ambush = Add(new MyconAmbushQuest(this));
            Intervention = Add(new InterventionQuest(this));
            Rescue = Add(new RescueQuest(this));
            Shofixti = Add(new ShofixtiQuest(this));
            Spathi = Add(new SpathiQuest(this));
            Yehat = Add(new YehatQuest(this));
            Probes = Add(new ProbeQuest(this));
            Add(new UmgahInvestigationQuest(this));
            Pet = Add(new TalkingPetQuest(this));
            Assault = Add(new AssaultQuest(this));
            Ultron = Add(new UltronQuest(this));
            Bomb = Add(new UtwigBombQuest(this));
            Chmmr = Add(new ChmmrQuest(this));
            Vault = Add(new SyreenVaultQuest(this));
            Portal = Add(new PortalQuest(this));
            Add(new RainbowQuest(this));
            Add(new DeepChildrenQuest(this));
            Zex = Add(new ZexQuest(this));
            Helix = Add(new HelixQuest(this));
            SunDevice = Add(new SunDeviceQuest(this));
            Add(new CasterQuest(this));
            foreach (var definition in RecoveryQuestDefinition.All) Add(definition.Create(this));
        }

        T Add<T>(T quest) where T : Quest
        {
            quests.Add(quest.Id,quest);
            return quest;
        }

        internal void Survey(WorldRecord world)
        {
            foreach (var quest in quests.Values) quest.OnSurvey(world);
        }

        internal void Landing(WorldRecord world, Visit visit)
        {
            foreach (var quest in quests.Values) quest.OnLanding(world,visit);
            if (visit.Lost) return;
            foreach (var item in visit.Gathered)
                if (item.Amount > 0 && item.Kind != 0)
                    foreach (var quest in quests.Values) quest.OnRecovery(world,item);
        }

        internal bool CheckRuinAlreadyLooted(int star) => star switch {
            42 => Find("spindle").CheckCompleted(),
            174 => Find("sphere").CheckCompleted(),
            467 => Ultron.CheckStarted(),
            _ => false
        };

        internal bool Shielded(int star, int planet, int moon, bool original) => (star,planet,moon) switch {
            (222,0,-1) => Spathi.Shielded,
            (133,1,-1) => !Chmmr.Unleashed,
            _ => original
        };
    }
}
