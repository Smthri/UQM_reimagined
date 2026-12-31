using UnityEngine;
using UnityEngine.UI;

namespace UQM.Starbase
{
    // Short-lived streaks in socket coordinates. The mount supplies the
    // position and orientation, even when the player immediately turns it.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class OutfitSparks : MaskableGraphic
    {
        float age;

        void Update()
        {
            age += GameplayTime.Delta;
            if (age >= .5f) Destroy(gameObject);
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float seam = rectTransform.rect.height * .3f;
            for (int i=0; i<36; ++i)
            {
                // Stagger ignition across the two seams without touching
                // the campaign's random number generator.
                float t = age - (i%6)*.014f;
                float life = .24f + .01f * (i*7%19);
                if (t < 0 || t >= life) continue;
                float fade = 1 - t/life;
                float angle = i*2.4f;
                var direction = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var start = new Vector2(11 * Mathf.Sign(direction.x), i%2 == 0 ? seam : -seam);
                float speed = 120 + i*97%205;
                var head = start + direction * (6 + speed*t*(1-t)) + Vector2.down * (130*t*t);
                var tail = head - direction * (3 + fade*speed*.047f);
                Vector2 width = new Vector2(-direction.y,direction.x) * (1+fade);
                Color32 gold = new(255,171,4,(byte)(185*fade));
                Color32 hot = new(255,244,52,(byte)(255*Mathf.Min(1,fade*3)));
                int v = mesh.currentVertCount;
                mesh.AddVert(tail, gold, Vector2.zero);
                mesh.AddVert(head-width, hot, Vector2.zero);
                mesh.AddVert(head+direction*3, new Color32(255,255,200,hot.a), Vector2.zero);
                mesh.AddVert(head+width, hot, Vector2.zero);
                mesh.AddTriangle(v,v+1,v+2);
                mesh.AddTriangle(v,v+2,v+3);
            }
        }
    }
}
