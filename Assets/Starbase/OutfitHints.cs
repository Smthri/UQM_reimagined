using UQM.Melee;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    // This is a separate raycast target so help still works on unavailable
    // parts. Consume presses and clicks here before they reach the shop card.
    sealed class OutfitHints : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerClickHandler
    {
        internal FlagshipOutfitter Panel;
        internal int Part;
        public void OnPointerEnter(PointerEventData e) => Panel.ShowHint(this);
        public void OnPointerExit(PointerEventData e) => Panel.HideHint(this);
        public void OnPointerDown(PointerEventData e) { }
        public void OnPointerClick(PointerEventData e) { }
        void OnDisable() { if (Panel) Panel.HideHint(this); }
    }

    internal sealed partial class FlagshipOutfitter
    {
        OutfitHints installedHelp, hovered;
        RectTransform tooltip;
        SetupText hintTitle, effect, detail;

        void BuildHints(RawImage lander)
        {
            OutfitHints Mark(Transform parent,int id,int inset)
            {
                var badge = Rect(parent,"Module help",inset,-inset,24,24);
                badge.anchorMin = badge.anchorMax = Vector2.up;
                if (!station && id >= (int)Module.CrewPod)
                {
                    badge.anchorMin = badge.anchorMax = new Vector2(0,.5f);
                    badge.anchoredPosition = Vector2.right*37;
                }
                Tint(badge,Edge).raycastTarget = true;
                Tint(Rect(badge,"Inset",0,0,20,20),Graphite);
                var mark = Label(badge,"?",0,0,18);
                mark.rectTransform.sizeDelta = new Vector2(18,19);
                mark.color = Ice;
                var help = badge.gameObject.AddComponent<OutfitHints>();
                help.Panel = this;
                help.Part = id;
                return help;
            }

            for (int id=1; id<items.Length; ++id) Mark(items[id].transform,id,17);
            Mark(lander.transform,0,10);
            installedHelp = Mark(installed.transform,0,10);

            // No graphic in the floating panel can steal the pointer from '?'.
            int width = station ? 400 : 560;
            tooltip = Rect(transform,"Module hint",0,0,width,100);
            Tint(tooltip,Edge);
            Tint(Rect(tooltip,"Background",0,0,width-4,96),Ink);
            hintTitle = Label(tooltip,"",0,27,width-32,true);
            hintTitle.rectTransform.sizeDelta = new Vector2(width-32,station ? 22 : 24);
            hintTitle.color = Amber;
            effect = Label(tooltip,"",0,-2,width-32,true);
            effect.rectTransform.sizeDelta = new Vector2(width-32,station ? 20 : 22);
            effect.color = Color.white;
            detail = Label(tooltip,"",0,-27,width-32,true);
            detail.rectTransform.sizeDelta = effect.rectTransform.sizeDelta;
            tooltip.gameObject.SetActive(false);
        }

        void RefreshHints(int id)
        {
            installedHelp.Part = id;
            installedHelp.gameObject.SetActive(id != 0);
            if (hovered) ShowHint(hovered);
        }

        internal void ShowHint(OutfitHints help)
        {
            if (station && StationPanel.Busy) return;
            hovered = help;
            help.GetComponent<Image>().color = Amber;
            int id = help.Part;
            hintTitle.Text = id != 0 ? Part(id) : Bomb ? Text("Utwig Bomb","Бомба утвигов") :
                Text("Planet lander","Посадочный модуль");
            (effect.Text,detail.Text) = Benefits(id);
            Vector2 origin = transform.InverseTransformPoint(help.transform.position);
            // Above the shop cards, or left of the two supply thumbnails.
            float half = tooltip.rect.width / 2;
            tooltip.anchoredPosition = origin.y < -100
                ? new Vector2(Mathf.Clamp(origin.x,half-696,696-half),origin.y+74)
                : new Vector2(origin.x-half-24,origin.y);
            tooltip.gameObject.SetActive(true);
        }

        internal void HideHint(OutfitHints help)
        {
            if (hovered != help) return;
            hovered = null;
            help.GetComponent<Image>().color = Edge;
            if (tooltip) tooltip.gameObject.SetActive(false);
        }

        (string,string) Benefits(int id)
        {
            switch (id)
            {
                case 0 when Bomb: return (Text("Chmmr crystals amplify the bomb.","Кристаллы чммр усиливают бомбу."),
                    Text("Replaces ten modules and the landers.","Заменяет десять модулей и катера."));
                case 0: return (Text("Lands a crew on a planet.","Высаживает экипаж на планету."),
                    station ? Text("Collect minerals and life forms.","Собирайте руду и биообразцы.") :
                    Text("No effect on combat.","Не влияет на бой."));
                case 1: return (Text("+8 top speed per pair.","+8 к скорости за пару."),
                    Text("Fits the outer drive rails.","Крепится на внешних рельсах."));
                case 2: return (Text("+2 turn rate per pair.","+2 к манёвренности за пару."),
                    Text("Fits the inner steering rails.","Крепится на внутренних рельсах."));
                case 3: return (Text("+50 crew berths.","+50 мест для экипажа."),
                    station ? Text("Hire crew at the shipyard.","Нанимайте экипаж на верфи.") :
                    Text("Use Fill pods to add crew.","Нажмите «Заполнить» для набора."));
                case 4: return (Text("Stores 500 units of minerals.","Вмещает 500 ед. минералов."),
                    station ? Text("Sell minerals at the starbase.","Продавайте минералы на базе.") :
                    Text("No effect on combat.","Не влияет на бой."));
                case 5: case 6: return (Text($"Holds {Tank(id)/100} units of fuel.",$"Вмещает {Tank(id)/100} ед. топлива."),
                    station ? Text("Buy fuel after installation.","После установки заправьте бак.") :
                    Text("Drain fuel before removing.","Перед снятием слейте топливо."));
                case 7: return (Text("Recharges combat energy faster.","Ускоряет зарядку батареи в бою."),
                    Text("Only the first 3 dynamos count.","Учитываются до 3 генераторов."));
                case 8: return (Text("+1 energy per recharge cycle.","+1 ед. энергии за цикл зарядки."),
                    Text("Works with dynamo units.","Сочетается с генераторами."));
                case 9: case 10: case 11:
                    var gun = ShipWeapons.For("flagship").Gun((Module)id);
                    string firing = slot switch {
                        0 => Text("Fires aft.","Стреляет назад."),
                        13 => Text("Fires to both sides.","Стреляет на оба борта."),
                        14 => Text("Fires two shots in a forward V.","Стреляет веером вперёд."),
                        _ => Text("Fires forward.","Стреляет вперёд.")
                    };
                    return (firing,Text($"{gun.damage} damage per hit. +{gun.cost} energy per volley.",
                        $"Урон {gun.damage}. +{gun.cost} к расходу энергии за залп."));
                case 12:
                    int extra = ShipWeapons.For("flagship").primary.trackerCost;
                    return (Text("Guides shots toward the enemy.","Наводит снаряды на противника."),
                        Text($"+{extra} energy per volley. Max 3 trackers.",$"+{extra} энергии за залп. До 3 систем."));
                default:
                    var beam = ShipWeapons.For("flagship").secondary;
                    return (Text("Special fire hits ships and shots.","Спецогонь по врагам и снарядам."),
                        Text($"+{beam.damage} damage, +{beam.cost} energy per module.",$"+{beam.damage} урона, +{beam.cost} энергии за модуль."));
            }
        }
    }
}
