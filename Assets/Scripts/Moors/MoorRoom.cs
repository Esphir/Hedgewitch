// Handmade room on the moor with its own floor, mist margin and markers for where the witch arrives, enemies spawn, the reward sits and the paths lead out
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace Hedgewitch.Moors
{
    [DisallowMultipleComponent]
    public class MoorRoom : MonoBehaviour
    {
        // Which enemies a spawn marker is for
        public enum SpawnKind
        {
            Any,
            Heavy,
            Ranged,
            Swarm
        }

        [System.Serializable]
        public class SpawnMarker
        {
            public SpawnKind kind = SpawnKind.Any;
            public Transform point;
        }

        [Header("Size")]
        [Tooltip("Width and depth of the open floor in metres before the room is turned.")]
        [SerializeField] private Vector2 floorSize = new Vector2(30f, 25f);

        [Tooltip("Metres past the floor's edge where the mist is thickest.")]
        [Min(0f)] [SerializeField] private float mistMargin = 2.5f;

        [Tooltip("Metres the mist reaches in from its thickest edge.")]
        [Min(0.5f)] [SerializeField] private float mistDepth = 4.5f;

        [Header("Markers")]
        [Tooltip("Edge the witch walks in from before the room is turned.")]
        [SerializeField] private MoorMistBorder.Side entrySide = MoorMistBorder.Side.South;

        [Tooltip("Where the witch walks in out of the mist.")]
        [SerializeField] private Transform entry;

        [Tooltip("Her starting spot and facing, also where she comes back after a fall.")]
        [SerializeField] private Transform start;

        [Tooltip("Where the reward appears once the room is cleared.")]
        [SerializeField] private Transform reward;

        [Tooltip("Doors through the mist to the next level.")]
        [SerializeField] private List<Transform> exits = new List<Transform>();

        [SerializeField] private List<SpawnMarker> spawns = new List<SpawnMarker>();

        [Tooltip("Metres the witch walks from the entry before the first wave comes.")]
        [Min(0f)] [SerializeField] private float startDistance = 4f;

        private NavMeshSurface surface;

        public Vector2 FloorSize => floorSize;

        public float MistDepth => mistDepth;

        public MoorMistBorder.Side EntrySide => entrySide;

        public Transform Entry => entry;

        public Transform Start => start;

        public Transform Reward => reward;

        public IReadOnlyList<Transform> Exits => exits;

        public IReadOnlyList<SpawnMarker> Spawns => spawns;

        public float StartDistance => startDistance;

        // Mist area in world axes once the room is turned, wide enough that the floor sits inside the thick edge
        public Vector2 MistArea
        {
            get
            {
                Vector2 area = floorSize + Vector2.one * (mistMargin * 2f);
                return QuarterTurns % 2 == 1 ? new Vector2(area.y, area.x) : area;
            }
        }

        public int QuarterTurns => Mathf.RoundToInt(transform.eulerAngles.y / 90f) % 4;

        // Quarter turns that bring the entry edge round to face the given side
        public static int TurnsToFace(MoorMistBorder.Side entrySide, MoorMistBorder.Side wanted)
        {
            return (((int)wanted - (int)entrySide) % 4 + 4) % 4;
        }

#if UNITY_EDITOR
        public void EditorConfigure(Vector2 floor, float margin, float depth, Transform entryPoint, Transform startPoint, Transform rewardPoint, List<Transform> doors, List<SpawnMarker> spawnPoints)
        {
            floorSize = floor;
            mistMargin = margin;
            mistDepth = depth;
            entry = entryPoint;
            start = startPoint;
            reward = rewardPoint;
            exits = doors;
            spawns = spawnPoints;
        }
#endif

        // Spawn markers for a kind, falling back to every marker when the room has none of that kind
        public void SpawnPoints(SpawnKind kind, List<Transform> found)
        {
            found.Clear();
            foreach (SpawnMarker marker in spawns)
            {
                if (marker.point != null && (kind == SpawnKind.Any || marker.kind == kind))
                {
                    found.Add(marker.point);
                }
            }

            if (found.Count == 0 && kind != SpawnKind.Any)
            {
                SpawnPoints(SpawnKind.Any, found);
            }
        }

        public void BakeNavMesh()
        {
            if (surface == null)
            {
                surface = GetComponent<NavMeshSurface>();
                if (surface == null)
                {
                    surface = gameObject.AddComponent<NavMeshSurface>();
                }
            }

            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

            // Ignore Raycast holds the walls and ground triggers which must not shape paths
            surface.layerMask = ~(1 << MoorGenerator.WallLayer);
            surface.BuildNavMesh();
        }

        private void OnDestroy()
        {
            if (surface != null)
            {
                surface.RemoveData();
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 0.9f, 0.5f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(floorSize.x, 0.1f, floorSize.y));
            Gizmos.color = new Color(0.7f, 0.75f, 0.85f, 0.4f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(floorSize.x + mistMargin * 2f, 0.1f, floorSize.y + mistMargin * 2f));
            Gizmos.matrix = Matrix4x4.identity;
            DrawMarker(entry, Color.green, 0.6f);
            DrawMarker(start, new Color(0.3f, 0.9f, 0.5f), 0.4f);
            DrawMarker(reward, new Color(1f, 0.85f, 0.2f), 0.5f);
            foreach (Transform exit in exits)
            {
                DrawMarker(exit, new Color(1f, 0.95f, 0.4f), 0.8f);
            }

            foreach (SpawnMarker marker in spawns)
            {
                Color color = marker.kind == SpawnKind.Heavy ? new Color(1f, 0.6f, 0.1f)
                    : marker.kind == SpawnKind.Ranged ? new Color(0.9f, 0.25f, 0.25f)
                    : marker.kind == SpawnKind.Swarm ? new Color(0.3f, 0.5f, 1f)
                    : Color.white;
                DrawMarker(marker.point, color, 0.5f);
            }
        }

        private static void DrawMarker(Transform marker, Color color, float radius)
        {
            if (marker == null)
            {
                return;
            }

            Gizmos.color = color;
            Gizmos.DrawWireSphere(marker.position + Vector3.up * 0.1f, radius);
            Gizmos.DrawLine(marker.position + Vector3.up * 0.1f, marker.position + Vector3.up * 0.1f + marker.forward * radius * 1.8f);
        }
    }
}
