// The hills hollows streams water and peat that shape one moor chunk while its edges always stay flat
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Moors
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MoorChunk))]
    public class MoorGround : MonoBehaviour
    {
        // Ground squares along each side of the chunk
        public const int Cells = 40;

        // Height over spread for hills and depth over width for streams so slopes stay gentle
        public const float MaxSteepness = 0.3f;

        // Steepest ground the isometric player walks up comfortably
        public const float MaxSlopeDegrees = 15f;

        // Metres inside the edge strip over which the ground eases from flat into the shapes
        public const float Blend = 10f;

        // Water and patches sit this far above the ground so they never flicker into it
        public const float SurfaceLift = 0.04f;

        public const string GroundName = "Ground";
        public const string SurfacesName = "Ground Surfaces";

        [Serializable]
        public class Hill
        {
            [Tooltip("Where the middle of the hill is, in metres from the chunk centre. Easier to drag in the Scene view.")]
            public Vector2 position;

            [Tooltip("How far the hill spreads out in metres.")]
            [Range(2f, 20f)] public float spread = 6f;

            [Tooltip("Metres up for a hill or down for a hollow. Small hills cannot be very tall, so the slope stays walkable.")]
            [Range(-6f, 6f)] public float height = 1f;
        }

        [Serializable]
        public class Channel
        {
            [Tooltip("Just a name to tell them apart.")]
            public string label = "Stream";

            [Tooltip("Points the stream or sunken path runs through, in metres from the chunk centre.")]
            public List<Vector2> points = new List<Vector2>();

            [Tooltip("How wide the dip is in metres.")]
            [Range(1f, 10f)] public float width = 3.4f;

            [Tooltip("How deep the dip is in metres. Narrow dips cannot be very deep.")]
            [Range(0.1f, 3f)] public float depth = 1f;
        }

        [Serializable]
        public class Pool
        {
            [Tooltip("Names the water object, such as Stream or Pond.")]
            public string label = "Pond";

            [Tooltip("Middle of the area the water may fill, in metres from the chunk centre.")]
            public Vector2 centre;

            [Tooltip("Width and depth of the area the water may fill. Water only shows where the ground dips below the water level.")]
            public Vector2 size = new Vector2(12f, 12f);

            [Tooltip("Height of the water surface. Lower it to shrink the water, raise it to flood more of the hollow.")]
            [Range(-4f, 0f)] public float waterLevel = -0.5f;
        }

        [Serializable]
        public class Patch
        {
            [Tooltip("Middle of the patch, in metres from the chunk centre.")]
            public Vector2 centre;

            [Tooltip("Width and length of the patch in metres.")]
            public Vector2 size = new Vector2(3f, 2f);

            [Tooltip("Turns the patch in degrees.")]
            [Range(0f, 180f)] public float turn;
        }

        [Serializable]
        public class Track
        {
            [Tooltip("Points the track runs through, in metres from the chunk centre.")]
            public List<Vector2> points = new List<Vector2>();

            [Tooltip("How wide the track is in metres.")]
            [Range(0.5f, 5f)] public float width = 1.8f;
        }

        [Tooltip("Rises and dips in the ground. Green handles in the Scene view are hills and blue ones are hollows.")]
        public List<Hill> hills = new List<Hill>();

        [Tooltip("Long dips such as stream beds and sunken paths.")]
        public List<Channel> streamsAndPaths = new List<Channel>();

        [Tooltip("Flat water that fills hollows up to its water level.")]
        public List<Pool> water = new List<Pool>();

        [Tooltip("Dark peat patches laid on the ground.")]
        public List<Patch> peatPatches = new List<Patch>();

        [Tooltip("Worn tracks laid on the ground along a line.")]
        public List<Track> tracks = new List<Track>();

        [Header("Materials")]
        public Material groundMaterial;
        public Material waterMaterial;
        public Material peatMaterial;
        public Material trackMaterial;

        // Every shape is scaled by this so no slope passes the limit, worked out when the ground is rebuilt
        [SerializeField] [HideInInspector] private float slopeScale = 1f;

        private MoorChunk chunk;

        public float SlopeScale => slopeScale;

        public float Size => Chunk != null ? Chunk.Size : 40f;

        public float SeamWidth => Chunk != null ? Chunk.SeamWidth : 4f;

        // Distance from the centre that tall things must stay inside to keep the edge strip clear
        public float SafeHalfSize => Size * 0.5f - SeamWidth - 1f;

        private MoorChunk Chunk => chunk != null ? chunk : chunk = GetComponent<MoorChunk>();

        public static float LimitedHeight(Hill hill)
        {
            float limit = hill.spread * MaxSteepness;
            return Mathf.Clamp(hill.height, -limit, limit);
        }

        public static float LimitedDepth(Channel channel)
        {
            return Mathf.Min(channel.depth, channel.width * MaxSteepness);
        }

        // Ground height at a point given in metres from the chunk centre
        public float Height(float x, float z)
        {
            return RawHeight(x, z) * slopeScale;
        }

        // Height on the actual ground triangles so things laid on top never sink into or float over them
        public float MeshHeight(float x, float z)
        {
            float size = Size;
            float step = size / Cells;
            float gx = Mathf.Clamp((x + size * 0.5f) / step, 0f, Cells - 0.0001f);
            float gz = Mathf.Clamp((z + size * 0.5f) / step, 0f, Cells - 0.0001f);
            int i = Mathf.FloorToInt(gx);
            int j = Mathf.FloorToInt(gz);
            float fx = gx - i;
            float fz = gz - j;
            float x0 = -size * 0.5f + i * step;
            float z0 = -size * 0.5f + j * step;
            float h00 = Height(x0, z0);
            float h01 = Height(x0, z0 + step);
            float h10 = Height(x0 + step, z0);
            float h11 = Height(x0 + step, z0 + step);

            // Same diagonal split as the ground mesh triangles
            return fz >= fx
                ? h00 + fx * (h11 - h01) + fz * (h01 - h00)
                : h00 + fx * (h10 - h00) + fz * (h11 - h10);
        }

        // Shrinks every shape together until no ground triangle is steeper than the limit
        public void FitSlopes()
        {
            float steepest = SteepestRawSlope();
            float allowed = Mathf.Tan(MaxSlopeDegrees * Mathf.Deg2Rad) * 0.99f;
            slopeScale = steepest > allowed ? Mathf.Max(0.2f, allowed / steepest) : 1f;
        }

        private readonly List<Mesh> flatMeshes = new List<Mesh>();

        public bool IsFlattened { get; private set; }

        private void OnDestroy()
        {
            foreach (Mesh mesh in flatMeshes)
            {
                Discard(mesh);
            }
        }

        // Levels this placed chunk and settles what stood on its hills or sat in its hollows onto the flat ground
        public void Flatten()
        {
            if (IsFlattened)
            {
                return;
            }

            Transform root = transform;
            Transform floor = root.Find(GroundName);
            Transform surfaces = root.Find(SurfacesName);
            List<Transform> tops = new List<Transform>();
            foreach (Transform child in root)
            {
                if (child != floor && child != surfaces)
                {
                    tops.Add(child);
                }
            }

            foreach (Transform top in tops)
            {
                Settle(top);
            }

            if (floor != null)
            {
                FlattenMesh(floor, 0f, true);
            }

            if (surfaces != null)
            {
                List<Transform> layers = new List<Transform>();
                foreach (Transform layer in surfaces)
                {
                    layers.Add(layer);
                }

                foreach (Transform layer in layers)
                {
                    Renderer renderer = layer.GetComponent<Renderer>();
                    bool water = layer.name.Contains("Water") || (renderer != null && waterMaterial != null && renderer.sharedMaterial == waterMaterial);
                    if (water)
                    {
                        // No hollows left to hold water
                        layer.gameObject.SetActive(false);
                        Discard(layer.gameObject);
                    }
                    else
                    {
                        FlattenMesh(layer, SurfaceLift, false);
                    }
                }
            }

            slopeScale = 0f;
            IsFlattened = true;
        }

        // Moves each piece by the ground height under it, except things spanning a hollow such as a bridge deck which stay put
        private void Settle(Transform item)
        {
            bool solid = item.GetComponent<Renderer>() != null || item.GetComponent<Collider>() != null;
            if (!solid && item.childCount > 0)
            {
                List<Transform> children = new List<Transform>();
                foreach (Transform child in item)
                {
                    children.Add(child);
                }

                foreach (Transform child in children)
                {
                    Settle(child);
                }

                return;
            }

            Transform root = transform;
            Vector3 middle = item.position;
            float bottom = float.NaN;
            Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                middle = bounds.center;
                bottom = root.InverseTransformPoint(bounds.min).y;
            }

            Vector3 local = root.InverseTransformPoint(middle);
            float height = MeshHeight(local.x, local.z);
            bool resting = float.IsNaN(bottom) || bottom - height < 0.6f;
            if (height > 0f || resting)
            {
                item.position -= root.up * height;
            }
        }

        private void FlattenMesh(Transform part, float level, bool collider)
        {
            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
            {
                return;
            }

            // A copy so the saved mesh the prefab uses is never touched
            Mesh flat = Instantiate(filter.sharedMesh);
            flat.name = filter.sharedMesh.name + " Flat";
            Vector3[] vertices = flat.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i].y = level;
            }

            flat.vertices = vertices;
            flat.RecalculateNormals();
            flat.RecalculateBounds();
            flatMeshes.Add(flat);
            filter.sharedMesh = flat;
            MeshCollider meshCollider = collider ? part.GetComponent<MeshCollider>() : null;
            if (meshCollider != null)
            {
                meshCollider.sharedMesh = null;
                meshCollider.sharedMesh = flat;
            }
        }

        private static void Discard(UnityEngine.Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        // Fades every shape to exactly zero across the edge strip
        public float EdgeFade(float x, float z)
        {
            float toEdge = Size * 0.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float t = Mathf.Clamp01((toEdge - SeamWidth) / Blend);
            return t * t * (3f - 2f * t);
        }

        private float RawHeight(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            float raw = 0f;
            foreach (Hill hill in hills)
            {
                if (hill != null && hill.spread > 0.01f)
                {
                    raw += LimitedHeight(hill) * Mathf.Exp(-(p - hill.position).sqrMagnitude / (hill.spread * hill.spread));
                }
            }

            // Deepest dip wins so overlapping stretches do not double up
            float cut = 0f;
            foreach (Channel channel in streamsAndPaths)
            {
                if (channel == null || channel.points == null || channel.width < 0.01f)
                {
                    continue;
                }

                float depth = LimitedDepth(channel);
                for (int i = 0; i < channel.points.Count - 1; i++)
                {
                    float distance = DistanceToSegment(p, channel.points[i], channel.points[i + 1]);
                    cut = Mathf.Max(cut, depth * Mathf.Exp(-(distance * distance) / (channel.width * channel.width)));
                }
            }

            return (raw - cut) * EdgeFade(x, z);
        }

        // Steepest triangle as a rise over run so it can be rescaled without measuring again
        private float SteepestRawSlope()
        {
            float size = Size;
            float step = size / Cells;
            float steepest = 0f;
            float[,] heights = new float[Cells + 1, Cells + 1];
            for (int j = 0; j <= Cells; j++)
            {
                for (int i = 0; i <= Cells; i++)
                {
                    heights[i, j] = RawHeight(-size * 0.5f + i * step, -size * 0.5f + j * step);
                }
            }

            for (int j = 0; j < Cells; j++)
            {
                for (int i = 0; i < Cells; i++)
                {
                    // Gradient of each triangle in the same split as the mesh
                    float a = heights[i, j];
                    float b = heights[i, j + 1];
                    float c = heights[i + 1, j + 1];
                    float d = heights[i + 1, j];
                    steepest = Mathf.Max(steepest, Gradient(c - b, b - a, step));
                    steepest = Mathf.Max(steepest, Gradient(d - a, c - d, step));
                }
            }

            return steepest;
        }

        private static float Gradient(float dx, float dz, float step)
        {
            return Mathf.Sqrt(dx * dx + dz * dz) / step;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
