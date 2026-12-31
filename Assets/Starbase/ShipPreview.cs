using System;
using UQM.SolarSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UQM.Starbase
{
    // Render only when the tilt, equipment or fuel level has changed.
    [RequireComponent(typeof(RawImage))]
    sealed class ShipPreview : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        Camera lens;
        GameObject stage;
        RenderTexture target;
        RectTransform view;
        Action<float> tilt;
        float previousY;
        public Transform Pivot { get; private set; }

        public void Initialize(int width, int height, Action<float> onTilt)
        {
            tilt = onTilt;
            var image = GetComponent<RawImage>();
            view = image.rectTransform;
            image.raycastTarget = true;
            image.texture = target = new RenderTexture(width*2,height*2,24) { name = name + " preview" };
            stage = new GameObject(name + " studio");
            stage.transform.position = Vector3.back * 600;
            stage.SetActive(false);
            Pivot = new GameObject("Ship pivot").transform;
            Pivot.SetParent(stage.transform,false);
            // Leave depth for tilted models, even in a wide viewport.
            lens = FlagshipStatus.PortraitCamera(stage.transform,target,height/4f,true);
        }

        float LocalY(Vector2 screen, Camera camera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(view,screen,camera,out var point);
            return point.y / view.rect.height;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            e.eligibleForClick = false;
            previousY = LocalY(e.pressPosition,e.pressEventCamera);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            float y = LocalY(e.position,e.pressEventCamera);
            float delta = y - previousY;
            previousY = y;
            if (!StationPanel.Busy && delta != 0) tilt(delta*120);
        }

        public void Render()
        {
            stage.SetActive(true);
            try { lens.Render(); }
            finally { stage.SetActive(false); }
        }

        void LateUpdate()
        {
            if (!target.IsCreated()) Render();
        }

        void OnDestroy()
        {
            if (stage) Destroy(stage);
            if (target) Destroy(target);
        }
    }
}
