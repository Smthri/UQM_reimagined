using UnityEngine;

namespace UQM.SolarSystem
{
    public sealed class HabitatRotation : MonoBehaviour
    {
        [SerializeField] Transform habitat;

        void Update()
        {
            if (!PauseMenu.Blocked) habitat.Rotate(Vector3.up, 4f * GameplayTime.Delta);
        }
    }
}
