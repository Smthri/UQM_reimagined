using System;
using UnityEngine;
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public enum QuestState { NotStarted, InProgress, Completed, Failed }

    // A quest belongs to one captain. Its typed progress reads the same saved
    // fields as the original dialogue callbacks, including after a story swap.
    // The journal may be empty, incomplete or even misleading.
    public abstract class Quest
    {
        protected Quest(QuestBook book, string id)
        {
            Book = book;
            Id = id;
        }

        protected QuestBook Book { get; }
        public PlayerProfile Profile => Book.Profile;
        protected CampaignState Story => Book.Story;
        public string Id { get; }
        public string Title => LogCatalog.Title(Id);
        public QuestNotes Notes => Profile.Log.Find(Id);

        public QuestState State => CheckCompleted() ? QuestState.Completed :
            CheckFailed() ? QuestState.Failed : CheckStarted() ? QuestState.InProgress : QuestState.NotStarted;

        public abstract bool CheckStarted();
        public abstract bool CheckCompleted();
        public virtual bool CheckFailed() => false;

        // Hooks for quests which react to discovery even if the lander is
        // later lost. Only a successful recovery may transfer equipment.
        protected internal virtual void OnSurvey(WorldRecord world) { }
        protected internal virtual void OnLanding(WorldRecord world, Visit visit) { }
        protected internal virtual void OnRecovery(WorldRecord world, InventoryItem item) { }

        protected void Listen(string order, Action handle) => Book.Clock.Register(order,handle);
        protected void Schedule(string order, int months = 0, int days = 0, int years = 0) =>
            Book.Clock.Schedule(order,months,days,years);
        protected int? Due(string order) => Book.Clock.Due(order);
        protected static FleetRoutes Routes => FleetRoutes.Current;
        protected static Vector2Int Home(int race) => AlienRegion.All[race].Home;
        internal FleetState Fleet(int race) => Story.fleets[race];
    }
}
