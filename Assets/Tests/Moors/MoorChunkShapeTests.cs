// Play mode checks on the chunk prefabs that the ground is gentle and water and decals sit on it
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hedgewitch.Moors.Tests
{
    public class MoorChunkShapeTests
    {
        private const string DatabasePath = "Assets/Settings/Moors/MoorChunkDatabase.asset";
        private const float MaxSlope = 16.5f;
        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            spawned.ForEach(Object.Destroy);
            spawned.Clear();
        }

        private static IEnumerable<MoorChunk> Prefabs()
        {
#if UNITY_EDITOR
            ChunkDatabase database = UnityEditor.AssetDatabase.LoadAssetAtPath<ChunkDatabase>(DatabasePath);
            return database.Chunks.Select(e => e.prefab);
#else
            return Enumerable.Empty<MoorChunk>();
#endif
        }

        [Test]
        public void EveryChunksGroundIsGentleEnoughToWalk()
        {
            foreach (MoorChunk chunk in Prefabs())
            {
                Mesh mesh = chunk.transform.Find("Ground").GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices;
                int[] triangles = mesh.triangles;
                float steepest = 0f;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]];
                    Vector3 normal = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a);
                    steepest = Mathf.Max(steepest, Vector3.Angle(normal, Vector3.up));
                }

                Assert.Less(steepest, MaxSlope, $"{chunk.name} has a {steepest:F1} degree slope");
            }
        }

        [UnityTest]
        public IEnumerator WaterAndGroundDecalsSitOnTheGround()
        {
            int index = 0;
            foreach (MoorChunk prefab in Prefabs())
            {
                MoorChunk chunk = Object.Instantiate(prefab, new Vector3(1000f + index++ * 100f, 0f, 0f), Quaternion.identity);
                spawned.Add(chunk.gameObject);
            }

            Physics.SyncTransforms();
            yield return null;

            int checkedSurfaces = 0;
            foreach (GameObject chunk in spawned)
            {
                foreach (MeshFilter filter in chunk.GetComponentsInChildren<MeshFilter>())
                {
                    bool water = filter.name.EndsWith("Water");
                    bool decal = filter.name == "Peat" || filter.name == "Track";
                    if (!water && !decal)
                    {
                        continue;
                    }

                    checkedSurfaces++;
                    Mesh mesh = filter.sharedMesh;
                    Vector3[] vertices = mesh.vertices;
                    IEnumerable<int> toCheck = decal ? Enumerable.Range(0, vertices.Length) : EdgeVertices(mesh);
                    foreach (int i in toCheck)
                    {
                        Vector3 point = filter.transform.TransformPoint(vertices[i]);
                        float ground = GroundUnder(point);
                        if (decal)
                        {
                            Assert.That(point.y - ground, Is.InRange(-0.01f, 0.12f), $"{chunk.name} {filter.name} floats or sinks at {point}");
                        }
                        else
                        {
                            // The rim of a water sheet must tuck under the bank so it never hangs in the air
                            Assert.GreaterOrEqual(ground, point.y - 0.03f, $"{chunk.name} {filter.name} edge hangs over the ground at {point}");
                        }
                    }
                }
            }

            Assert.GreaterOrEqual(checkedSurfaces, 4, "expected stream water, pond water, peat and track surfaces");
        }

        private static float GroundUnder(Vector3 point)
        {
            RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 10f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits.OrderBy(h => h.distance))
            {
                if (hit.collider.name == "Ground")
                {
                    return hit.point.y;
                }
            }

            Assert.Fail($"no ground under {point}");
            return 0f;
        }

        // Vertices on edges used by only one triangle
        private static IEnumerable<int> EdgeVertices(Mesh mesh)
        {
            int[] triangles = mesh.triangles;
            Dictionary<(int, int), int> uses = new Dictionary<(int, int), int>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int a = triangles[t + k];
                    int b = triangles[t + (k + 1) % 3];
                    (int, int) edge = a < b ? (a, b) : (b, a);
                    uses.TryGetValue(edge, out int count);
                    uses[edge] = count + 1;
                }
            }

            return uses.Where(e => e.Value == 1).SelectMany(e => new[] { e.Key.Item1, e.Key.Item2 }).Distinct();
        }
    }
}
