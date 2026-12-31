using System;
using UnityEditor;
using UnityEngine;

namespace UQM.Melee
{
    [CustomEditor(typeof(ShipWeapons))]
    public sealed class ShipWeaponsEditor : Editor
    {
        [MenuItem("UQM/Weapon settings")]
        static void SelectShip()
        {
            var assets = Resources.LoadAll<ShipWeapons>("Weapons");
            Array.Sort(assets,(a,b) => string.CompareOrdinal(a.name,b.name));
            var menu = new GenericMenu();
            foreach (var asset in assets)
                menu.AddItem(new GUIContent(asset.name),asset == Selection.activeObject,() => {
                    Selection.activeObject = asset;
                    EditorGUIUtility.PingObject(asset);
                });
            menu.ShowAsContext();
        }

        SerializedProperty weapon;

        void Section(string title, SerializedProperty data)
        {
            weapon = data;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
        }

        void Field(string field, string label)
        {
            EditorGUILayout.PropertyField(weapon.FindPropertyRelative(field),new GUIContent(label));
        }

        void TimeField(string field, string label)
        {
            var ticks = weapon.FindPropertyRelative(field);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(ticks,new GUIContent(label));
                GUILayout.Label($"{ticks.intValue/24.0:0.###} s",EditorStyles.miniLabel,GUILayout.Width(65));
            }
        }

        void Beam()
        {
            Field("damage","Damage");
            Field("range","Range (px)");
        }

        void Projectile(bool damage=true, bool moving=true, bool expires=true)
        {
            if (damage) Field("damage","Damage");
            Field("hitPoints","Hit points");
            if (moving) Field("speed","Speed (px/s)");
            if (expires) TimeField("lifetime","Lifetime");
            Field("radius","Radius (px)");
        }

        void Turn() => Field("turnRate","Turn rate (°/s)");
        void Spread() => Field("spread","Half-angle (°)");
        void Muzzle() => Field("muzzle","Muzzle offset (px)");
        void Lateral() => Field("lateral","Side offset (px)");

        void Primary(string key)
        {
            Field("cost","Energy cost");
            TimeField("interval",key=="probe" ? "Discharge interval" : "Fire interval");
            switch (key)
            {
                case "skiff": case "intruder": Beam(); return;
                case "avatar": Beam(); Muzzle(); return;
                case "xform": Beam(); Lateral(); return;
                case "drone": Beam(); Spread(); return;
                case "probe":
                    Field("damage","Damage per hit");
                    Field("minLength","Shortest link (px)");
                    Field("maxLength","Longest link (px)");
                    return;
            }

            Projectile();
            switch (key)
            {
                case "guardian":
                    Spread(); Turn();
                    Field("drift","Random turn (°)");
                    TimeField("period","Drift interval");
                    break;
                case "mauler":
                    Field("impulse","Recoil and impact (px/s)");
                    Field("maxSpeed","Recoil speed cap (px/s)");
                    break;
                case "cruiser":
                    Field("acceleration","Acceleration (px/s²)");
                    Field("maxSpeed","Top speed (px/s)");
                    Turn();
                    Field("aiSpeed","AI lead speed (px/s)");
                    break;
                case "marauder":
                    Field("count","Blade limit");
                    TimeField("duration","Released lifetime");
                    Field("range","Seek radius (px)");
                    Field("maxSpeed","Seek speed (px/s)");
                    Turn();
                    break;
                case "trader":
                    TimeField("period","Charge interval");
                    Field("count","Charge doublings");
                    Field("radiusPerDamage","Extra radius per damage");
                    break;
                case "ywing": Lateral(); Spread(); Turn(); break;
                case "podship":
                    Field("launchRadius","Launch clearance (px)"); Turn();
                    TimeField("period","Decay interval");
                    TimeField("duration","Safe time for owner");
                    break;
                case "eluder": Muzzle(); return;
                case "jugger":
                    Field("count","Barrels");
                    Field("lateral","Barrel spacing (px)");
                    break;
                case "terminator": Lateral(); break;
                case "fury": case "avenger": case "stinger": Spread(); break;
            }
            Field("aiRange","AI firing range (px)");
        }

        void Secondary(string key)
        {
            if (key!="probe")
                Field("cost",key switch {
                    "guardian" => "Minimum energy",
                    "mauler" or "fury" => "Energy gained",
                    "flagship" => "Energy per module",
                    _ => "Energy cost"
                });
            if (key!="scout") TimeField("interval",key=="jugger" ? "Shield duration" : "Fire interval");
            switch (key)
            {
                case "guardian":
                    Field("damage","Ram damage");
                    Field("speed","Speed (px/s)");
                    Field("drain","Drain per battery tick");
                    break;
                case "skiff": TimeField("duration","Phase duration"); break;
                case "broodhome":
                    Projectile(false); Field("launchRadius","Launch clearance (px)"); Turn();
                    Field("count","DOGI limit");
                    Field("drain","Energy drained");
                    Field("impulse","Push (px/s)");
                    TimeField("period","Drain interval");
                    break;
                case "avatar": Field("impulse","Tractor pull (px/s)"); break;
                case "cruiser": case "stinger": Beam(); break;
                case "flagship":
                    Field("damage","Damage per module");
                    Field("range","Range (px)");
                    break;
                case "marauder":
                    Projectile();
                    Field("count","Clouds per volley");
                    break;
                case "trader":
                    Projectile(false);
                    TimeField("duration","Confusion duration");
                    break;
                case "podship": Field("count","Crew restored"); break;
                case "nemesis":
                    Projectile(false); Turn();
                    Field("count","Marine limit");
                    Field("damage","Boarding damage");
                    TimeField("period","Boarding interval");
                    break;
                case "scout":
                    Field("count","Presses to detonate");
                    Field("damage","Maximum damage");
                    Field("range","Blast radius (px)");
                    break;
                case "probe": Field("range","Harvest radius (px)"); break;
                case "eluder":
                    Projectile(); Muzzle();
                    Field("trackingAngle","Turn per correction (°)");
                    TimeField("period","Steering interval");
                    break;
                case "penetrator":
                    Field("count","Maximum crew pulled");
                    Field("range","Call radius (px)");
                    Projectile(false); Spread(); Turn();
                    break;
                case "torch":
                    Projectile(moving:false);
                    Field("impulse","Boost (px/s)");
                    Field("maxSpeed","Speed cap (px/s)");
                    break;
                case "drone": Field("range","Jump distance (px)"); break;
                case "dreadnought":
                    Projectile(false); Field("launchRadius","Launch clearance (px)"); Spread(); Turn();
                    Field("damage","Laser damage");
                    Field("range","Laser range (px)");
                    TimeField("period","Laser interval");
                    TimeField("duration","Time reserved for return");
                    break;
                case "intruder": Projectile(false); Turn(); break;
                case "terminator": TimeField("duration","Shield duration"); break;
            }
        }

        void Flagship(SerializedProperty primary, SerializedProperty extras)
        {
            Section("All gun mounts",primary);
            Field("volleyCost","Base volley cost");
            Field("trackerCost","Cost per tracker");
            TimeField("interval","Volley interval");
            Muzzle();
            Field("sideMuzzle","Side muzzle offset (px)");
            Spread();
            Field("trackingAngle","Tracking step (°)");
            TimeField("period","Base steering interval");
            Field("aiRange","AI firing range (px)");
            for (int i=0; i<3; i++)
            {
                Section(((PlanetSurface.Module)((int)PlanetSurface.Module.Gun+i)).ToString(),
                    i==0 ? primary : extras.GetArrayElementAtIndex(i-1));
                Field("cost","Cost per mount");
                Projectile();
            }
        }

        void Guard(string title, SerializedProperty guard, bool sentinel)
        {
            Section(title,guard);
            Field("prefab","Projectile prefab");
            TimeField("duration","First launch");
            TimeField("interval","Launch interval");
            Field("count","Active limit");
            Projectile(false,expires:false);
            Field("damage",sentinel ? "Damage to projectiles" : "Damage");
            Spread(); Turn();
            TimeField("period","Contact interval");
            if (sentinel) Field("impulse","Push (px/s)");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var key = ((ShipWeapons)target).Key;
            var primary = serializedObject.FindProperty("primary");
            var secondary = serializedObject.FindProperty("secondary");
            var extras = serializedObject.FindProperty("extras");

            EditorGUILayout.HelpBox("Times use 24 battle ticks per second at every frame rate. Distances use combat pixels.",MessageType.Info);
            if (key=="samatra")
            {
                Guard("Comets",primary,false);
                Guard("Sentinels",secondary,true);
                Section("Generators",extras.GetArrayElementAtIndex(0));
                Field("radius","Radius (px)");
            }
            else if (key=="flagship")
            {
                Flagship(primary,extras);
                Section("Point defense",secondary);
                Secondary(key);
            }
            else
            {
                var stats = key=="ywing" ? Fleet.YWing : Array.Find(Fleet.Stats,s => s.Key==key);
                Section("Primary   ·   " + (key=="xform" ? "Twin lasers" : stats.Primary),primary);
                Primary(key);
                if (key!="blade")
                {
                    Section("Secondary   ·   " + stats.Secondary,secondary);
                    Secondary(key);
                }
                if (key=="broodhome")
                {
                    Section("Crystal fragments",extras.GetArrayElementAtIndex(0));
                    Projectile();
                    Field("count","Shards per crystal");
                }
                if (key=="avatar")
                {
                    Section("ZapSats",extras.GetArrayElementAtIndex(0));
                    Field("count","Satellites");
                    Projectile(false,false,false);
                    Field("launchRadius","AI avoidance radius (px)");
                    Field("muzzle","Orbit radius (px)");
                    Field("turnRate","Orbit speed (°/s)");
                    Beam();
                    TimeField("period","Fire interval");
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
