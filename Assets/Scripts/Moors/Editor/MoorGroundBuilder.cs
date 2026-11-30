// Turns a chunk's ground settings into its ground mesh water and peat and saves them as mesh assets
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    public static class MoorGroundBuilder
    {
        public const string MeshFolder = "Assets/Prefabs/Moors/Meshes";
        private const float WaterStep = 0.5f;

        // Name the chunk's meshes are saved under, taken from its prefab file so copies never share meshes
        public static string KeyFor(MoorGround ground)
        {
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(ground.gameObject);
            if (stage != null && stage.prefabContentsRoot == ground.gameObject)
            {
                return Path.GetFileNameWithoutExtension(stage.assetPath);
            }

            string path = AssetDatabase.GetAssetPath(ground.gameObject);
            return string.IsNullOrEmpty(path) ? null : Path.GetFileNameWithoutExtension(path);
        }

        // Save is off while a handle is being dragged so the files are only written once the drag ends
        public static void Rebuild(MoorGround ground, string key, bool save = true)
        {
            MoorChunkBuilder.EnsureFolder(MeshFolder);
            ground.FitSlopes();
            Transform root = ground.transform;

            GameObject floor = Child(root, MoorGround.GroundName);
            floor.isStatic = true;
            Mesh mesh = WriteMesh(BuildGroundMesh(ground), $"{MeshFolder}/{key}Ground.asset", save);
            GetOrAdd<MeshFilter>(floor).sharedMesh = mesh;
            MeshRenderer renderer = GetOrAdd<MeshRenderer>(floor);
            if (ground.groundMaterial != null)
            {
                renderer.sharedMaterial = ground.groundMaterial;
            }

            MeshCollider collider = GetOrAdd<MeshCollider>(floor);
            collider.sharedMesh = null;
            collider.sharedMesh = mesh;

            // Surfaces are always remade from the settings so nothing stale is left behind
            Transform surfaces = Child(root, MoorGround.SurfacesName).transform;
            for (int i = surfaces.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(surfaces.GetChild(i).gameObject);
            }

            foreach (MoorGround.Pool pool in ground.water)
            {
                if (pool != null)
                {
                    WaterSurface(surfaces, ground, pool, key, save);
                }
            }

            if (ground.peatPatches.Count > 0)
            {
                Drape peat = new Drape(ground);
                foreach (MoorGround.Patch patch in ground.peatPatches)
                {
                    peat.Disc(patch.centre.x, patch.centre.y, patch.size.x * 0.5f, patch.size.y * 0.5f, patch.turn);
                }

                peat.Save(surfaces, "Peat", ground.peatMaterial, $"{key}Peat", save);
            }

            if (ground.tracks.Count > 0)
            {
                Drape track = new Drape(ground);
                foreach (MoorGround.Track line in ground.tracks)
                {
                    track.Ribbon(line.width, line.points);
                }

                track.Save(surfaces, "Track", ground.trackMaterial, $"{key}Track", save);
            }
        }

        public static void SaveMeshes(MoorGround ground)
        {
            foreach (MeshFilter filter in ground.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && AssetDatabase.Contains(filter.sharedMesh))
                {
                    AssetDatabase.SaveAssetIfDirty(filter.sharedMesh);
                }
            }
        }

        private static Mesh BuildGroundMesh(MoorGround ground)
        {
            int cells = MoorGround.Cells;
            int side = cells + 1;
            float size = ground.Size;
            Vector3[] vertices = new Vector3[side * side];
            Vector2[] uvs = new Vector2[vertices.Length];
            float step = size / cells;

            for (int j = 0; j < side; j++)
            {
                for (int i = 0; i < side; i++)
                {
                    float x = -size * 0.5f + i * step;
                    float z = -size * 0.5f + j * step;
                    vertices[j * side + i] = new Vector3(x, ground.Height(x, z), z);
                    uvs[j * side + i] = new Vector2(x, z) * 0.1f;
                }
            }

            int[] triangles = new int[cells * cells * 6];
            int t = 0;
            for (int j = 0; j < cells; j++)
            {
                for (int i = 0; i < cells; i++)
                {
                    int a = j * side + i;
                    int b = a + side;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                    triangles[t++] = a;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                }
            }

            Mesh mesh = new Mesh { vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A flat sheet at the water level only over ground that dips below it, so water always sits in its hollow
        private static void WaterSurface(Transform parent, MoorGround ground, MoorGround.Pool pool, string key, bool save)
        {
            Rect area = new Rect(pool.centre - pool.size * 0.5f, pool.size);
            float level = pool.waterLevel;
            int cellsX = Mathf.CeilToInt(area.width / WaterStep);
            int cellsZ = Mathf.CeilToInt(area.height / WaterStep);
            Dictionary<int, int> lookup = new Dictionary<int, int>();
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            int Vertex(int i, int j)
            {
                int index = j * (cellsX + 1) + i;
                if (!lookup.TryGetValue(index, out int found))
                {
                    found = vertices.Count;
                    vertices.Add(new Vector3(area.xMin + i * WaterStep, level, area.yMin + j * WaterStep));
                    lookup[index] = found;
                }

                return found;
            }

            for (int j = 0; j < cellsZ; j++)
            {
                for (int i = 0; i < cellsX; i++)
                {
                    float x = area.xMin + i * WaterStep;
                    float z = area.yMin + j * WaterStep;
                    float lowest = Mathf.Min(
                        Mathf.Min(ground.MeshHeight(x, z), ground.MeshHeight(x + WaterStep, z)),
                        Mathf.Min(ground.MeshHeight(x, z + WaterStep), ground.MeshHeight(x + WaterStep, z + WaterStep)));

                    // Corners of a shore cell that sit above the water line end up hidden under the ground
                    if (lowest >= level - 0.02f)
                    {
                        continue;
                    }

                    int a = Vertex(i, j);
                    int b = Vertex(i, j + 1);
                    int c = Vertex(i + 1, j + 1);
                    int d = Vertex(i + 1, j);
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                }
            }

            string label = string.IsNullOrWhiteSpace(pool.label) ? "Pool" : pool.label.Trim();
            SaveSurface(parent, $"{label} Water", vertices, triangles, ground.waterMaterial, $"{key}{label.Replace(" ", "")}Water", save);
        }

        // Builds patches whose every vertex sits on the ground triangles
        private class Drape
        {
            private readonly MoorGround ground;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public Drape(MoorGround ground)
            {
                this.ground = ground;
            }

            private int Add(float x, float z)
            {
                vertices.Add(new Vector3(x, ground.MeshHeight(x, z) + MoorGround.SurfaceLift, z));
                return vertices.Count - 1;
            }

            // An oval made of rings so it bends over bumps
            public void Disc(float cx, float cz, float rx, float rz, float degrees)
            {
                const int segments = 20;
                const int rings = 4;
                float turn = degrees * Mathf.Deg2Rad;
                int centre = Add(cx, cz);
                int[] previous = null;
                for (int ring = 1; ring <= rings; ring++)
                {
                    float scale = ring / (float)rings;
                    int[] current = new int[segments];
                    for (int k = 0; k < segments; k++)
                    {
                        float angle = k * Mathf.PI * 2f / segments;
                        float lx = Mathf.Cos(angle) * rx * scale;
                        float lz = Mathf.Sin(angle) * rz * scale;
                        current[k] = Add(cx + lx * Mathf.Cos(turn) - lz * Mathf.Sin(turn), cz + lx * Mathf.Sin(turn) + lz * Mathf.Cos(turn));
                    }

                    for (int k = 0; k < segments; k++)
                    {
                        int next = (k + 1) % segments;
                        if (previous == null)
                        {
                            triangles.AddRange(new[] { centre, current[next], current[k] });
                        }
                        else
                        {
                            triangles.AddRange(new[] { previous[k], previous[next], current[next], previous[k], current[next], current[k] });
                        }
                    }

                    previous = current;
                }
            }

            // A strip sampled every half metre with a centre row so it follows the dip of a track
            public void Ribbon(float width, List<Vector2> points)
            {
                if (points == null || points.Count < 2)
                {
                    return;
                }

                List<Vector2> samples = new List<Vector2>();
                for (int i = 0; i < points.Count - 1; i++)
                {
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(points[i], points[i + 1]) / 0.5f));
                    for (int k = 0; k < steps; k++)
                    {
                        samples.Add(Vector2.Lerp(points[i], points[i + 1], k / (float)steps));
                    }
                }

                samples.Add(points[points.Count - 1]);
                float inside = ground.SafeHalfSize;
                samples.RemoveAll(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > inside);

                int[] last = null;
                for (int i = 0; i < samples.Count; i++)
                {
                    Vector2 ahead = samples[Mathf.Min(i + 1, samples.Count - 1)] - samples[Mathf.Max(i - 1, 0)];
                    Vector2 side = new Vector2(-ahead.y, ahead.x).normalized * (width * 0.5f);
                    int[] row = { Add(samples[i].x - side.x, samples[i].y - side.y), Add(samples[i].x, samples[i].y), Add(samples[i].x + side.x, samples[i].y + side.y) };
                    if (last != null)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            triangles.AddRange(new[] { last[k], row[k], row[k + 1], last[k], row[k + 1], last[k + 1] });
                        }
                    }

                    last = row;
                }
            }

            public void Save(Transform parent, string objectName, Material material, string assetName, bool save)
            {
                SaveSurface(parent, objectName, vertices, triangles, material, assetName, save);
            }
        }

        // Faces are flipped to point up whichever way they were wound
        private static void SaveSurface(Transform parent, string objectName, List<Vector3> vertices, List<int> triangles, Material material, string assetName, bool save)
        {
            if (triangles.Count == 0)
            {
                return;
            }

            for (int t = 0; t < triangles.Count; t += 3)
            {
                Vector3 a = vertices[triangles[t]];
                Vector3 normal = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a);
                if (normal.y < 0f)
                {
                    (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                }
            }

            Mesh mesh = new Mesh { vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            Vector2[] uvs = new Vector2[vertices.Count];
            for (int i = 0; i < uvs.Length; i++)
            {
                uvs[i] = new Vector2(vertices[i].x, vertices[i].z) * 0.25f;
            }

            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = WriteMesh(mesh, $"{MeshFolder}/{assetName}.asset", save);

            GameObject surface = new GameObject(objectName);
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.isStatic = true;
        }

        // Keeps the existing asset so references from prefabs stay valid
        private static Mesh WriteMesh(Mesh mesh, string path, bool save)
        {
            mesh.name = Path.GetFileNameWithoutExtension(path);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.uv = mesh.uv;
            existing.triangles = mesh.triangles;
            existing.RecalculateNormals();
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            if (save)
            {
                AssetDatabase.SaveAssetIfDirty(existing);
            }

            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static GameObject Child(Transform parent, string childName)
        {
            Transform found = parent.Find(childName);
            if (found != null)
            {
                return found.gameObject;
            }

            GameObject made = new GameObject(childName);
            made.transform.SetParent(parent, false);
            return made;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T found = target.GetComponent<T>();
            return found != null ? found : target.AddComponent<T>();
        }
    }
}
