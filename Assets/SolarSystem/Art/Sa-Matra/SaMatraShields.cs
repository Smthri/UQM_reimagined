using UQM.Melee;
using UnityEngine;

namespace UQM.SolarSystem
{
    // The same serialized order drives collision positions and saved HP.
    // Generator 1 is at upper left, continuing clockwise around the shell.
    [DisallowMultipleComponent]
    public sealed class SaMatraShields : MonoBehaviour
    {
        [SerializeField] MeshRenderer[] generators;
        [SerializeField] GameObject forceField;

        readonly Vector4[] drives = new Vector4[Fortress.Count];
        MaterialPropertyBlock properties;

        internal Vector2 Socket(int index) => transform.parent.InverseTransformPoint(generators[index].transform.position);
        internal Vector2 Entrance => forceField.transform.position;

        // Only damage changes a renderer's properties. The GPU loops the iris
        // between hits, including on the full-strength orbital model.
        internal void Display(Fortress target, bool flash = true)
        {
            bool first = properties == null;
            properties ??= new MaterialPropertyBlock();
            for (int i = 0; i < generators.Length; ++i)
            {
                int hp = Mathf.Clamp(target.Nodes[i]?.hp ?? Fortress.HitPoints, 0, Fortress.HitPoints);
                float charge = hp / (float)Fortress.HitPoints;
                Vector4 previous = drives[i];
                if (!first && charge == previous.x) continue;

                // lastbat.c cycles ten poses at 24 Hz, slowing every five
                // damage points. Keep the iris angle continuous as speed drops.
                float rate = hp == 0 ? 0 : 2.4f / (1 + (Fortress.HitPoints - hp) / 5);
                float offset = first ? i / (float)generators.Length :
                    Mathf.Repeat(previous.z + Time.time * (previous.y - rate), 1);
                float hit = flash && !first && charge < previous.x ? Time.time : -1;
                drives[i] = new Vector4(charge,rate,offset,hit);
                properties.SetVector("_Drive", drives[i]);
                generators[i].SetPropertyBlock(properties);
            }

            bool closed = target.Generators > 0;
            if (forceField.activeSelf != closed) forceField.SetActive(closed);
        }
    }
}
