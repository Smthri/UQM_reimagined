# Unity project guidelines

Apply these guidelines throughout `UQM_reimagined_01/`. Follow the
[workspace guide](../AGENTS.md) for asset production, movement, controls and
the Windows editor workflow. Its empty-template description is historical.
Check [build settings](ProjectSettings/EditorBuildSettings.asset) for the
active scenes and [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)
for the editor version.

**Keep changes limited to the request.** Edit only the files and behavior
needed for the requested result. Leave unrelated code, scenes, prefabs,
settings and assets untouched. Skip opportunistic cleanup and refactoring.

**Prioritize clean, efficient, modular object-oriented code.** Design around
gameplay responsibilities and the lifetime of each object.

Use the supplied [original game](../uqm/src/uqm/) to check triggers, timing,
consequences and edge cases. Translate its behavior into the project's C#
objects and Unity assets. Document intentional differences in the remake.
Leave the original checkout unchanged unless asked to edit it.

## Choose the right level of abstraction

| Responsibility | Where it belongs | Project example |
| --- | --- | --- |
| Rules, decisions and transitions | Focused C# objects with methods that express gameplay actions and checks | [AssaultQuest](Assets/Campaign/Quests/AssaultQuest.cs) |
| Progress that follows a captain across scenes | The [player profile](Assets/Campaign/PlayerProfile.cs) and the state it owns | [CampaignState](Assets/Campaign/CampaignState.cs) and [SystemPatrolState](Assets/SolarSystem/SystemPatrolState.cs) |
| Shared, editable definitions and tuning | ScriptableObject assets, with mutable progress held separately per captain | [Fleet Routes](Assets/Campaign/Resources/Fleet%20Routes.asset) |
| A game mode, its environment, camera and local wiring | A Unity scene with focused components | [Solar System](Assets/Scenes/SolarSystem/Solar%20System.unity) |
| A reusable hierarchy, visuals and component defaults | A prefab with serialized references | [Fleet Contact](Assets/Campaign/Views/FleetContact/Fleet%20Contact.prefab) |
| Unity lifecycle, input, presentation and binding a model to a view | A MonoBehaviour that delegates decisions to the appropriate gameplay object | [FleetContactView](Assets/Campaign/Views/FleetContact/FleetContactView.cs) |

- Keep related code and assets together under the feature that owns them.
  Give each scene or asset its own named folder. Preserve `.meta` files and
  GUIDs when moving assets. Keep editor tooling in `Editor/` folders.
- Give each fact one authoritative owner. Pass the relevant objects into
  collaborators. Keep mutable campaign state out of statics and shared assets.
  A scene or view must be safe to unload and rebuild from the current model.
- Prefer small, cohesive classes and composition. Add a base class or interface
  when it captures real shared behavior or variation. Avoid extra layers for
  simple features and large controllers that own unrelated systems.
- Wire stable references in the Inspector. Instantiate a shared prefab for
  repeated objects and bind each instance to its own model. Reserve procedural
  construction for content that genuinely varies at runtime.
- Cache stable references and unsubscribe from events when the listener's
  lifetime ends. Avoid repeated scene searches, asset loads and unnecessary
  allocations in frame updates. Keep simulation timing independent of frame
  rate so ships move and turn smoothly.
- Make every interactive control clickable with the mouse. Keep English and
  Russian labels usable in the same layout.

## GitHub workflow

- Push to GitHub only when the user explicitly requests a push.
- Always push to a separate branch. Never push directly to `master`.
- Open or update a pull request targeting `master`. Briefly summarize all
  changes on the branch since it diverged from `master`, including earlier
  commits on the branch.

## Quests and scripted events

1. Give every quest its own runtime object in the captain's
   [QuestBook](Assets/Campaign/QuestBook.cs). For distinct behavior, derive
   from [Quest](Assets/Campaign/Quest.cs), give the quest a stable ID and
   register it in the book. For a simple pickup, create a
   [recovery quest definition](Assets/Campaign/RecoveryQuestDefinition.cs)
   under [Recovery Quests](Assets/Campaign/Resources/Recovery%20Quests/).
   Each definition creates a separate quest instance for each captain.
2. Expose progress through typed properties and `Quest.State`. Implement
   `CheckStarted()` and `CheckCompleted()`. Override `CheckFailed()` where
   applicable. Keep checks free of side effects. Put changes and rewards in
   explicit actions or hooks such as `OnSurvey`, `OnLanding` and `OnRecovery`.
   UI and dialogue should call the same quest checks for eligibility.
   The [captain's log](Assets/CaptainsLog/CaptainLog.cs)
   records what the player has learned. A note cannot grant a reward.
3. Use the quest's `Story` and owning profile. Dialogue can stage changes
   against a private copy of the story. Commit decisions, rewards and orders
   together once. Opening a menu, showing a reply or loading a save must
   never replay an effect.
4. Use [CampaignClock](Assets/Campaign/CampaignClock.cs) for dated events
   and fleet arrivals. Let the responsible quest handle the outcome. Account
   for time skips, interrupted travel and re-entry. See
   [PkunkMigrationQuest](Assets/Campaign/Quests/PkunkMigrationQuest.cs) for
   a journey that can reverse direction.

For example, the Talking Pet diversion uses `AssaultQuest.CheckDiversion()`
to offer the action. When the dialogue commits, the patrols receive departure
orders before the checkpoint. The scene moves the ship models according to
those orders. Reloading mid-retreat resumes the flight without another hail.

## Saves and verification

- Persist enough state to resume the current game accurately, including pending
  events, fleet orders and unfinished encounters. Rebuild runtime objects and
  views on load. When a cleaner model requires an incompatible format, update
  the version in [ProfilePersistence](Assets/Campaign/ProfilePersistence.cs)
  and mention the need for a fresh campaign. Skip legacy migrations unless
  requested. Protect unreadable saves from automatic overwrite.
- Use the smallest relevant check. Review text changes directly. For scripts,
  check compilation. For assets, check the affected imports. Use Play Mode
  only when needed to verify changed behavior, and exercise just that path
  with a temporary captain. Report what you checked.
- Keep [optional checks](../verification/Unity/) outside `Assets/`. Do not
  add tests, run the full suite or regenerate previews unless requested.
  With the project closed, pass a single check's `-executeMethod` and flags
  to [Check changes.cmd](../verification/Check%20changes.cmd). The full Unity
  and Blender suite requires `all`. Avoid opening a second editor.
