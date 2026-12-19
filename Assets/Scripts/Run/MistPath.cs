// Placeholder lantern and way through the mist to the next moor, shown once the moor is cleared and opened once the reward is taken
using System;
using Hedgewitch.Moors;
using UnityEngine;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class MistPath : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        private MoorMistBorder border;
        private GameObject lantern;
        private Renderer lamp;
        private Light glow;
        private Color color;

        public MoorMistBorder.Slot Slot { get; private set; }

        public int Kind { get; private set; }

        public bool IsOpen { get; private set; }

        public bool IsClosed { get; private set; }

        public bool IsShown => lantern != null && lantern.activeSelf;

        public Vector3 LanternPosition => lantern != null ? lantern.transform.position : transform.position;

        public event Action<MistPath> Chosen;

        public static MistPath Create(MoorMistBorder border, MoorMistBorder.Slot slot, float pathWidth, int kind, string kindName, Color color)
        {
            GameObject host = new GameObject($"Path ({kindName})");
            host.transform.SetPositionAndRotation(slot.Centre, Quaternion.LookRotation(slot.Inward));

            MistPath path = host.AddComponent<MistPath>();
            path.border = border;
            path.Slot = slot;
            path.Kind = kind;
            path.color = color;

            // Trigger fills the mist so walking into it takes the path
            BoxCollider way = host.AddComponent<BoxCollider>();
            way.isTrigger = true;
            way.center = new Vector3(0f, 1.5f, border.Depth * 0.5f);
            way.size = new Vector3(pathWidth, 3f, border.Depth + 1f);

            // Lantern a metre inside the mist so it stands off the fighting floor, hidden until the moor is cleared
            Transform lantern = new GameObject("Lantern").transform;
            lantern.SetParent(host.transform, false);
            lantern.localPosition = new Vector3(pathWidth * 0.5f + 0.6f, 0f, Mathf.Max(0.5f, border.Depth - 1f));
            lantern.position = Ground(lantern.position);
            Material wood = RunVisuals.Solid(new Color(0.28f, 0.22f, 0.17f));
            RunVisuals.Block(PrimitiveType.Cylinder, "Post", lantern, Vector3.up * 1.1f, new Vector3(0.18f, 1.1f, 0.18f), wood, true);
            path.lamp = RunVisuals.Block(PrimitiveType.Sphere, "Lamp", lantern, Vector3.up * 2.35f, Vector3.one * 0.45f, RunVisuals.Solid(color * 0.35f), false).GetComponent<Renderer>();
            RunVisuals.Label(kindName, lantern, Vector3.up * 3.2f, color);

            path.glow = path.lamp.gameObject.AddComponent<Light>();
            path.glow.color = color;
            path.glow.range = 6f;
            path.glow.intensity = 2f;
            path.glow.enabled = false;
            path.lantern = lantern.gameObject;
            path.lantern.SetActive(false);
            return path;
        }

        // Lantern comes up out of the mist once the moor is cleared
        public void Reveal()
        {
            if (lantern != null && !IsClosed)
            {
                lantern.SetActive(true);
            }
        }

        public void Open()
        {
            if (IsClosed)
            {
                return;
            }

            Reveal();
            IsOpen = true;
            lamp.material.SetColor("_BaseColor", color);
            lamp.material.EnableKeyword("_EMISSION");
            lamp.material.SetColor("_EmissionColor", color * 0.8f);
            glow.enabled = true;
            border.OpenPath(Slot, color);
        }

        // Shut for good once another path was taken
        public void Close()
        {
            IsOpen = false;
            IsClosed = true;
            glow.enabled = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsOpen && !IsClosed && RunVisuals.IsPlayer(other, PlayerTag))
            {
                Chosen?.Invoke(this);
            }
        }

        private static Vector3 Ground(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : point;
        }
    }
}
