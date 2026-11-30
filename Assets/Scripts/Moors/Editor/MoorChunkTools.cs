// Shared steps for making chunks adding their markers and finding their place in the chunk list
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    public static class MoorChunkTools
    {
        public enum StartingGround
        {
            Flat,
            GentleHills,
            CopyOfAnotherChunk
        }

        // Things lower than this may sit in the edge strip because they cannot poke into the next chunk
        private const float LowEnough = 0.3f;

        public static ChunkDatabase Database => AssetDatabase.LoadAssetAtPath<ChunkDatabase>(MoorChunkBuilder.DatabasePath);

        public static IEnumerable<MoorChunk> AllChunkPrefabs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { MoorChunkBuilder.ChunkFolder }))
            {
                MoorChunk chunk = AssetDatabase.LoadAssetAtPath<MoorChunk>(AssetDatabase.GUIDToAssetPath(guid));
                if (chunk != null)
                {
                    yield return chunk;
                }
            }
        }

        // The prefab asset behind a chunk whether it is the asset itself or open in prefab mode
        public static MoorChunk PrefabAssetOf(MoorChunk chunk)
        {
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(chunk.gameObject);
            string path = stage != null ? stage.assetPath : AssetDatabase.GetAssetPath(chunk.gameObject);
            if (string.IsNullOrEmpty(path))
            {
                MoorChunk source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(chunk);
                return source != null && source != chunk ? source : null;
            }

            return AssetDatabase.LoadAssetAtPath<MoorChunk>(path);
        }

        public static ChunkDatabase.Entry EntryFor(ChunkDatabase database, MoorChunk prefab)
        {
            return database == null || prefab == null ? null : database.Chunks.FirstOrDefault(e => e != null && e.prefab == prefab);
        }

        public static void AddToDatabase(ChunkDatabase database, MoorChunk prefab, float weight, int maxPerLevel)
        {
            if (database == null || prefab == null || EntryFor(database, prefab) != null)
            {
                return;
            }

            Undo.RecordObject(database, "Add Chunk To List");
            List<ChunkDatabase.Entry> entries = database.Chunks.ToList();
            entries.Add(new ChunkDatabase.Entry { prefab = prefab, weight = weight, maxPerLevel = maxPerLevel });
            database.EditorSetChunks(entries);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
        }

        public static Transform AddPlayerSpawn(MoorChunk chunk)
        {
            GameObject spawn = new GameObject(MoorChunk.PlayerSpawnName);
            Undo.RegisterCreatedObjectUndo(spawn, "Add Player Spawn");
            spawn.transform.SetParent(chunk.transform, false);
            spawn.transform.localPosition = new Vector3(0f, GroundHeight(chunk, 0f, 0f) + 1.05f, 0f);
            return spawn.transform;
        }

        // Ignore Raycast keeps the trigger out of the navmesh and the aim
        public static MoorExit AddExit(MoorChunk chunk)
        {
            GameObject exit = new GameObject("Exit");
            Undo.RegisterCreatedObjectUndo(exit, "Add Exit");
            exit.transform.SetParent(chunk.transform, false);
            exit.transform.localPosition = new Vector3(0f, GroundHeight(chunk, 0f, 0f) + 1.2f, 0f);
            exit.layer = 2;
            SphereCollider trigger = exit.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.5f;
            return exit.AddComponent<MoorExit>();
        }

        // Solid or visible things other than the ground that rise out of the flat edge strip
        public static List<GameObject> ThingsInEdgeStrip(MoorChunk chunk)
        {
            List<GameObject> found = new List<GameObject>();
            float inner = chunk.Size * 0.5f - chunk.SeamWidth;
            Transform root = chunk.transform;
            foreach (Renderer renderer in chunk.GetComponentsInChildren<Renderer>(true))
            {
                if (IsGroundPart(chunk, renderer.transform))
                {
                    continue;
                }

                Bounds b = renderer.bounds;
                Vector3 min = root.InverseTransformPoint(b.min);
                Vector3 max = root.InverseTransformPoint(b.max);
                float reach = Mathf.Max(Mathf.Abs(min.x), Mathf.Abs(max.x), Mathf.Abs(min.z), Mathf.Abs(max.z));
                if (reach > inner && Mathf.Max(min.y, max.y) > LowEnough)
                {
                    found.Add(renderer.gameObject);
                }
            }

            return found;
        }

        public static bool IsGroundPart(MoorChunk chunk, Transform part)
        {
            Transform ground = chunk.transform.Find(MoorGround.GroundName);
            Transform surfaces = chunk.transform.Find(MoorGround.SurfacesName);
            return (ground != null && part.IsChildOf(ground)) || (surfaces != null && part.IsChildOf(surfaces));
        }

        public static float GroundHeight(MoorChunk chunk, float x, float z)
        {
            MoorGround ground = chunk.GetComponent<MoorGround>();
            return ground != null ? ground.MeshHeight(x, z) : 0f;
        }

        // Lowers or raises each object so its lowest point rests on the ground under it
        public static int DropOntoGround(MoorGround ground, IEnumerable<Transform> objects)
        {
            int moved = 0;
            Transform root = ground.transform;
            foreach (Transform item in objects)
            {
                if (item == null || item == root || !item.IsChildOf(root) || IsGroundPart(ground.GetComponent<MoorChunk>(), item))
                {
                    continue;
                }

                Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0)
                {
                    continue;
                }

                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    b.Encapsulate(r.bounds);
                }

                // Rest on the lowest ground under the footprint so no corner is left floating
                float lowest = float.MaxValue;
                foreach (Vector3 corner in new[] { b.center, new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.max.z) })
                {
                    Vector3 local = root.InverseTransformPoint(new Vector3(corner.x, b.center.y, corner.z));
                    lowest = Mathf.Min(lowest, root.TransformPoint(new Vector3(local.x, ground.MeshHeight(local.x, local.z), local.z)).y);
                }

                Undo.RecordObject(item, "Drop Onto Ground");
                item.position += Vector3.up * (lowest - 0.05f - b.min.y);
                moved++;
            }

            return moved;
        }

        public static string SafeName(string wanted)
        {
            string name = new string((wanted ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-').ToArray()).Trim();
            return string.IsNullOrEmpty(name) ? "MoorNewChunk" : name;
        }

        public static string PathFor(string chunkName) => $"{MoorChunkBuilder.ChunkFolder}/{SafeName(chunkName)}.prefab";

        // Makes a new chunk prefab adds it to the chunk list and returns its path
        public static string CreateChunk(string chunkName, ChunkRole role, StartingGround start, MoorChunk copyFrom, float weight, int maxPerLevel)
        {
            MoorChunkBuilder.EnsureFolder(MoorChunkBuilder.ChunkFolder);
            string path = PathFor(chunkName);
            string key = Path.GetFileNameWithoutExtension(path);

            if (start == StartingGround.CopyOfAnotherChunk && copyFrom != null)
            {
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(copyFrom.gameObject), path);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    MoorChunk chunk = contents.GetComponent<MoorChunk>();
                    chunk.EditorConfigure(role, chunk.Size, chunk.SeamWidth);
                    MatchMarkers(chunk);

                    // Fresh meshes of its own so editing the copy never changes the original
                    MoorGround ground = contents.GetComponent<MoorGround>();
                    if (ground != null)
                    {
                        MoorGroundBuilder.Rebuild(ground, key);
                    }

                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            else
            {
                GameObject root = new GameObject(key);
                try
                {
                    MoorChunk chunk = root.AddComponent<MoorChunk>();
                    chunk.EditorConfigure(role, MoorChunkBuilder.Size, MoorChunkBuilder.Seam);
                    MoorGround ground = root.AddComponent<MoorGround>();
                    MoorChunkBuilder.ApplyDefaultMaterials(ground);
                    if (start == StartingGround.GentleHills)
                    {
                        ground.hills.Add(new MoorGround.Hill { position = new Vector2(-7f, 6f), spread = 7f, height = 1.2f });
                        ground.hills.Add(new MoorGround.Hill { position = new Vector2(8f, -5f), spread = 6f, height = 0.9f });
                        ground.hills.Add(new MoorGround.Hill { position = new Vector2(4f, 9f), spread = 5f, height = -0.6f });
                    }

                    new GameObject(MoorGround.GroundName).transform.SetParent(root.transform, false);
                    new GameObject("Dressing").transform.SetParent(root.transform, false);
                    MoorGroundBuilder.Rebuild(ground, key);
                    MatchMarkers(chunk);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }

            AssetDatabase.SaveAssets();
            AddToDatabase(Database, AssetDatabase.LoadAssetAtPath<MoorChunk>(path), weight, maxPerLevel);
            return path;
        }

        // A start chunk needs a player spawn and an end chunk needs an exit and nothing else should have them
        private static void MatchMarkers(MoorChunk chunk)
        {
            Transform spawn = chunk.PlayerSpawn;
            if (chunk.Role == ChunkRole.Start && spawn == null)
            {
                AddPlayerSpawn(chunk);
            }
            else if (chunk.Role != ChunkRole.Start && spawn != null)
            {
                Object.DestroyImmediate(spawn.gameObject);
            }

            MoorExit exit = chunk.Exit;
            if (chunk.Role == ChunkRole.End && exit == null)
            {
                AddExit(chunk);
            }
            else if (chunk.Role != ChunkRole.End && exit != null)
            {
                Object.DestroyImmediate(exit.gameObject);
            }
        }
    }
}
