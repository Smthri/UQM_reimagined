using System;
using System.Collections.Generic;
using UQM.Melee;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Dialogue
{
    // One button per actual ship, including duplicate hulls with different crews.
    // Require a fresh selection after each duel, even with only the flagship left.
    sealed class FleetChoice : TitlePanel
    {
        static readonly Color Blue = new Color32(112,222,255,255), Green = new Color32(126,238,181,255),
            Orange = new Color32(255,144,98,255), White = new Color32(238,243,255,255);
        readonly List<Button> commands = new();
        Button leave;
        DialogueScene scene;
        RenderTexture flagship, fortress;
        int selected, opened;
        bool accepted;
        protected override Texture2D Font => scene.type;

        internal static void Show(Transform parent, DialogueScene scene)
        {
            var shade = Rect(parent,"Select fighter",0,0,0,0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Tint(shade,Backdrop).raycastTarget = true;
            var picker = shade.gameObject.AddComponent<FleetChoice>();
            picker.scene = scene;
            picker.Build();
        }

        void Write(Transform parent, string text, int x, int y, int width, int height, Color color, bool left = false)
        {
            var line = Label(parent,text,x,y,width,left);
            line.rectTransform.sizeDelta = new Vector2(width,height);
            line.color = color;
        }

        void Icon(Transform parent, int type, int x, int y, int size)
        {
            var image = Rect(parent,"Ship icon",x,y,size,size).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            if (type == (int)Hull.Flagship)
            {
                flagship = new RenderTexture(240,240,24) { name = "Fitted flagship" };
                FlagshipStatus.Draw(scene.Session.Profile.Ship,flagship);
                image.texture = flagship;
            }
            else if (type == (int)Hull.SaMatra)
            {
                fortress = new RenderTexture(360,180,24) { name = "Sa-Matra defenders" };
                image.rectTransform.sizeDelta = new Vector2(180,90);
                using var portrait = new SaMatraPortrait(fortress,scene.Battle.Target);
                portrait.Refresh();
                image.texture = fortress;
            }
            else
            {
                image.texture = scene.roster;
                image.uvRect = new Rect(type%5*.2f,type/5*.2f,.2f,.2f);
            }
        }

        Button Option(Transform parent, string name, int x, int y, int w, int h, Action onPick)
        {
            var button = MenuButton.Create(parent,name,x,y,w,h,"",() => {
                if (accepted || !DialogueTransition.Interactive) return;
                accepted = true;
                scene.Sound();
                onPick();
                enabled = false;
            });
            commands.Add(button);
            return button;
        }

        void Build()
        {
            opened = Time.frameCount;
            var battle = scene.Battle;
            var ship = scene.Session.Profile.Ship;
            int rows = Mathf.Max(1,(ship.Fleet.Length+1)/2);
            int height = Mathf.Max(490,314 + rows*76);
            var frame = Rect(transform,"Deployment",0,0,1296,height+36);
            MenuFrame.Mount(frame);
            int top = height/2;
            Write(frame,Text("Choose your fighter","Выберите корабль"),-146,top-51,794,36,White,true);
            Write(frame,Text("BATTLE STATIONS","БОЕВАЯ ТРЕВОГА"),420,top-51,340,21,Orange);
            Tint(Rect(frame,"Rule",0,top-84,1160,2),Edge);

            var enemy = Rect(frame,"Defenders",428,6,302,height-210);
            Tint(enemy,Graphite);
            Write(enemy,Text("HOSTILE","ПРОТИВНИК"),0,110,270,19,Orange);
            Icon(enemy,Fleet.BaseIndex(battle.EnemyType),0,37,110);
            Write(enemy,ShipLabels.Name(battle.Opponent),0,-36,276,24,White);
            if (battle.Target != null)
            {
                Write(enemy,Text("Generators  ","Генераторы  ") + battle.Target.Generators,0,-69,276,20,Silver);
                Write(enemy,battle.Target.Generators == 0 ? Text("Gate open","Ворота открыты") :
                    Text("Gate shielded","Ворота закрыты"),0,-106,276,22,Orange);
            }
            else
            {
                Write(enemy,Text("Crew  ","Экипаж  ") + battle.EnemyCrew,0,-69,276,20,Silver);
                Write(enemy,battle.EnemyType == Hull.DamagedAvenger ?
                    Text("Cloak damaged","Отказ маскировки") : Text("Ships left  ","Осталось  ") + battle.Remaining,
                    0,-106,276,23,Orange);
            }

            var flagshipCard = Option(frame,"Flagship",-160,top-154,836,94,battle.DeployFlagship);
            Icon(flagshipCard.transform,(int)Hull.Flagship,-351,0,80);
            Write(flagshipCard.transform,Text("FLAGSHIP","ФЛАГМАН"),-136,19,304,18,Amber,true);
            Write(flagshipCard.transform,ship.ShipName,-98,-13,380,28,White,true);
            var stats = ship.BattleStats;
            Write(flagshipCard.transform,Text("Crew + captain","Экипаж и капитан"),267,18,226,19,Silver);
            Write(flagshipCard.transform,$"{stats.Crew} / {stats.MaxCrew}",267,-13,214,24,Green);

            for (int i = 0; i < ship.Fleet.Length; i++)
            {
                var escort = ship.Fleet[i];
                var card = Option(frame,"Ship " + (i+1),-160+(i%2==0 ? -212 : 212),top-247-76*(i/2),
                    412,68,() => battle.Deploy(escort));
                card.interactable = escort.Crew > 0;
                Icon(card.transform,escort.Type,-145,0,60);
                string title = ShipLabels.Name(escort.Stats);
                Write(card.transform,title,32,14,274,21,White,true);
                string id = escort.Fwiffo ? Text("Fwiffo","Фвиффо") : $"#{i+1:00}";
                Write(card.transform,id,-53,-15,104,19,Blue,true);
                Write(card.transform,Text("Crew  ","Экипаж  ") + $"{escort.Crew}/{escort.Stats.MaxCrew}",
                    88,-15,166,18,card.interactable ? Green : Orange);
            }
            if (ship.Fleet.Length == 0)
                Write(frame,Text("No escorts remaining","Нет кораблей сопровождения"),-160,top-254,760,22,Silver);
            Tint(Rect(frame,"Rule",0,88-top,1160,2),Edge);
            string hint = battle.Target == null ?
                Text("Lost escorts leave the fleet. Losing the flagship ends the mission.",
                    "Потерянные корабли выбывают из флота. Гибель флагмана завершает миссию.") :
                battle.Target.Generators > 0 ?
                Text("Destroy the eight generators, then fly the flagship through the lower gate.",
                    "Уничтожьте восемь генераторов и проведите флагман через нижние ворота.") :
                Text("Send the flagship through the open gate.","Проведите флагман через открытые ворота.");
            Write(frame,hint,-160,52-top,820,19,Silver,true);
            if (battle.CanBreakContact)
            {
                leave = Option(frame,"Break contact",428,52-top,302,46,scene.BreakContact);
                Write(leave.transform,Text("Break contact","Прервать контакт"),0,0,235,22,Amber);
            }
            else Write(frame,Text("Engagement required","Бой неизбежен"),428,52-top,302,21,Orange);
            selected = commands.FindIndex(1,b => b.interactable);
            if (selected < 0 || commands[selected] == leave) selected = 0;
            commands[selected].Select();
            MenuEntrance.Play(frame);
        }

        void Update()
        {
            if (PauseMenu.Blocked || accepted || opened == Time.frameCount || !DialogueTransition.Interactive) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool Key(int i) => keys?[TitleSettings.Current.keys[i]] is ButtonControl binding && binding.wasPressedThisFrame;
            var focus = EventSystem.current?.currentSelectedGameObject;
            for (int i = 0; i < commands.Count; ++i)
                if (commands[i].gameObject == focus) selected = i;
            if (Key(5) || keys?.backspaceKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                if (leave) leave.onClick.Invoke();
            }
            else if (Key(4) || keys?.enterKey.wasPressedThisFrame == true || keys?.spaceKey.wasPressedThisFrame == true ||
                pad?.buttonSouth.wasPressedThisFrame == true) commands[selected].onClick.Invoke();
            else
            {
                int move = Key(0) || keys?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ? -2 :
                    Key(1) || keys?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true ? 2 :
                    Key(2) || keys?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true ? -1 :
                    Key(3) || keys?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true ? 1 : 0;
                if (move == 0) return;
                int last = commands.Count-1;
                if (selected == 0 || selected == last) move = Math.Sign(move);
                if (selected > 0 && selected < last && Math.Abs(move) == 2)
                    selected = Math.Clamp(selected+move,0,last);
                else selected = (selected+move+last+1)%(last+1);
                while (!commands[selected].interactable)
                    selected = (selected+Math.Sign(move)+last+1)%(last+1);
                commands[selected].Select();
                scene.Sound(true);
            }
        }

        void OnDestroy()
        {
            if (flagship) Destroy(flagship);
            if (fortress) Destroy(fortress);
        }
    }
}
