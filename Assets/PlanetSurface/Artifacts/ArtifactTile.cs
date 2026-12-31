using System;
using UQM.AnimatedImages;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    public sealed class ArtifactTile : MonoBehaviour
    {
        [SerializeField] SpriteTrack icon;
        [SerializeField] SetupText label, quantity;
        [SerializeField] MenuButton command;
        string action;

        internal void Initialize(Action<string> use)
        {
            command.GetComponent<Button>().onClick.AddListener(() => use(action));
        }

        internal void Show(string title, ImageSequence image, int count, int pose, string flag)
        {
            label.Text = title;
            quantity.gameObject.SetActive(count > 1 || pose >= 0);
            if (pose >= 0) quantity.Text = $"{pose}/{image.Count-1}";
            else if (count > 1) quantity.Text = "x" + count;

            // The Ultron's frames are repair stages. Disable automatic playback
            // and the track's OnEnable restart while showing a particular stage.
            icon.enabled = pose < 0;
            if (icon.Sequence != image) icon.Play(image);
            if (pose >= 0) icon.Seek(pose / (double)image.FramesPerSecond);

            action = flag;
            bool usable = flag != null;
            var rect = (RectTransform)icon.transform;
            rect.anchoredPosition = new Vector2(0,usable ? 2 : -14);
            rect.sizeDelta = new Vector2(-28,usable ? -82 : -56);
            command.gameObject.SetActive(usable);
            if (!usable) return;
            bool talk = flag == "TALKING_PET", bomb = flag == "UTWIG_BOMB";
            command.name = talk ? "Talk to Pet" : bomb ? "Arm Utwig bomb" : "Fit " + flag;
            command.caption.Text = talk ? Text("Talk","Поговорить") :
                bomb ? Text("Detonate...","Взорвать...") : Text("Fit to Ultron","В Ультрон");
            command.caption.color = bomb ? new Color32(255,134,112,255) : SurfaceView.Beam[1];
        }
    }
}
