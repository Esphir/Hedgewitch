// Edit mode tests for the designer tools that make chunks shape their ground and check their edges
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools.Tests
{
    public class MoorEditingTests
    {
        private const string Prefix = "ZzTestChunk";
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            made.ForEach(Object.DestroyImmediate);
            made.Clear();

            // Take test chunks out of the chunk list and delete their files
            ChunkDatabase database = MoorChunkTools.Database;
            List<ChunkDatabase.Entry> kept = database.Chunks.Where(e => e != null && e.prefab != null && !e.prefab.name.StartsWith(Prefix)).ToList();
            if (kept.Count != database.Chunks.Count)
            {
                database.EditorSetChunks(kept);
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }

            foreach (string folder in new[] { MoorChunkBuilder.ChunkFolder, MoorGroundBuilder.MeshFolder })
            {
                foreach (string guid in AssetDatabase.FindAssets(Prefix, new[] { folder }))
                {
                    AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
                }
            }
        }

        [Test]
        public void ANewChunkHasFlatEdgesAndJoinsTheChunkList()
        {
            string path = MoorChunkTools.CreateChunk(Prefix + "Hills", ChunkRole.Moor, MoorChunkTools.StartingGround.GentleHills, null, 2f, 3);
            MoorChunk chunk = AssetDatabase.LoadAssetAtPath<MoorChunk>(path);
            Assert.IsNotNull(chunk, "the chunk prefab should exist");

            MoorGround ground = chunk.GetComponent<MoorGround>();
            Assert.IsNotNull(ground);
            Assert.IsNotEmpty(ground.hills, "gentle hills should start with some hills");

            Mesh mesh = chunk.transform.Find(MoorGround.GroundName).GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual($"{MoorGroundBuilder.MeshFolder}/{Prefix}Hills{MoorGround.GroundName}.asset", AssetDatabase.GetAssetPath(mesh), "the ground mesh is saved under the chunk's own name");
            AssertEdgesFlat(mesh, chunk.Size);
            Assert.Greater(mesh.vertices.Max(v => Mathf.Abs(v.y)), 0.2f, "the hills should show in the ground");
            Assert.IsNotNull(chunk.transform.Find(MoorGround.GroundName).GetComponent<MeshCollider>(), "the ground must be walkable");

            ChunkDatabase.Entry entry = MoorChunkTools.EntryFor(MoorChunkTools.Database, chunk);
            Assert.IsNotNull(entry, "a new chunk should join the chunk list");
            Assert.AreEqual(2f, entry.weight);
            Assert.AreEqual(3, entry.maxPerLevel);
        }

        [Test]
        public void StartAndEndChunksGetTheirMarkers()
        {
            MoorChunk start = AssetDatabase.LoadAssetAtPath<MoorChunk>(MoorChunkTools.CreateChunk(Prefix + "Start", ChunkRole.Start, MoorChunkTools.StartingGround.Flat, null, 1f, 0));
            MoorChunk end = AssetDatabase.LoadAssetAtPath<MoorChunk>(MoorChunkTools.CreateChunk(Prefix + "End", ChunkRole.End, MoorChunkTools.StartingGround.Flat, null, 1f, 0));

            Assert.AreEqual(ChunkRole.Start, start.Role);
            Assert.IsNotNull(start.PlayerSpawn, "a start chunk needs somewhere for the player to appear");
            Assert.IsNull(start.Exit);

            Assert.AreEqual(ChunkRole.End, end.Role);
            Assert.IsNotNull(end.Exit, "an end chunk needs a way out");
            Assert.IsTrue(end.Exit.GetComponent<Collider>().isTrigger);
            Assert.IsNull(end.PlayerSpawn);
        }

        [Test]
        public void ACopiedChunkGetsMeshesOfItsOwn()
        {
            MoorChunk original = AssetDatabase.LoadAssetAtPath<MoorChunk>($"{MoorChunkBuilder.ChunkFolder}/MoorBogPond.prefab");
            Mesh originalGround = original.transform.Find(MoorGround.GroundName).GetComponent<MeshFilter>().sharedMesh;
            string originalWater = AssetDatabase.GetAssetPath(original.GetComponentsInChildren<MeshFilter>().First(f => f.name.EndsWith("Water")).sharedMesh);

            MoorChunk copy = AssetDatabase.LoadAssetAtPath<MoorChunk>(MoorChunkTools.CreateChunk(Prefix + "Bog", ChunkRole.Moor, MoorChunkTools.StartingGround.CopyOfAnotherChunk, original, 1f, 0));
            Assert.IsNotNull(copy.transform.Find("Dressing/Reeds"), "a copy keeps the original's decoration");

            foreach (MeshFilter filter in copy.GetComponentsInChildren<MeshFilter>().Where(f => f.name == MoorGround.GroundName || f.name.EndsWith("Water") || f.name == "Peat"))
            {
                StringAssert.Contains(Prefix + "Bog", AssetDatabase.GetAssetPath(filter.sharedMesh), $"{filter.name} still points at the original chunk's mesh");
            }

            Assert.AreSame(originalGround, original.transform.Find(MoorGround.GroundName).GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(originalWater, AssetDatabase.GetAssetPath(original.GetComponentsInChildren<MeshFilter>().First(f => f.name.EndsWith("Water")).sharedMesh));
        }

        [Test]
        public void HoweverTheHillsArePiledTheGroundStaysWalkableAndFlatAtTheEdges()
        {
            MoorGround ground = MakeGround();
            ground.hills.Add(new MoorGround.Hill { position = new Vector2(0f, 0f), spread = 2f, height = 6f });
            ground.hills.Add(new MoorGround.Hill { position = new Vector2(1f, 1f), spread = 8f, height = 6f });
            ground.hills.Add(new MoorGround.Hill { position = new Vector2(14f, 0f), spread = 9f, height = -6f });
            ground.streamsAndPaths.Add(new MoorGround.Channel { points = new List<Vector2> { new Vector2(-20f, -5f), new Vector2(20f, 5f) }, width = 2f, depth = 3f });

            Assert.AreEqual(0.6f, MoorGround.LimitedHeight(ground.hills[0]), 0.001f, "a narrow hill is capped so its sides stay gentle");
            MoorGroundBuilder.Rebuild(ground, Prefix + "Shape");

            Mesh mesh = ground.transform.Find(MoorGround.GroundName).GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            float steepest = 0f;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]];
                steepest = Mathf.Max(steepest, Vector3.Angle(Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a), Vector3.up));
            }

            Assert.LessOrEqual(steepest, MoorGround.MaxSlopeDegrees + 0.1f);
            Assert.Less(ground.SlopeScale, 1f, "piled up hills should be shrunk to fit");
            AssertEdgesFlat(mesh, 40f);
        }

        [Test]
        public void WaterOnlyShowsWhereTheGroundDipsBelowIt()
        {
            MoorGround ground = MakeGround();
            ground.hills.Add(new MoorGround.Hill { position = Vector2.zero, spread = 8f, height = -2f });
            ground.water.Add(new MoorGround.Pool { label = "Pond", centre = Vector2.zero, size = new Vector2(30f, 30f), waterLevel = -0.5f });
            MoorGroundBuilder.Rebuild(ground, Prefix + "Water");

            MeshFilter water = ground.transform.Find($"{MoorGround.SurfacesName}/Pond Water").GetComponent<MeshFilter>();
            Bounds bounds = water.sharedMesh.bounds;
            Assert.Less(bounds.size.x, 20f, "the water should stop at the edge of the hollow, not fill its whole box");
            Assert.Greater(bounds.size.x, 4f, "the hollow should hold some water");
            Assert.AreEqual(-0.5f, bounds.center.y, 0.001f);
        }

        [Test]
        public void DroppedObjectsRestOnTheGround()
        {
            MoorGround ground = MakeGround();
            ground.hills.Add(new MoorGround.Hill { position = new Vector2(5f, 5f), spread = 8f, height = 2f });
            MoorGroundBuilder.Rebuild(ground, Prefix + "Drop");

            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.transform.SetParent(ground.transform, false);
            rock.transform.localPosition = new Vector3(5f, 9f, 5f);
            Assert.AreEqual(1, MoorChunkTools.DropOntoGround(ground, new[] { rock.transform }));

            float groundHeight = ground.MeshHeight(5f, 5f);
            float bottom = rock.GetComponent<Renderer>().bounds.min.y;
            Assert.Less(bottom, groundHeight, "the rock should not float");
            Assert.Greater(bottom, groundHeight - 0.6f, "the rock should not be buried");
        }

        [Test]
        public void TallThingsInTheEdgeStripAreFlagged()
        {
            MoorGround ground = MakeGround();
            MoorChunk chunk = ground.GetComponent<MoorChunk>();
            GameObject inside = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inside.transform.SetParent(ground.transform, false);
            inside.transform.localPosition = new Vector3(0f, 1f, 0f);
            GameObject onEdge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            onEdge.transform.SetParent(ground.transform, false);
            onEdge.transform.localPosition = new Vector3(18.5f, 1f, 0f);
            GameObject flatOnEdge = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flatOnEdge.transform.SetParent(ground.transform, false);
            flatOnEdge.transform.localPosition = new Vector3(0f, 0.05f, 19f);
            flatOnEdge.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            List<GameObject> flagged = MoorChunkTools.ThingsInEdgeStrip(chunk);
            CollectionAssert.Contains(flagged, onEdge);
            CollectionAssert.DoesNotContain(flagged, inside);
            CollectionAssert.DoesNotContain(flagged, flatOnEdge);
        }

        private MoorGround MakeGround()
        {
            GameObject root = new GameObject(Prefix);
            made.Add(root);
            root.AddComponent<MoorChunk>().EditorConfigure(ChunkRole.Moor, 40f, 4f);
            return root.AddComponent<MoorGround>();
        }

        private static void AssertEdgesFlat(Mesh mesh, float size)
        {
            foreach (Vector3 v in mesh.vertices.Where(v => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) >= size * 0.5f - 4f - 0.01f))
            {
                Assert.AreEqual(0f, v.y, 0.0001f, $"ground at {v} should be flat in the edge strip");
            }
        }
    }
}
