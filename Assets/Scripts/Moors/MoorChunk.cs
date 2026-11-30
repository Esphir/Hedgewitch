// One square piece of moor whose edges sit flat at height zero so any two chunks meet seamlessly
using UnityEngine;

namespace Hedgewitch.Moors
{
    public enum ChunkRole
    {
        // Ordinary open moor
        Moor,

        // Where the player arrives and holds a PlayerSpawn marker
        Start,

        // The way out and holds a MoorExit
        End
    }

    [DisallowMultipleComponent]
    public class MoorChunk : MonoBehaviour
    {
        public const string PlayerSpawnName = "PlayerSpawn";

        [SerializeField] private ChunkRole role = ChunkRole.Moor;

        [Tooltip("Width and depth in metres. Every chunk in a database must share this size.")]
        [Min(1f)] [SerializeField] private float size = 40f;

        [Tooltip("Strip along each edge kept flat at height zero with nothing tall in it, so neighbours join cleanly.")]
        [Min(0f)] [SerializeField] private float seamWidth = 4f;

        [Tooltip("Lets the generator turn this chunk in 90 degree steps for variety.")]
        [SerializeField] private bool allowRotation = true;

        public ChunkRole Role => role;

        public float Size => size;

        public float SeamWidth => seamWidth;

        public bool AllowRotation => allowRotation;

        // Grid cell this chunk was placed in
        public Vector2Int Cell { get; internal set; }

        // Quarter turns clockwise applied when placed
        public int QuarterTurns { get; internal set; }

        // The prefab this was made from so layouts can be compared
        public string SourceName { get; internal set; }

        public Transform PlayerSpawn => transform.Find(PlayerSpawnName);

        public MoorExit Exit => GetComponentInChildren<MoorExit>(true);

#if UNITY_EDITOR
        public void EditorConfigure(ChunkRole chunkRole, float chunkSize, float seam)
        {
            role = chunkRole;
            size = chunkSize;
            seamWidth = seam;
        }
#endif

        private void OnDrawGizmos()
        {
            float half = size * 0.5f;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = role == ChunkRole.Start ? new Color(0.3f, 1f, 0.4f, 0.8f)
                : role == ChunkRole.End ? new Color(1f, 0.8f, 0.2f, 0.8f)
                : new Color(0.6f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(size, 0.05f, size));

            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
            float inner = half - seamWidth;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(inner * 2f, 0.05f, inner * 2f));
        }
    }
}
