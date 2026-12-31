using System.Collections;
using UQM.Dialogue;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    public sealed class StarbaseMenu : StationPanel
    {
        protected override void Build()
        {
            if (Profile.Quests.Starbase.CheckBriefing())
                StartCoroutine(ResumeBriefing());
            StationOrbit.Create();
            Button Row(int index,string name,string text,System.Action action) =>
                Command(name,text,-432,-82-63*index,456,56,action,29);
            var commands = new[] {
                Row(0,"Starbase Commander",Text("Starbase Commander","Командир базы"),Talk),
                Row(1,"Outfit Starship",Text("Outfit Starship","Оснастить флагман"),() => Leave("Outfit Starship")),
                Row(2,"Shipyard",Text("Shipyard","Верфь"),() => Leave("Shipyard")),
                Row(3,"Depart Starbase",Text("Depart Starbase","Покинуть базу"),Depart)
            };
            for (int i=0; i<commands.Length; ++i)
            {
                var prev = commands[(i+3)%4];
                var next = commands[(i+1)%4];
                commands[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit, selectOnUp = prev, selectOnLeft = prev,
                    selectOnDown = next, selectOnRight = next
                };
            }
            MenuEntrance.Play((RectTransform)transform);
        }

        void Talk() => DialogueScene.Open(Profile,new DialogueRequest("starbase",EncounterContext.Home));

        void Depart()
        {
            if (Profile.Depart()) SceneFade.Load(Profile.ResumeScene);
            else SaveFailed();
        }

        IEnumerator ResumeBriefing()
        {
            yield return null;
            while (Busy) yield return null;
            Talk();
        }
    }
}
