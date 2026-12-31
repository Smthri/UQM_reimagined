using UnityEngine;

namespace UQM.Campaign
{
    // Shared authoring data only. Create a fresh quest for each captain,
    // including the private story snapshots used by conversations.
    [CreateAssetMenu(menuName = "UQM/Recovery quest", fileName = "Recovery quest")]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class RecoveryQuestDefinition : ScriptableObject
    {
        static RecoveryQuestDefinition[] definitions;
        internal static RecoveryQuestDefinition[] All => definitions ??=
            Resources.LoadAll<RecoveryQuestDefinition>("Recovery Quests");

        [Tooltip("Stable quest ID in the captain's log.")]
        [SerializeField] string questId;
        [Header("Location in the star catalogue")]
        [SerializeField, Range(0,501)] int star;
        [SerializeField, Range(0,8)] int planet;
        [Tooltip("Use -1 for the primary planet.")]
        [SerializeField] int moon = -1;
        [Header("UQM story fields")]
        [Tooltip("Permanent discovery or encounter flag.")]
        [SerializeField] string discovery;
        [Tooltip("Optional flag for the item aboard the flagship.")]
        [SerializeField] string aboard;

        internal RecoveryQuest Create(QuestBook book) =>
            new(book,questId,star,planet,moon,discovery,string.IsNullOrEmpty(aboard) ? null : aboard);
    }
}
