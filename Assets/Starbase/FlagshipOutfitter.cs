using System;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    // This control has no station lifecycle of its own. The picker supplies
    // a local ship and uses the title's existing canvas, input and audio.
    internal sealed partial class FlagshipOutfitter : TitlePanel
    {
        OutfitStarship station;
        Supplies Ship;
        Texture2D type;
        AudioClip spark;
        protected override Texture2D Font => type;
        internal Button Selected => selected;
        Button addCrew, releaseCrew, fillCrew, emptyCrew, drain;
        SetupText crew, complement;

        internal void BuildStation(OutfitStarship host, Supplies ship, Texture2D font)
        {
            station = host;
            Ship = ship;
            type = font;
            Build();
        }

        internal void ShowMelee(TitleMenu owner, Supplies ship)
        {
            if (Ship == ship) return;
            Ship = ship;
            if (!menu)
            {
                menu = owner;
                type = owner.setup.type;
                spark = Resources.Load<AudioClip>("Audio/nemesis/03 zap");
                Build();
            }
            else RebuildShip();
            Refresh();
        }

        Button Command(string name, string text, int x, int y, int width, int height, Action action, int fontHeight = 24)
        {
            if (station) return station.Command(name,text,x,y,width,height,action,fontHeight);
            var button = Choice(transform,text,x,y,width,action,height,fontHeight:fontHeight);
            button.name = name;
            return button;
        }

        SetupText Caption(string text, int x, int y, int width, int height, Color color)
        {
            var label = Label(transform,text,x,y,width);
            label.rectTransform.sizeDelta = new Vector2(width,height);
            label.color = color;
            return label;
        }

        void RefreshAfterChange(string message = "")
        {
            if (station) station.RefreshAfterChange(message);
            else Refresh();
        }

        // Keep utility parts in the same places when the three guns become
        // available. Give the long weapon names the entire last row.
        void LayoutMeleeModule(int id)
        {
            bool gun = id >= (int)Module.Gun && id <= (int)Module.Cannon;
            int index = gun ? id - (int)Module.Gun : id - (int)Module.CrewPod - (id > (int)Module.Cannon ? 3 : 0);
            int columns = gun ? 3 : 4;
            int pitch = 1392 / columns;
            int x = (2*(index%columns) + 1 - columns) * pitch / 2;
            int row = gun ? 2 : index/columns;
            int height = Weapon(slot) ? 56 : 82;
            int y = Weapon(slot) ? -164 - row*63 : -181 - row*92;
            Place((RectTransform)items[id].transform,x,y,pitch-10,height);
            int size = Mathf.Min(height,68);
            Place(pictures[id].rectTransform,91-pitch/2,0,size,size);

            const int line = 23;
            int width = pitch-154;
            string name = Part(id);
            int split = SetupText.Wrap(name,width,line).Count > 1 ? name.IndexOf(' ') : -1;
            names[id].Text = split < 0 ? name : name[..split];
            secondLines[id].Text = split < 0 ? "" : name[(split+1)..];
            Place(names[id].rectTransform,46,split < 0 ? 0 : 12,width,line);
            Place(secondLines[id].rectTransform,46,-12,width,line);
        }

        // Super Melee has no shipyard to visit. As at the yard, the captain
        // is separate from the crew assigned to the installed pods.
        void BuildCrew()
        {
            const int x = 138;
            Tint(Rect(transform,"Flagship crew",x,TableY,224,396),Ink);
            Tint(Rect(transform,"Crew heading",x,246,224,44),Graphite);
            Caption(Text("Crew","Экипаж"),x,246,208,25,Ice);
            crew = Caption("",x,202,208,27,Color.white);
            releaseCrew = Command("Release crew","-1",x-53,156,98,44,() => Crew(-1));
            addCrew = Command("Add crew","+1",x+53,156,98,44,() => Crew(1));
            fillCrew = Command("Fill crew",Text("Fill pods","Заполнить"),x,103,204,44,() => Crew(Ship.CrewCapacity));
            emptyCrew = Command("Release crew all",Text("Release all","Снять всех"),x,50,204,44,() => Crew(-Ship.Crew));
            Caption(Text("+1 captain","+1 капитан"),x,4,206,21,Silver);
            complement = Caption("",x,-24,206,23,Green);
            Tint(Rect(transform,"Crew divider",x,-49,202,2),Edge);
            Caption(Text("Click a mount","Выберите гнездо"),x,-74,212,21,Amber);
            Caption(Text("Drag to tilt","Тяните для наклона"),x,-103,212,20,Silver);
        }

        void Crew(int change)
        {
            Ship.Crew = Mathf.Clamp(Ship.Crew + change,0,Ship.CrewCapacity);
            Refresh();
        }

        void RefreshCrew()
        {
            crew.Text = $"{Ship.Crew} / {Ship.CrewCapacity}";
            complement.Text = Text("In battle   ","В бою   ") + Ship.BattleStats.Crew;
            releaseCrew.interactable = emptyCrew.interactable = Ship.Crew > 0;
            addCrew.interactable = fillCrew.interactable = Ship.Crew < Ship.CrewCapacity;
            drain.interactable = Ship.Fuel > 0;
        }
    }
}
