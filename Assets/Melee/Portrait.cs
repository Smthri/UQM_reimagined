using UnityEngine;
using UnityEngine.UI;

namespace UQM.Melee
{
    // Keep the .ani layers and the draw order from uqm/src/uqm/status.c.
    public sealed class Portrait
    {
        readonly Ship ship;
        readonly RawImage[] layers = new RawImage[5];
        readonly int columns;
        readonly float row, height, width;
        float helm, thrust, gun, special;

        public Portrait(RectTransform parent, Ship s)
        {
            ship = s;
            bool flagship = s.hull == Hull.Flagship;
            // Each rendered cockpit uses 440 x 240 cells, four across from
            // the top left. Both forms of a ship use its base hull's crew.
            var key = flagship ? "Flagship" : Fleet.Stats[s.BaseIndex].Key;
            var atlas = Resources.Load<Texture2D>("Captains/" + key);
            if (atlas && atlas.height >= 240)
            {
                columns = 4;
                height = 240f / atlas.height;
                row = 1 - height;
            }
            else
            {
                // The original flagship instruments use one row of 58 x 32 cells.
                if (!flagship) atlas = Resources.Load<Texture2D>("Captains/Cockpits");
                columns = flagship ? 15 : 20;
                height = flagship ? 1 : 1f/25;
                row = flagship ? 0 : s.BaseIndex / 25f;
            }
            width = 1f / columns;
            var names = new[] { "Cockpit", "Helm", "Thrust", "Weapon", "Special" };
            for (int i = 0; i < layers.Length; i++)
            {
                var item = new GameObject(names[i], typeof(RectTransform), typeof(RawImage));
                item.layer = parent.gameObject.layer;
                var image = layers[i] = item.GetComponent<RawImage>();
                var rect = image.rectTransform;
                rect.SetParent(parent, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
                image.texture = atlas;
                image.raycastTarget = false;
            }
            Refresh();
        }

        public void Refresh()
        {
            // The intermediate cel is one original 24 Hz frame. This
            // smoothing affects only the UI, never weapons or ship motion.
            float step = GameplayTime.Delta * 24;
            var input = ship.input;
            float delta = Mathf.DeltaAngle(ship.oldAngle, ship.angle);
            float steering = Mathf.Abs(delta) > .02f ? Mathf.Sign(delta) : input.turn;
            helm = Mathf.MoveTowards(helm, steering * 2, step);
            thrust = Mathf.MoveTowards(thrust, input.thrust ? 2 : 0, step);
            gun = Mathf.MoveTowards(gun, input.fire ? 2 : 0, step);
            special = Mathf.MoveTowards(special, input.special ? 2 : 0, step);
            int switches = 12 + Mathf.RoundToInt(special);
            if (ship.hull == Hull.Scout)
                switches = 12 + 2 * ship.switches + (input.special ? 1 : 0);

            Frame(0, 0);
            Frame(1, 3 + Mathf.RoundToInt(helm), 3);
            Frame(2, 6 + Mathf.RoundToInt(thrust), 6);
            Frame(3, 9 + Mathf.RoundToInt(gun), 9);
            Frame(4, switches, 12);
            Color tint = ship.crew <= 0 ? new Color(.24f, .24f, .3f)
                : Color.Lerp(Color.white, new Color(1, .35f, .22f), (float)(ship.hurt / 3));
            foreach (var image in layers) image.color = tint;
        }

        void Frame(int layer, int pose, int idle = -1)
        {
            var image = layers[layer];
            image.enabled = pose != idle;
            if (!image.enabled) return;
            int across = pose % columns;
            int down = pose / columns;
            image.uvRect = new Rect(across * width, row - down * height, width, height);
        }
    }
}
