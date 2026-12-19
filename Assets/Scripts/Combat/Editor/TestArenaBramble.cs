// Builds the bramble look of the thorn patch and hedge as tangled stems covered in hooked thorns with a few gorse flowers
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Combat.EditorTools
{
    public static partial class TestArenaSetup
    {
        private const string BrambleMeshFolder = HazardPrefabFolder + "/Meshes";
        private const string BrambleLookName = "Bramble";

        // Swaps the old block and spike look on both thorn prefabs for brambles, keeping their hitboxes and settings
        public static void RebuildThornLooks()
        {
            EnsureHazardPrefabs();
            RebuildLook(ThornsPrefabPath, 0.6f, true);
            RebuildLook(ThornHedgePrefabPath, 1.3f, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[TestArena] Thorn prefabs now look like brambles.");
        }

        private static void RebuildLook(string path, float height, bool low)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = contents.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);
                }

                AddBrambleLook(contents.transform, contents.name, height, low);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AddBrambleLook(Transform root, string lookName, float height, bool low)
        {
            Material[] materials =
            {
                EnsureLitMaterial("BrambleStem", new Color(0.24f, 0.11f, 0.12f), 0.2f),
                EnsureLitMaterial("BrambleThorn", new Color(0.78f, 0.68f, 0.52f), 0.35f),
                EnsureLitMaterial("ThornLeaves", new Color(0.16f, 0.27f, 0.13f), 0.1f),
                EnsureLitMaterial("GorseFlower", new Color(0.95f, 0.78f, 0.15f), 0.2f)
            };

            GameObject look = new GameObject(BrambleLookName);
            look.transform.SetParent(root, false);
            look.AddComponent<MeshFilter>().sharedMesh = BrambleMesh(lookName, height, low);
            look.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        // Stems, thorns, leaves and flowers as four parts of one mesh saved next to the prefabs
        private static Mesh BrambleMesh(string lookName, float height, bool low)
        {
            if (!AssetDatabase.IsValidFolder(BrambleMeshFolder))
            {
                AssetDatabase.CreateFolder(HazardPrefabFolder, "Meshes");
            }

            string path = $"{BrambleMeshFolder}/{lookName}{BrambleLookName}.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = lookName + BrambleLookName };
                AssetDatabase.CreateAsset(mesh, path);
            }

            Bramble bramble = new Bramble(new System.Random(lookName.GetHashCode()));
            float half = ThornTileSize * 0.5f;
            bramble.GroundCover(half, low ? 0.02f : 0.05f);
            if (!low)
            {
                // Dark leafy heart so the tall hedge reads as solid
                for (int i = 0; i < 4; i++)
                {
                    Vector3 centre = new Vector3(bramble.Range(-0.45f, 0.45f), height * 0.32f, bramble.Range(-0.45f, 0.45f));
                    bramble.Blob(centre, new Vector3(bramble.Range(0.75f, 1f), height * bramble.Range(0.45f, 0.6f), bramble.Range(0.75f, 1f)));
                }
            }

            int stems = low ? 14 : 20;
            for (int i = 0; i < stems; i++)
            {
                bramble.Stem(half, low ? height * bramble.Range(0.45f, 0.95f) : height * bramble.Range(0.75f, 1.05f), low ? 0.035f : 0.045f);
            }

            bramble.Fill(mesh);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // Builds one bramble tile in four parts, stems then thorns then leaves then flowers
        private class Bramble
        {
            private const int StemPart = 0;
            private const int ThornPart = 1;
            private const int LeafPart = 2;
            private const int FlowerPart = 3;
            private const int Sides = 5;
            private const int Steps = 14;

            private readonly System.Random random;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int>[] parts = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            public Bramble(System.Random random)
            {
                this.random = random;
            }

            public float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

            // Looping arch from one spot on the ground to another with thorns all along it
            public void Stem(float half, float rise, float thickness)
            {
                Vector3 from = new Vector3(Range(-half, half) * 0.9f, 0f, Range(-half, half) * 0.9f);
                float angle = Range(0f, Mathf.PI * 2f);
                float reach = Range(0.8f, 1.5f);
                Vector3 to = from + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                to.x = Mathf.Clamp(to.x, -half, half);
                to.z = Mathf.Clamp(to.z, -half, half);
                Vector3 side = Vector3.Cross((to - from).normalized, Vector3.up);
                float wobble = Range(0.08f, 0.25f);
                float phase = Range(0f, Mathf.PI * 2f);

                Vector3[] points = new Vector3[Steps + 1];
                for (int i = 0; i <= Steps; i++)
                {
                    float t = i / (float)Steps;
                    points[i] = Vector3.Lerp(from, to, t)
                                + Vector3.up * (rise * Mathf.Sin(Mathf.PI * t))
                                + side * (wobble * Mathf.Sin(Mathf.PI * 2f * t + phase));
                }

                int first = vertices.Count;
                for (int i = 0; i <= Steps; i++)
                {
                    float t = i / (float)Steps;
                    Frame(points, i, out Vector3 tangent, out Vector3 normal, out Vector3 binormal);
                    float radius = Mathf.Lerp(thickness, thickness * 0.4f, t);
                    for (int s = 0; s < Sides; s++)
                    {
                        float around = s * Mathf.PI * 2f / Sides;
                        vertices.Add(points[i] + (normal * Mathf.Cos(around) + binormal * Mathf.Sin(around)) * radius);
                    }

                    if (i > 0)
                    {
                        int ring = first + i * Sides;
                        int back = ring - Sides;
                        for (int s = 0; s < Sides; s++)
                        {
                            int next = (s + 1) % Sides;
                            Triangle(StemPart, back + s, ring + s, ring + next);
                            Triangle(StemPart, back + s, ring + next, back + next);
                        }
                    }
                }

                // Thorns every few centimetres, raked back towards the root like a bramble's hooks
                for (int i = 1; i < Steps; i++)
                {
                    Frame(points, i, out Vector3 tangent, out Vector3 normal, out Vector3 binormal);
                    float radius = Mathf.Lerp(thickness, thickness * 0.4f, i / (float)Steps);
                    int count = random.Next(2, 4);
                    for (int k = 0; k < count; k++)
                    {
                        float around = Range(0f, Mathf.PI * 2f);
                        Vector3 outward = normal * Mathf.Cos(around) + binormal * Mathf.Sin(around);
                        Vector3 point = Vector3.Lerp(points[i], points[i + 1], Range(0f, 1f));
                        Thorn(point + outward * radius, (outward - tangent * 0.55f).normalized, Range(0.05f, 0.1f), radius * 0.55f);
                    }

                    if (random.NextDouble() < 0.22)
                    {
                        Vector3 outward = (normal * Range(-1f, 1f) + binormal * Range(-1f, 1f)).normalized;
                        Leaf(points[i] + outward * radius, outward, Range(0.08f, 0.13f));
                    }

                    if (random.NextDouble() < 0.12)
                    {
                        Flower(points[i] + Vector3.up * radius, Range(0.025f, 0.04f));
                    }
                }
            }

            // Low mat of dark leaves filling the whole tile so neighbouring tiles join into one patch
            public void GroundCover(float half, float lift)
            {
                int centre = vertices.Count;
                vertices.Add(new Vector3(0f, lift, 0f));
                Vector3[] corners =
                {
                    new Vector3(-half, 0.01f, -half), new Vector3(0f, 0.01f + lift * 0.5f, -half),
                    new Vector3(half, 0.01f, -half), new Vector3(half, 0.01f + lift * 0.5f, 0f),
                    new Vector3(half, 0.01f, half), new Vector3(0f, 0.01f + lift * 0.5f, half),
                    new Vector3(-half, 0.01f, half), new Vector3(-half, 0.01f + lift * 0.5f, 0f)
                };

                vertices.AddRange(corners);
                for (int i = 0; i < corners.Length; i++)
                {
                    Triangle(LeafPart, centre, centre + 1 + (i + 1) % corners.Length, centre + 1 + i);
                }
            }

            // Squashed eight sided lump of leaves
            public void Blob(Vector3 centre, Vector3 size)
            {
                int first = vertices.Count;
                vertices.Add(centre + Vector3.up * size.y * 0.5f);
                vertices.Add(centre + Vector3.down * size.y * 0.5f);
                for (int i = 0; i < 6; i++)
                {
                    float around = i * Mathf.PI / 3f + Range(-0.2f, 0.2f);
                    vertices.Add(centre + new Vector3(Mathf.Cos(around) * size.x * 0.5f, Range(-0.1f, 0.1f) * size.y, Mathf.Sin(around) * size.z * 0.5f));
                }

                for (int i = 0; i < 6; i++)
                {
                    int a = first + 2 + i;
                    int b = first + 2 + (i + 1) % 6;
                    Triangle(LeafPart, first, b, a);
                    Triangle(LeafPart, first + 1, a, b);
                }
            }

            private void Thorn(Vector3 root, Vector3 direction, float length, float width)
            {
                Vector3 across = Vector3.Cross(direction, Vector3.up);
                if (across.sqrMagnitude < 1e-4f)
                {
                    across = Vector3.right;
                }

                across.Normalize();
                Vector3 up = Vector3.Cross(across, direction).normalized;
                int first = vertices.Count;
                vertices.Add(root + across * width);
                vertices.Add(root + up * width);
                vertices.Add(root - across * width);
                vertices.Add(root - up * width);

                // Tip bends down a touch into a hook
                vertices.Add(root + direction * length - up * length * 0.25f);
                for (int i = 0; i < 4; i++)
                {
                    Triangle(ThornPart, first + i, first + (i + 1) % 4, first + 4);
                }
            }

            private void Leaf(Vector3 root, Vector3 direction, float size)
            {
                Vector3 across = Vector3.Cross(direction, Vector3.up);
                if (across.sqrMagnitude < 1e-4f)
                {
                    across = Vector3.right;
                }

                across = across.normalized * size * 0.35f;
                int first = vertices.Count;
                vertices.Add(root);
                vertices.Add(root + direction * size * 0.5f + across);
                vertices.Add(root + direction * size);
                vertices.Add(root + direction * size * 0.5f - across);

                // Both faces so the leaf shows from either side
                Triangle(LeafPart, first, first + 1, first + 2);
                Triangle(LeafPart, first, first + 2, first + 3);
                Triangle(LeafPart, first, first + 2, first + 1);
                Triangle(LeafPart, first, first + 3, first + 2);
            }

            private void Flower(Vector3 centre, float size)
            {
                int first = vertices.Count;
                vertices.Add(centre + Vector3.up * size);
                vertices.Add(centre + Vector3.down * size);
                vertices.Add(centre + Vector3.right * size);
                vertices.Add(centre + Vector3.forward * size);
                vertices.Add(centre + Vector3.left * size);
                vertices.Add(centre + Vector3.back * size);
                for (int i = 0; i < 4; i++)
                {
                    int a = first + 2 + i;
                    int b = first + 2 + (i + 1) % 4;
                    Triangle(FlowerPart, first, b, a);
                    Triangle(FlowerPart, first + 1, a, b);
                }
            }

            private void Triangle(int part, int a, int b, int c)
            {
                parts[part].Add(a);
                parts[part].Add(b);
                parts[part].Add(c);
            }

            private static void Frame(Vector3[] points, int i, out Vector3 tangent, out Vector3 normal, out Vector3 binormal)
            {
                Vector3 ahead = points[Mathf.Min(i + 1, points.Length - 1)];
                Vector3 behind = points[Mathf.Max(i - 1, 0)];
                tangent = (ahead - behind).normalized;
                normal = Vector3.Cross(tangent, Vector3.up);
                if (normal.sqrMagnitude < 1e-4f)
                {
                    normal = Vector3.right;
                }

                normal.Normalize();
                binormal = Vector3.Cross(normal, tangent).normalized;
            }

            public void Fill(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++)
                {
                    mesh.SetTriangles(parts[i], i);
                }

                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }
    }
}
