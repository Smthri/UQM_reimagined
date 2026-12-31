using System;
using UQM.Campaign;
using UQM.Melee;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Dialogue
{
    sealed class EncounterPanel : TitlePanel
    {
        [SerializeField] Texture2D type, roster;
        protected override Texture2D Font => type;
        static readonly Color Cyan = new Color32(112,222,255,255);
        RectTransform connection;

        void Line(Transform parent, string text, int y, int width, int size, Color color)
        {
            var label = Label(parent,text,0,y,width);
            label.rectTransform.sizeDelta = new Vector2(width,size);
            label.color = color;
        }

        internal void Bind(PlayerProfile profile, StarSystem star, World target, DialogueRequest request,
            OrbitalFleet fleet, Action connect)
        {
            const int width = FlightHud.Width;
            var heading = Rect(transform,"Location",-width / 2,-92,600,154);
            heading.anchorMin = heading.anchorMax = new Vector2(.5f,1);
            Line(heading,Text("ENCOUNTER AT","ВСТРЕЧА"),48,260,21,Cyan);
            foreach (int side in new[] {-1,1})
                Tint(Rect(heading,"Rule",side * 155,48,92,2),Cyan);
            Line(heading,star.special == "SOL" ? Text("Sol","Солнце") : star.name,4,560,44,Amber);
            var primary = star.planets[request.Orbit.Value.planet];
            string location = target.typeId == 254 ? ShipLabels.Name(Fleet.StatsFor(Hull.SaMatra)) : NavigationHud.Name(target);
            if (target.typeId == 254) location = NavigationHud.Name(primary) + "  /  " + location;
            Line(heading,location,-42,540,28,Color.white);

            var frame = Rect(transform,"Bridge",-width / 2,0,width,0);
            frame.anchorMin = Vector2.right;
            frame.anchorMax = Vector2.one;
            MenuFrame.Mount(frame,slim:true);
            var rail = Rect(frame,"Communications",0,0,258,810);
            FlagshipStatus.Create(rail,type,profile);
            Tint(Rect(rail,"Divider",0,21,258,2),Edge);
            Line(rail,Text("CONTACT","КОНТАКТ"),-6,252,17,Cyan);
            Line(rail,request.Context == EncounterContext.Pluto ? Text("Fwiffo","Фвиффо") :
                LogCatalog.Source(request.Group + "/"),-39,250,28,Amber);
            if (fleet.Count > 0)
            {
                Icon(rail,fleet.First,fleet.Second == null ? 0 : -60);
                if (fleet.Second != null) Icon(rail,fleet.Second,60);
                string ships = fleet.Second == null ? ShipLabels.Name(Fleet.StatsFor(fleet.First.Hull)) :
                    fleet.First.Name + " / " + fleet.Second.Name;
                Line(rail,ships,-177,252,22,Color.white);
                Line(rail,fleet.Fortified ? Text("Fortified world","Укреплённый мир") :
                    Text("Ships  ","Корабли  ") + fleet.Count,-211,250,20,Silver);
            }
            else
            {
                Line(rail,NavigationHud.Name(primary),-113,252,26,Color.white);
                Line(rail,Text(primary.type,NavigationHud.WorldTypesRu[primary.typeId]),-148,250,20,Silver);
                Line(rail,star.Coordinates,-200,252,20,Cyan);
            }

            Tint(Rect(rail,"Divider",0,-241,258,2),Edge);
            Line(rail,Text("CONNECTING","СОЕДИНЕНИЕ"),-271,252,18,Cyan);
            Tint(Rect(rail,"Track",0,-298,254,6),Graphite);
            connection = Rect(rail,"Signal",-127,-298,0,6);
            connection.pivot = new Vector2(0,.5f);
            Tint(connection,Cyan);
            Choice(rail,"Open channel",0,-352,256,connect,52,"Открыть канал",24).Select();
        }

        void Icon(Transform rail, AlienRegion region, int x)
        {
            int i = Fleet.BaseIndex(region.Hull);
            var icon = Rect(rail,"Ship class",x,-110,98,98).gameObject.AddComponent<RawImage>();
            icon.texture = roster;
            icon.uvRect = new Rect(i % 5 * .2f,i / 5 * .2f,.2f,.2f);
            icon.raycastTarget = false;
        }

        internal void Progress(float value) => connection.sizeDelta = new Vector2(254 * Mathf.Clamp01(value),6);
    }
}
