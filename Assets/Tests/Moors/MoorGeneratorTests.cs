// Play mode tests that the moor fills its grid seamlessly with a reachable exit and replays from a seed
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Hedgewitch.Moors.Tests
{
    public class MoorGeneratorTests
    {
        private const string DatabasePath = "Assets/Settings/Moors/MoorChunkDatabase.asset";
        private const string BoundaryPath = "Assets/Prefabs/Moors/MoorBoundary.prefab";
        private readonly List<Object> spawned = new List<Object>();
        private ChunkDatabase database;
        private GameObject boundary;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            database = UnityEditor.AssetDatabase.LoadAssetAtPath<ChunkDatabase>(DatabasePath);
            boundary = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BoundaryPath);
#endif
            Assert.IsNotNull(database, "run Tools > Hedgewitch > Moors > Build Moor Chunks");
            Assert.IsNotNull(boundary);

            GameObject view = new GameObject("Test Camera");
            spawned.Add(view);
            view.AddComponent<Camera>();
            view.AddComponent<AudioListener>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in spawned)
            {
                if (item != null)
                {
                    Object.Destroy(item);
                }
            }

            spawned.Clear();
        }

        private MoorGenerator MakeGenerator(int seed, Transform start = null, Transform[] scatter = null)
        {
            GameObject host = new GameObject("Test Moor");
            host.SetActive(false);
            spawned.Add(host);
            MoorGenerator generator = host.AddComponent<MoorGenerator>();
#if UNITY_EDITOR
            generator.EditorConfigure(database, boundary, 5, 5, 40f, false);
            generator.EditorSetMarkers(start, scatter ?? new Transform[0]);
#endif
            host.SetActive(true);
            generator.Generate(seed);
            return generator;
        }

        private static IEnumerable<MoorChunk> AllChunks(MoorGenerator generator)
        {
            for (int y = 0; y < generator.Depth; y++)
            {
                for (int x = 0; x < generator.Width; x++)
                {
                    yield return generator.ChunkAt(new Vector2Int(x, y));
                }
            }
        }

        private static float GroundHeight(Vector3 point)
        {
            RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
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

        [Test]
        public void TheDatabaseHasEightChunksWithOneStartAndOneEnd()
        {
            Assert.AreEqual(8, database.Chunks.Count);
            MoorChunk[] chunks = database.Chunks.Select(e => e.prefab).ToArray();
            Assert.AreEqual(1, chunks.Count(c => c.Role == ChunkRole.Start));
            Assert.AreEqual(1, chunks.Count(c => c.Role == ChunkRole.End));
            Assert.AreEqual(6, chunks.Count(c => c.Role == ChunkRole.Moor));
            Assert.IsNotNull(chunks.First(c => c.Role == ChunkRole.Start).PlayerSpawn, "the start chunk needs a PlayerSpawn");
            Assert.IsNotNull(chunks.First(c => c.Role == ChunkRole.End).Exit, "the end chunk needs a MoorExit");
            Assert.IsTrue(chunks.All(c => Mathf.Approximately(c.Size, 40f)), "every chunk must be 40 m");
        }

        [UnityTest]
        public IEnumerator FillsTheWholeGridWithOneStartAndAFarExit()
        {
            MoorGenerator generator = MakeGenerator(1234);
            yield return null;

            MoorChunk[] chunks = AllChunks(generator).ToArray();
            Assert.AreEqual(25, chunks.Length);
            Assert.IsTrue(chunks.All(c => c != null), "every cell should hold a chunk");
            Assert.AreEqual(1, chunks.Count(c => c.Role == ChunkRole.Start));
            Assert.AreEqual(1, chunks.Count(c => c.Role == ChunkRole.End));
            Assert.GreaterOrEqual(MoorGenerator.GridDistance(generator.StartCell, generator.EndCell), 3, "the exit should be at least 3 chunks from the start");

            // Each chunk sits exactly on its own cell 40 m from its neighbours
            foreach (MoorChunk chunk in chunks)
            {
                Assert.Less(Vector3.Distance(chunk.transform.position, generator.CellCentre(chunk.Cell)), 0.001f);
            }

            Assert.AreEqual(40f, Vector3.Distance(generator.CellCentre(new Vector2Int(0, 0)), generator.CellCentre(new Vector2Int(1, 0))), 0.001f);
        }

        [UnityTest]
        public IEnumerator NeighboursMeetAtTheSameHeightAlongEverySeam()
        {
            MoorGenerator generator = MakeGenerator(42);
            yield return null;

            float half = generator.Width * 20f;
            float worst = 0f;
            for (int seam = 1; seam < generator.Width; seam++)
            {
                float line = -half + seam * 40f;
                for (float along = -half + 1f; along < half; along += 2f)
                {
                    foreach (Vector3 point in new[]
                             {
                                 new Vector3(line - 0.5f, 0f, along), new Vector3(line + 0.5f, 0f, along),
                                 new Vector3(along, 0f, line - 0.5f), new Vector3(along, 0f, line + 0.5f)
                             })
                    {
                        worst = Mathf.Max(worst, Mathf.Abs(GroundHeight(point)));
                    }
                }
            }

            Assert.Less(worst, 0.02f, "ground either side of every seam should sit flat at height zero");
        }

        [UnityTest]
        public IEnumerator TheSameSeedBuildsTheSameMoor()
        {
            MoorGenerator first = MakeGenerator(777);
            string[] layout = AllChunks(first).Select(c => $"{c.SourceName}/{c.QuarterTurns}").ToArray();
            Vector2Int start = first.StartCell;
            first.Clear();
            yield return null;

            MoorGenerator again = MakeGenerator(777);
            CollectionAssert.AreEqual(layout, AllChunks(again).Select(c => $"{c.SourceName}/{c.QuarterTurns}").ToArray());
            Assert.AreEqual(start, again.StartCell);
            again.Clear();
            yield return null;

            MoorGenerator other = MakeGenerator(778);
            CollectionAssert.AreNotEqual(layout, AllChunks(other).Select(c => $"{c.SourceName}/{c.QuarterTurns}").ToArray(), "a different seed should change the moor");
        }

        [UnityTest]
        public IEnumerator TheExitCanBeWalkedToFromTheStart()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                MoorGenerator generator = MakeGenerator(seed * 101);
                yield return null;

                Vector3 spawn = generator.StartChunk.PlayerSpawn.position;
                Vector3 exit = generator.EndChunk.Exit.transform.position;
                Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit from, 3f, NavMesh.AllAreas), "spawn should be on the navmesh");
                Assert.IsTrue(NavMesh.SamplePosition(exit, out NavMeshHit to, 3f, NavMesh.AllAreas), "exit should be on the navmesh");

                NavMeshPath path = new NavMeshPath();
                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"seed {seed * 101}: no walkable route from start to exit");

                generator.Clear();
                Object.Destroy(generator.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PlayerAndMarkersMoveOntoTheLayout()
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(player);
            player.tag = "Player";
            player.AddComponent<Rigidbody>().isKinematic = true;
            player.transform.position = new Vector3(500f, 0f, 500f);

            Transform start = new GameObject("Start Marker").transform;
            spawned.Add(start.gameObject);
            Transform[] scatter = Enumerable.Range(0, 6).Select(i => new GameObject($"Scatter {i}").transform).ToArray();
            spawned.AddRange(scatter.Select(t => (Object)t.gameObject));

            MoorGenerator generator = MakeGenerator(9, start, scatter);
            yield return null;

            Vector3 spawn = generator.StartChunk.PlayerSpawn.position;
            Assert.Less(Vector3.Distance(player.transform.position, spawn), 0.01f, "the player should stand at the start");
            Assert.Less(Vector3.Distance(start.position, spawn), 0.01f, "the respawn marker should follow");

            Vector3 startCentre = generator.CellCentre(generator.StartCell);
            HashSet<Vector3> cells = new HashSet<Vector3>();
            foreach (Transform point in scatter)
            {
                Vector3 flat = new Vector3(point.position.x, 0f, point.position.z);
                Assert.Greater(Vector3.Distance(flat, startCentre), 1f, "scatter points stay off the start chunk");
                cells.Add(flat);
            }

            Assert.AreEqual(scatter.Length, cells.Count, "each scatter point gets its own chunk");
        }

        [UnityTest]
        public IEnumerator BanksStopThePlayerLeavingAnyEdge()
        {
            MoorGenerator generator = MakeGenerator(5);
            yield return null;

            float edge = generator.Width * 20f - 2f;
            Vector3[] samples = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (Vector3 outward in samples)
            {
                for (float along = -edge; along <= edge; along += 8f)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, outward);
                    Vector3 from = outward * edge + side * along + Vector3.up * 1.5f;
                    Assert.IsTrue(Physics.Raycast(from, outward, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore), $"gap in the boundary at {from} heading {outward}");
                    StringAssert.StartsWith("Bank", hit.collider.name, $"something other than a bank stopped the ray at {from}");
                }

                // Corners too
                Vector3 corner = outward * edge + Vector3.Cross(Vector3.up, outward) * edge + Vector3.up * 1.5f;
                Assert.IsTrue(Physics.Raycast(corner, (outward + Vector3.Cross(Vector3.up, outward)).normalized, 14f, ~0, QueryTriggerInteraction.Ignore), $"gap at the corner near {corner}");
            }
        }
    }
}
