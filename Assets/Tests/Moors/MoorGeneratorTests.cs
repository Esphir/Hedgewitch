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
        private const string MountainsPath = "Assets/Settings/Moors/MoorMountains.asset";
        private const string MountainPrefabPath = "Assets/Prefabs/Moors/MoorMountains.prefab";
        private readonly List<Object> spawned = new List<Object>();
        private ChunkDatabase database;
        private MountainProfile mountains;
        private MoorMountainRing mountainPrefab;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            database = UnityEditor.AssetDatabase.LoadAssetAtPath<ChunkDatabase>(DatabasePath);
            mountains = UnityEditor.AssetDatabase.LoadAssetAtPath<MountainProfile>(MountainsPath);
            mountainPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<MoorMountainRing>(MountainPrefabPath);
#endif
            Assert.IsNotNull(database, "run MoorChunkBuilder.Build");
            Assert.IsNotNull(mountains);
            Assert.IsNotNull(mountainPrefab, "run MoorMountainBaker.Bake");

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

        private MoorGenerator MakeGenerator(int seed, Transform start = null, Transform[] scatter = null, bool usePrefab = true)
        {
            GameObject host = new GameObject("Test Moor");
            host.SetActive(false);
            spawned.Add(host);
            MoorGenerator generator = host.AddComponent<MoorGenerator>();
#if UNITY_EDITOR
            generator.EditorConfigure(database, mountains, 5, 5, 40f, false);
            generator.EditorSetMountainPrefab(usePrefab ? mountainPrefab : null);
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
        public IEnumerator MountainsHideUnderTheMoorAndRiseFromItsEdgeWithNoGap()
        {
            MoorGenerator generator = MakeGenerator(31);
            yield return null;

            Assert.IsNotNull(generator.Mountains, "the generator should raise terrain mountains");
            Assert.IsNotNull(generator.Mountains.GetComponentInParent<MoorMountainRing>(), "the mountains should come from the baked prefab");
            AssertMountainsMeetTheMoor(generator.Mountains, generator.Width * 20f, Vector3.zero);
        }

        [UnityTest]
        public IEnumerator WithoutAPrefabTheMountainsAreBuiltFromTheProfile()
        {
            MoorGenerator generator = MakeGenerator(31, usePrefab: false);
            yield return null;

            Assert.IsNotNull(generator.Mountains, "the profile should still raise mountains");
            Assert.IsNull(generator.Mountains.GetComponentInParent<MoorMountainRing>());
            AssertMountainsMeetTheMoor(generator.Mountains, generator.Width * 20f, Vector3.zero);
        }

        [UnityTest]
        public IEnumerator EveryQuarterTurnOfTheMountainPrefabStillMeetsTheMoor()
        {
            float half = mountainPrefab.MoorSize.x * 0.5f;
            float[] before = mountainPrefab.Terrain.terrainData.GetHeights(0, 0, 8, 8).Cast<float>().ToArray();
            Terrain unturned = null;
            Vector3 unturnedCentre = Vector3.zero;
            for (int turns = 0; turns < 4; turns++)
            {
                GameObject parent = new GameObject($"Turn {turns}");
                spawned.Add(parent);
                Vector3 centre = new Vector3(turns * 1000f, 0f, 0f);
                parent.transform.position = centre;
                MoorMountainRing ring = mountainPrefab.Place(parent.transform, centre, turns, out TerrainData copy);
                if (copy != null)
                {
                    spawned.Add(copy);
                }

                Assert.AreEqual(turns != 0, copy != null, "only turned mountains need their own copy of the terrain data");
                yield return null;

                Terrain terrain = ring.Terrain;
                AssertMountainsMeetTheMoor(terrain, half, centre);
                if (turns == 0)
                {
                    unturned = terrain;
                    unturnedCentre = centre;
                    continue;
                }

                // A point at x z on the prefab ends up at minus z x after each quarter turn
                for (float a = -180f; a <= 180f; a += 30f)
                {
                    Vector3 local = new Vector3(a, 0f, half + 40f);
                    Vector3 moved = local;
                    for (int t = 0; t < turns; t++)
                    {
                        moved = new Vector3(-moved.z, 0f, moved.x);
                    }

                    float original = unturned.SampleHeight(unturnedCentre + local);
                    float turned = terrain.SampleHeight(centre + moved);
                    Assert.AreEqual(original, turned, 0.05f, $"turn {turns} did not carry the height at {local} to {moved}");
                }
            }

            CollectionAssert.AreEqual(before, mountainPrefab.Terrain.terrainData.GetHeights(0, 0, 8, 8).Cast<float>().ToArray(), "placing the prefab must never change its own terrain data");
        }

        private static void AssertMountainsMeetTheMoor(Terrain terrain, float half, Vector3 centre)
        {
            float Height(Vector3 local) => terrain.SampleHeight(centre + local) + terrain.transform.position.y - centre.y;
            Assert.Less(Height(Vector3.zero), -3f, "terrain must sit well below the moor so it never shows through hollows");

            float worstGap = 0f;
            for (float along = -half + 2f; along < half; along += 4f)
            {
                foreach (Vector3 edge in new[] { new Vector3(half, 0f, along), new Vector3(-half, 0f, along), new Vector3(along, 0f, half), new Vector3(along, 0f, -half) })
                {
                    worstGap = Mathf.Max(worstGap, Mathf.Abs(Height(edge)));
                }
            }

            Assert.Less(worstGap, 0.05f, "the terrain should meet the moor edge at height zero all the way round");

            // Just outside the edge the ground is solid and only slightly raised
            Vector3 outside = centre + new Vector3(half + 0.3f, 0f, 3f);
            Assert.IsTrue(Physics.Raycast(outside + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore), "hole just outside the moor edge");
            Assert.Less(hit.point.y - centre.y, 1f);

            float peak = 0f;
            for (float d = 20f; d < 120f; d += 5f)
            {
                peak = Mathf.Max(peak, Height(new Vector3(half + d, 0f, 0f)));
                peak = Mathf.Max(peak, Height(new Vector3(0f, 0f, -half - d)));
            }

            Assert.Greater(peak, 25f, "there should be real mountains beyond the moor");
        }

        [UnityTest]
        public IEnumerator WallsStopThePlayerLeavingAnyEdge()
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
                    StringAssert.StartsWith("Moor Wall", hit.collider.name, $"something other than a boundary wall stopped the ray at {from}");
                }

                // Corners too
                Vector3 corner = outward * edge + Vector3.Cross(Vector3.up, outward) * edge + Vector3.up * 1.5f;
                Assert.IsTrue(Physics.Raycast(corner, (outward + Vector3.Cross(Vector3.up, outward)).normalized, 14f, ~0, QueryTriggerInteraction.Ignore), $"gap at the corner near {corner}");
            }
        }

        private MoorGenerator SmallMistMoor(bool flat)
        {
            GameObject host = new GameObject("Test Moor");
            host.SetActive(false);
            spawned.Add(host);
            MoorGenerator generator = host.AddComponent<MoorGenerator>();
#if UNITY_EDITOR
            generator.EditorConfigure(database, null, 2, 2, 40f, false);
            generator.EditorSetExitChunk(false, 1);
            generator.EditorSetFlatGround(flat);
#endif
            host.SetActive(true);
            return generator;
        }

        [Test]
        public void A_small_moor_without_an_exit_chunk_never_uses_the_end_chunk()
        {
            MoorGenerator generator = SmallMistMoor(false);
            for (int seed = 0; seed < 40; seed++)
            {
                generator.Generate(seed);
                Assert.IsNotNull(generator.StartChunk);
                Assert.IsNull(generator.EndChunk, "no exit chunk is placed");
                Assert.IsNull(generator.Mountains, "no mountains without a mountain profile");
                for (int y = 0; y < 2; y++)
                {
                    for (int x = 0; x < 2; x++)
                    {
                        MoorChunk chunk = generator.ChunkAt(new Vector2Int(x, y));
                        Assert.IsNotNull(chunk, "every cell is filled");
                        Assert.AreNotEqual(ChunkRole.End, chunk.Role, $"seed {seed} used the stone circle end chunk");
                    }
                }
            }
        }

        [Test]
        public void The_invisible_walls_never_catch_the_cursor()
        {
            MoorGenerator generator = SmallMistMoor(true);
            generator.Generate(1);
            Physics.SyncTransforms();
            int aimMask = ~(1 << MoorGenerator.WallLayer);
            foreach (string side in new[] { "North", "South", "East", "West" })
            {
                Transform wall = generator.GeneratedRoot.GetComponentsInChildren<Transform>().First(t => t.name == $"Moor Wall {side}");
                Assert.AreEqual(MoorGenerator.WallLayer, wall.gameObject.layer, $"the {side} wall should sit on Ignore Raycast");
            }

            // A camera ray from outside the moor at the isometric angle, aimed at the ground 3 m inside the south edge
            Vector3 target = generator.Centre + new Vector3(0f, 0f, -generator.Size.y * 0.5f + 3f);
            Vector3 from = target + new Vector3(0f, 20f, -20f);
            Assert.IsTrue(Physics.Raycast(from, (target - from).normalized, out RaycastHit hit, 100f, aimMask, QueryTriggerInteraction.Ignore));
            Assert.AreNotEqual(MoorGenerator.WallLayer, hit.collider.gameObject.layer, "the cursor ray should pass the wall");
            Assert.Greater(hit.point.z, generator.Centre.z - generator.Size.y * 0.5f, "the cursor ray should land inside the moor, in the mist");
        }

        [Test]
        public void Flat_ground_levels_every_chunk_and_settles_its_dressing()
        {
            MoorGenerator generator = SmallMistMoor(true);
            for (int seed = 0; seed < 12; seed++)
            {
                generator.Generate(seed);
                foreach (MoorGround ground in generator.GeneratedRoot.GetComponentsInChildren<MoorGround>())
                {
                    Assert.IsTrue(ground.IsFlattened);
                    Assert.AreEqual(0f, ground.MeshHeight(5f, 7f), 1e-4f, "the height lookup should match the flat ground");
                    Transform floor = ground.transform.Find(MoorGround.GroundName);
                    Bounds bounds = floor.GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.AreEqual(0f, bounds.size.y, 1e-4f, $"{ground.name} still has hills or hollows");
                    Assert.AreEqual(bounds, floor.GetComponent<MeshCollider>().sharedMesh.bounds, "the collider should be the flat ground too");

                    foreach (Renderer renderer in ground.GetComponentsInChildren<Renderer>())
                    {
                        if (renderer.transform.IsChildOf(floor))
                        {
                            continue;
                        }

                        Assert.IsFalse(renderer.name.Contains("Water"), $"{ground.name} kept water with no hollow to hold it");
                        Assert.Greater(renderer.bounds.max.y, ground.transform.position.y + 0.01f, $"{renderer.name} in {ground.name} is buried in the flat ground");
                    }

                    // Each group of dressing such as a tor or a cottage still stands on the ground
                    Transform dressing = ground.transform.Find("Dressing");
                    foreach (Transform group in dressing != null ? dressing.Cast<Transform>() : Enumerable.Empty<Transform>())
                    {
                        float lowest = float.MaxValue;
                        foreach (Renderer renderer in group.GetComponentsInChildren<Renderer>())
                        {
                            lowest = Mathf.Min(lowest, renderer.bounds.min.y);
                        }

                        if (lowest < float.MaxValue)
                        {
                            Assert.Less(lowest, ground.transform.position.y + 1f, $"{group.name} in {ground.name} floats above the flat ground");
                        }
                    }
                }
            }
        }

        [Test]
        public void Later_moors_leave_out_the_cottage()
        {
            try
            {
                MoorGenerator.LaterMoor = false;
                MoorGenerator first = MakeGenerator(7);
                Assert.IsNotNull(FindPiece(first.StartChunk.transform, "Cottage"), "the first moor keeps the cottage");

                MoorGenerator.LaterMoor = true;
                MoorGenerator later = MakeGenerator(7);
                Transform cottage = FindPiece(later.StartChunk.transform, "Cottage");
                Assert.IsTrue(cottage == null || !cottage.gameObject.activeInHierarchy, "later moors leave the cottage out");
                Assert.IsNotNull(later.StartChunk.PlayerSpawn, "the witch still has somewhere to arrive");
            }
            finally
            {
                MoorGenerator.LaterMoor = false;
            }
        }

        private static Transform FindPiece(Transform root, string pieceName)
        {
            foreach (Transform piece in root.GetComponentsInChildren<Transform>(true))
            {
                if (piece.name == pieceName)
                {
                    return piece;
                }
            }

            return null;
        }
    }
}
