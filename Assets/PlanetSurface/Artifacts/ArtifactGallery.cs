using System;
using System.Collections.Generic;
using UQM.AnimatedImages;
using UQM.Campaign;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    // Only the references used by the profile travel with this prefab. Opening
    // it in flight or dialogue doesn't load the entire surface image catalog.
    public sealed class ArtifactGallery : MonoBehaviour
    {
        [SerializeField] ArtifactTile tile;
        [SerializeField] GridLayoutGroup grid;
        [SerializeField] Vector2 singleRowSize;
        [SerializeField] SpriteTrack portal, pet, bomb, sun, sphere, helix, spindle, ultron;
        [SerializeField] SpriteTrack maidens, umgahCaster, burvixCaster, shield, eggCase;
        [SerializeField] SpriteTrack shuttle, beast, code, warpPod, trident, rod, moonbase;
        readonly List<(string name, SpriteTrack image, string flag, int count, int pose)> items = new();
        ArtifactTile[] tiles;
        Vector2 standardSize;

        internal int Count => items.Count;

        internal static ArtifactGallery Create(Transform parent, int pageSize, Action<string> use)
        {
            var prefab = Resources.Load<GameObject>("Artifacts/Artifact Gallery");
            var gallery = Instantiate(prefab,parent,false).GetComponent<ArtifactGallery>();
            gallery.standardSize = gallery.grid.cellSize;
            gallery.tiles = new ArtifactTile[pageSize];
            for (int i = 0; i < pageSize; ++i)
            {
                var slot = Instantiate(gallery.tile,gallery.transform,false);
                slot.Initialize(use);
                gallery.tiles[i] = slot;
            }
            return gallery;
        }

        // As in planets/devices.c, use current possessions. A mission report
        // or a past landing can outlive a device that was traded or consumed.
        internal void Refresh(PlayerProfile profile)
        {
            items.Clear();
            var state = profile.Story;
            void Add(string flag, SpriteTrack image, string en, string ru)
            {
                if (state[flag + "_ON_SHIP"] != 0) items.Add((Text(en,ru),image,flag,1,-1));
            }
            Add("PORTAL_SPAWNER",portal,"Quasi Portal","Квазипортал");
            Add("TALKING_PET",pet,"Talking Pet","Говорящий питомец");
            Add("UTWIG_BOMB",bomb,"Utwig Bomb","Бомба утвигов");
            Add("SUN_DEVICE",sun,"Sun Device","Солнечный прибор");
            Add("ROSY_SPHERE",sphere,"Rosy Sphere","Розовая сфера");
            Add("AQUA_HELIX",helix,"Aqua Helix","Водяная спираль");
            Add("CLEAR_SPINDLE",spindle,"Clear Spindle","Прозрачное веретено");
            int condition = profile.Quests.Ultron.Condition;
            if (condition is >= 1 and <= 4)
                items.Add((condition == 4 ? Text("Perfect Ultron","Исправный Ультрон") :
                    Text("Broken Ultron","Сломанный Ультрон"),ultron,null,1,condition-1));
            Add("MAIDENS",maidens,"Shofixti Maidens","Девушки шофиксти");
            Add("UMGAH_BROADCASTERS",umgahCaster,"Umgah Caster","Передатчик умга");
            Add("BURV_BROADCASTERS",burvixCaster,"Burvix Caster","Передатчик бурвиксов");
            Add("TAALO_PROTECTOR",shield,"Taalo Shield","Щит Таало");
            int eggs = state["EGG_CASE0_ON_SHIP"] + state["EGG_CASE1_ON_SHIP"] + state["EGG_CASE2_ON_SHIP"];
            if (eggs > 0) items.Add((Text("Egg Case","Яичная оболочка"),eggCase,null,eggs,-1));
            Add("SYREEN_SHUTTLE",shuttle,"Syreen Shuttle","Шаттл сирен");
            Add("VUX_BEAST",beast,"VUX Beast","Зверь ВУКС");
            Add("DESTRUCT_CODE",code,"Destruct Code","Код самоуничтожения");
            Add("PORTAL_KEY",warpPod,"Warp Pod","Варп-модуль");
            Add("ARTIFACT_2",trident,"Wimbli's Trident","Трезубец Вимбли");
            Add("ARTIFACT_3",rod,"Glowing Rod","Светящийся жезл");
            Add("MOONBASE",moonbase,"Moonbase","Лунная база");
        }

        internal void ShowPage(int start, PlayerProfile profile, bool canEdit)
        {
            // A short inventory or final page has room to enlarge the icons.
            int remaining = Count - start;
            grid.cellSize = remaining > grid.constraintCount ? standardSize :
                new Vector2(remaining == grid.constraintCount ? standardSize.x : singleRowSize.x,singleRowSize.y);
            for (int i = 0; i < tiles.Length; ++i)
            {
                int index = start + i;
                var slot = tiles[i];
                slot.gameObject.SetActive(index < Count);
                if (index >= Count) continue;
                var item = items[index];
                string flag = item.flag;
                bool usable = canEdit && (flag switch {
                    "TALKING_PET" => profile.Transit.Active && profile.Quests.Pet.Aboard,
                    "UTWIG_BOMB" => profile.Quests.Bomb.CheckDetonation(),
                    _ => profile.Quests.Ultron.CheckPart(flag)
                });
                slot.Show(item.name,item.image.Sequence,item.count,item.pose,usable ? flag : null);
            }
        }
    }
}
