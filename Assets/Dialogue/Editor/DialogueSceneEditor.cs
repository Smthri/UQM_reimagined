using System;
using System.Linq;
using UQM.Campaign;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UQM.Dialogue
{
    [CustomEditor(typeof(DialogueScene))]
    public sealed class DialogueSceneEditor : Editor
    {
        DialogueBook[] books;
        GUIContent[] labels;
        SerializedProperty book, context, coordinates;

        [InitializeOnLoadMethod]
        static void ClearCancelledPreview()
        {
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseString(DialogueScene.PreviewKey);
            };
        }

        void OnEnable()
        {
            book = serializedObject.FindProperty("direct");
            context = serializedObject.FindProperty("context");
            coordinates = serializedObject.FindProperty("coordinates");
            books = AssetDatabase.FindAssets("t:DialogueBook",new[] {"Assets/Dialogue/Resources/Conversations"})
                .Select(g => AssetDatabase.LoadAssetAtPath<DialogueBook>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(b => b).OrderBy(b => b.name,StringComparer.Ordinal).ToArray();
            labels = books.Select(b => new GUIContent(b.DisplayName + "  (" + b.name + ")")).ToArray();
        }

        public override void OnInspectorGUI()
        {
            var owner = (DialogueScene)target;
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.LabelField("Direct Play",EditorStyles.boldLabel);
                int index = Array.FindIndex(books,b=>b == book.objectReferenceValue);
                int chosen = EditorGUILayout.Popup(new GUIContent("Conversation"),index,labels);
                if (chosen >= 0 && chosen != index) book.objectReferenceValue = books[chosen];
                if (chosen < 0) EditorGUILayout.PropertyField(book);
                EditorGUILayout.PropertyField(context);
                EditorGUILayout.PropertyField(coordinates);
                serializedObject.ApplyModifiedProperties();
                EditorGUILayout.HelpBox("Normal Play uses your campaign captain and saves progress. Calls from other scenes supply their own encounter.", MessageType.Info);
                if (owner.gameObject.scene == SceneManager.GetActiveScene() && owner.gameObject.scene.name == "Dialogue")
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Isolated preview",EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox("These buttons start with a fresh captain. The preview exits Play Mode after the encounter without saving.",MessageType.None);
                    if (owner.direct && owner.direct.name == "spathi" && owner.context != EncounterContext.Pluto)
                        EditorGUILayout.HelpBox("Choose Pluto as the context to meet Captain Fwiffo.",MessageType.None);
                    if (GUILayout.Button("Preview first contact")) Queue(new CampaignState());
                    if (owner.direct && owner.direct.name == "chmmr" && GUILayout.Button("Preview the Chmmr emerging"))
                        Queue(new CampaignState { ["CHMMR_EMERGING"] = 1 });
                    if (owner.direct && owner.direct.name == "talkingpet")
                    {
                        if (GUILayout.Button("Preview with Taalo protection"))
                            Queue(new CampaignState { ["TAALO_PROTECTOR"] = 1, ["TAALO_PROTECTOR_ON_SHIP"] = 1 });
                        if (GUILayout.Button("Preview with the Pet aboard"))
                            Queue(new CampaignState { ["TALKING_PET"] = 1, ["TALKING_PET_ON_SHIP"] = 1 });
                    }
                    if (owner.direct && owner.direct.name == "commander" && GUILayout.Button("Preview the Ilwrath attack"))
                        Queue(new CampaignState { ["STARBASE_VISITED"] = 1, ["RADIOACTIVES_PROVIDED"] = 1,
                            ["MOONBASE_DESTROYED"] = 1, ["MOONBASE_ON_SHIP"] = 1 });
                }
            }
            EditorGUILayout.Space();
            DrawPropertiesExcluding(serializedObject, "m_Script","direct","context","coordinates");
            serializedObject.ApplyModifiedProperties();
        }

        static void Queue(CampaignState story)
        {
            SessionState.SetString(DialogueScene.PreviewKey,JsonUtility.ToJson(story));
            EditorApplication.EnterPlaymode();
        }
    }
}
