using UnityEngine;

namespace UQM.Title
{
    [RequireComponent(typeof(Camera))]
    public sealed class TitleOrbit : MonoBehaviour
    {
        public Transform flagship;
        public Transform habitat;
        public Transform backdrop;

        Camera view;
        Vector3 arrival;
        Vector3 skySize;
        float elapsed;

        void Awake()
        {
            view = GetComponent<Camera>();
            skySize = backdrop.localScale;
            arrival = flagship.position;
        }

        // Also called when rendering the title into a differently sized target.
        public void FitView()
        {
            // Keep the same 20 x 11.25 composition as the menu's expanding canvas.
            float height = Mathf.Max(11.25f, 20f / view.aspect);
            view.orthographicSize = height * .5f;
            float cover = Mathf.Max(1f, Mathf.Max(height / skySize.y, height * view.aspect / skySize.x));
            backdrop.localScale = skySize * cover;
        }

        void LateUpdate()
        {
            FitView();
            // The saved pose is the approach hold point. Ease in along the line
            // to the station, leaving the deck visible above the near rail.
            elapsed += Time.unscaledDeltaTime;
            Vector3 course = (habitat.position - arrival).normalized;
            float distance = 4.5f * Mathf.Exp(-.85f * elapsed) + .60f * Mathf.Exp(-.095f * elapsed);
            flagship.position = arrival - distance * course;
            flagship.rotation = Quaternion.LookRotation(course, Vector3.up - 1.5f * Vector3.forward);
            habitat.Rotate(Vector3.up, 4f * Time.unscaledDeltaTime);
        }
    }
}
