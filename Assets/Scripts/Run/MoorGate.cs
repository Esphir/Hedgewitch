// Placeholder stone gate to the next moor showing the reward waiting there and opening once the moor is cleared
using System;
using UnityEngine;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class MoorGate : MonoBehaviour
    {
        private const string PlayerTag = "Player";
        private static readonly Color LockedColor = new Color(0.12f, 0.1f, 0.14f);
        private static readonly Color ClosedColor = new Color(0.05f, 0.05f, 0.05f);

        private Renderer portal;
        private Transform marker;
        private Light glow;
        private Color color;

        public int Kind { get; private set; }

        public bool IsOpen { get; private set; }

        public bool IsClosed { get; private set; }

        public event Action<MoorGate> Chosen;

        // Stands on the ground point with the portal facing along forward
        public static MoorGate Create(Vector3 groundPoint, Quaternion facing, int kind, string kindName, Color color)
        {
            GameObject host = new GameObject($"Gate ({kindName})");
            host.transform.SetPositionAndRotation(groundPoint, facing);

            Material stone = RunVisuals.Solid(new Color(0.42f, 0.41f, 0.4f));
            RunVisuals.Block(PrimitiveType.Cube, "Post L", host.transform, new Vector3(-1.6f, 1.8f, 0f), new Vector3(0.6f, 3.6f, 0.7f), stone, true);
            RunVisuals.Block(PrimitiveType.Cube, "Post R", host.transform, new Vector3(1.6f, 1.8f, 0f), new Vector3(0.6f, 3.6f, 0.7f), stone, true);
            RunVisuals.Block(PrimitiveType.Cube, "Lintel", host.transform, new Vector3(0f, 3.85f, 0f), new Vector3(4.2f, 0.5f, 0.8f), stone, true);

            MoorGate gate = host.AddComponent<MoorGate>();
            gate.Kind = kind;
            gate.color = color;
            gate.portal = RunVisuals.Block(PrimitiveType.Cube, "Portal", host.transform, new Vector3(0f, 1.8f, 0f), new Vector3(2.6f, 3.4f, 0.1f), RunVisuals.Solid(LockedColor), false).GetComponent<Renderer>();

            GameObject diamond = RunVisuals.Block(PrimitiveType.Cube, "Reward Marker", host.transform, new Vector3(0f, 5f, 0f), Vector3.one * 0.6f, RunVisuals.Solid(color, 0.6f), false);
            diamond.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            gate.marker = diamond.transform;
            RunVisuals.Label(kindName, host.transform, new Vector3(0f, 6f, 0f), color);

            gate.glow = gate.portal.gameObject.AddComponent<Light>();
            gate.glow.color = color;
            gate.glow.range = 6f;
            gate.glow.intensity = 2.5f;
            gate.glow.enabled = false;

            BoxCollider way = host.AddComponent<BoxCollider>();
            way.isTrigger = true;
            way.center = new Vector3(0f, 1.8f, 0f);
            way.size = new Vector3(2.6f, 3.4f, 1.6f);
            return gate;
        }

        public void Open()
        {
            if (IsClosed)
            {
                return;
            }

            IsOpen = true;
            portal.material.SetColor("_BaseColor", color);
            portal.material.EnableKeyword("_EMISSION");
            portal.material.SetColor("_EmissionColor", color * 0.5f);
            glow.enabled = true;
        }

        // Shut for good once another gate was taken
        public void Close()
        {
            IsOpen = false;
            IsClosed = true;
            portal.material.SetColor("_BaseColor", ClosedColor);
            portal.material.SetColor("_EmissionColor", Color.black);
            glow.enabled = false;
        }

        private void Update()
        {
            if (marker != null)
            {
                marker.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsOpen && !IsClosed && RunVisuals.IsPlayer(other, PlayerTag))
            {
                Chosen?.Invoke(this);
            }
        }
    }
}
