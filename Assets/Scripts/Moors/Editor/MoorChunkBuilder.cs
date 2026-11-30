// Builds the eight greybox moor chunk prefabs the mountain look and the chunk database and is safe to rerun
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Hedgewitch.Moors.EditorTools
{
    public static class MoorChunkBuilder
    {
        public const string Folder = "Assets/Prefabs/Moors";
        public const string ChunkFolder = Folder + "/Chunks";
        public const string MountainProfilePath = "Assets/Settings/Moors/MoorMountains.asset";
        private const string TerrainFolder = Folder + "/Terrain";
        private const string RoofMeshPath = Folder + "/Meshes/MoorRoofPrism.asset";
        public const string DatabasePath = "Assets/Settings/Moors/MoorChunkDatabase.asset";
        private const string MeshFolder = Folder + "/Meshes";
        private const string MaterialFolder = Folder + "/Materials";

        public const float Size = 40f;
        public const float Seam = 4f;
        private const float Blend = 10f;

        // Height over radius for any bump or groove so no slope passes roughly 15 degrees
        private const float MaxSteepness = 0.3f;

        // No ground triangle in any chunk is steeper than this
        private const float MaxSlopeDegrees = 15f;

        // Water and decal surfaces float this far above the ground mesh
        private const float DecalLift = 0.04f;

        private static string building;
        private const int Cells = 40;

        // Tall dressing stays inside this so the seam strip is always clear
        private const float Inner = Size * 0.5f - Seam - 1f;

        private delegate void Dress(Transform root, Shape shape, Materials m, Random rnd);

        private struct Spec
        {
            public string Name;
            public ChunkRole Role;
            public float Weight;
            public int Max;
            public System.Action<Shape, Random> Ground;
            public Dress Dressing;
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Name = "MoorStart", Role = ChunkRole.Start, Weight = 1f, Ground = GentleGround, Dressing = DressStart },
            new Spec { Name = "MoorEnd", Role = ChunkRole.End, Weight = 1f, Ground = EndGround, Dressing = DressEnd },
            new Spec { Name = "MoorHeatherFlats", Role = ChunkRole.Moor, Weight = 1.5f, Ground = RollingGround, Dressing = DressHeatherFlats },
            new Spec { Name = "MoorTor", Role = ChunkRole.Moor, Weight = 1f, Max = 3, Ground = TorGround, Dressing = DressTor },
            new Spec { Name = "MoorStreamCrossing", Role = ChunkRole.Moor, Weight = 1f, Max = 4, Ground = StreamGround, Dressing = DressStream },
            new Spec { Name = "MoorBogPond", Role = ChunkRole.Moor, Weight = 1f, Max = 3, Ground = BogGround, Dressing = DressBog },
            new Spec { Name = "MoorWallField", Role = ChunkRole.Moor, Weight = 1f, Ground = GentleGround, Dressing = DressWallField },
            new Spec { Name = "MoorSunkenPath", Role = ChunkRole.Moor, Weight = 1f, Max = 2, Ground = SunkenPathGround, Dressing = DressSunkenPath }
        };

        public static IEnumerable<string> ChunkPaths
        {
            get
            {
                foreach (Spec spec in Specs)
                {
                    yield return $"{ChunkFolder}/{spec.Name}.prefab";
                }
            }
        }

        [MenuItem("Tools/Hedgewitch/Moors/Build Moor Chunks", false, 70)]
        public static void BuildMissing()
        {
            Build(false);
        }

        // Replaces every chunk with a fresh build and loses hand edits
        [MenuItem("Tools/Hedgewitch/Moors/Rebuild Moor Chunks", false, 71)]
        public static void RebuildAll()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(
                    "Rebuild moor chunks",
                    "This overwrites the eight moor chunk prefabs with fresh builds. Any edits made to them are lost.",
                    "Rebuild", "Cancel"))
            {
                return;
            }

            Build(true);
        }

        public static ChunkDatabase Build(bool overwrite)
        {
            EnsureFolder(ChunkFolder);
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(TerrainFolder);
            EnsureFolder("Assets/Settings/Moors");
            Materials materials = EnsureMaterials();

            List<ChunkDatabase.Entry> entries = new List<ChunkDatabase.Entry>();
            for (int i = 0; i < Specs.Length; i++)
            {
                Spec spec = Specs[i];
                string path = $"{ChunkFolder}/{spec.Name}.prefab";
                if (overwrite || AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    BuildChunk(spec, path, materials, 1000 + i * 17);
                }

                MoorChunk prefab = AssetDatabase.LoadAssetAtPath<MoorChunk>(path);
                entries.Add(new ChunkDatabase.Entry { prefab = prefab, weight = spec.Weight, maxPerLevel = spec.Max });
            }

            EnsureMountainProfile();

            ChunkDatabase database = AssetDatabase.LoadAssetAtPath<ChunkDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<ChunkDatabase>();
                database.EditorSetChunks(entries);
                AssetDatabase.CreateAsset(database, DatabasePath);
            }
            else if (database.Chunks.Count == 0)
            {
                database.EditorSetChunks(entries);
                EditorUtility.SetDirty(database);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Moor] Chunks ready in {ChunkFolder}, database at {DatabasePath}.");
            return database;
        }

        private static void BuildChunk(Spec spec, string path, Materials m, int seed)
        {
            Random rnd = new Random(seed);
            building = spec.Name;
            Shape shape = new Shape();
            spec.Ground(shape, rnd);
            shape.FlattenTo(MaxSlopeDegrees);

            GameObject root = new GameObject(spec.Name);
            MoorChunk chunk = root.AddComponent<MoorChunk>();
            chunk.EditorConfigure(spec.Role, Size, Seam);

            GameObject ground = new GameObject("Ground");
            ground.transform.SetParent(root.transform, false);
            Mesh mesh = SaveMesh(BuildGroundMesh(shape, spec.Name), $"{MeshFolder}/{spec.Name}Ground.asset");
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial = m.Grass;
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            ground.isStatic = true;

            Transform dressing = new GameObject("Dressing").transform;
            dressing.SetParent(root.transform, false);
            spec.Dressing(dressing, shape, m, rnd);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        // Heights from bumps and grooves faded to exactly zero across the seam strip
        private class Shape
        {
            private readonly List<(Vector2 centre, float radius, float height)> bumps = new List<(Vector2, float, float)>();
            private readonly List<(Vector2 a, Vector2 b, float width, float depth)> grooves = new List<(Vector2, Vector2, float, float)>();
            private float scale = 1f;

            // Hills meeting the seam fade can add up so shrink the whole chunk until no ground triangle is too steep
            public void FlattenTo(float degrees)
            {
                while (SteepestTriangle() > degrees && scale > 0.2f)
                {
                    scale *= 0.92f;
                }
            }

            public float SteepestTriangle()
            {
                float step = Size / Cells;
                float steepest = 0f;
                for (int j = 0; j < Cells; j++)
                {
                    for (int i = 0; i < Cells; i++)
                    {
                        float x = -Size * 0.5f + i * step;
                        float z = -Size * 0.5f + j * step;
                        Vector3 a = new Vector3(x, Height(x, z), z);
                        Vector3 b = new Vector3(x, Height(x, z + step), z + step);
                        Vector3 c = new Vector3(x + step, Height(x + step, z + step), z + step);
                        Vector3 d = new Vector3(x + step, Height(x + step, z), z);
                        steepest = Mathf.Max(steepest, Vector3.Angle(Vector3.Cross(b - a, c - a), Vector3.up));
                        steepest = Mathf.Max(steepest, Vector3.Angle(Vector3.Cross(c - a, d - a), Vector3.up));
                    }
                }

                return steepest;
            }

            // Heights are capped against their size so the isometric controller never meets a steep slope
            public void Bump(float x, float z, float radius, float height)
            {
                float limit = radius * MaxSteepness;
                bumps.Add((new Vector2(x, z), radius, Mathf.Clamp(height, -limit, limit)));
            }

            public void Groove(Vector2 a, Vector2 b, float width, float depth)
            {
                grooves.Add((a, b, width, Mathf.Min(depth, width * MaxSteepness)));
            }

            public void Path(float width, float depth, params Vector2[] points)
            {
                for (int i = 0; i < points.Length - 1; i++)
                {
                    Groove(points[i], points[i + 1], width, depth);
                }
            }

            public float Height(float x, float z)
            {
                Vector2 p = new Vector2(x, z);
                float raw = 0f;
                foreach ((Vector2 centre, float radius, float height) in bumps)
                {
                    raw += height * Mathf.Exp(-(p - centre).sqrMagnitude / (radius * radius));
                }

                // Deepest groove wins so overlapping path segments do not double up
                float cut = 0f;
                foreach ((Vector2 a, Vector2 b, float width, float depth) in grooves)
                {
                    float distance = DistanceToSegment(p, a, b);
                    cut = Mathf.Max(cut, depth * Mathf.Exp(-(distance * distance) / (width * width)));
                }

                return (raw - cut) * Mask(x, z) * scale;
            }

            // Height on the actual ground triangles so things laid on top never sink into or float over them
            public float MeshHeight(float x, float z)
            {
                float step = Size / Cells;
                float gx = Mathf.Clamp((x + Size * 0.5f) / step, 0f, Cells - 0.0001f);
                float gz = Mathf.Clamp((z + Size * 0.5f) / step, 0f, Cells - 0.0001f);
                int i = Mathf.FloorToInt(gx);
                int j = Mathf.FloorToInt(gz);
                float fx = gx - i;
                float fz = gz - j;
                float x0 = -Size * 0.5f + i * step;
                float z0 = -Size * 0.5f + j * step;
                float h00 = Height(x0, z0);
                float h01 = Height(x0, z0 + step);
                float h10 = Height(x0 + step, z0);
                float h11 = Height(x0 + step, z0 + step);

                // Same diagonal split as the ground mesh triangles
                return fz >= fx
                    ? h00 + fx * (h11 - h01) + fz * (h01 - h00)
                    : h00 + fx * (h10 - h00) + fz * (h11 - h10);
            }

            public static float Mask(float x, float z)
            {
                float toEdge = Size * 0.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                float t = Mathf.Clamp01((toEdge - Seam) / Blend);
                return t * t * (3f - 2f * t);
            }

            private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                return Vector2.Distance(p, a + ab * t);
            }
        }

        private static Mesh BuildGroundMesh(Shape shape, string name)
        {
            int side = Cells + 1;
            Vector3[] vertices = new Vector3[side * side];
            Vector2[] uvs = new Vector2[vertices.Length];
            float step = Size / Cells;

            for (int j = 0; j < side; j++)
            {
                for (int i = 0; i < side; i++)
                {
                    float x = -Size * 0.5f + i * step;
                    float z = -Size * 0.5f + j * step;
                    vertices[j * side + i] = new Vector3(x, shape.Height(x, z), z);
                    uvs[j * side + i] = new Vector2(x, z) * 0.1f;
                }
            }

            int[] triangles = new int[Cells * Cells * 6];
            int t = 0;
            for (int j = 0; j < Cells; j++)
            {
                for (int i = 0; i < Cells; i++)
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

            Mesh mesh = new Mesh { name = $"{name}Ground", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            // Keep the asset so references from the prefab stay valid
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.uv = mesh.uv;
            existing.triangles = mesh.triangles;
            existing.RecalculateNormals();
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            return existing;
        }

        // Ground recipes

        private static void GentleGround(Shape s, Random r)
        {
            for (int i = 0; i < 4; i++)
            {
                s.Bump(Range(r, -12f, 12f), Range(r, -12f, 12f), Range(r, 5f, 9f), Range(r, -0.6f, 0.8f));
            }
        }

        private static void RollingGround(Shape s, Random r)
        {
            for (int i = 0; i < 6; i++)
            {
                s.Bump(Range(r, -12f, 12f), Range(r, -12f, 12f), Range(r, 5f, 9f), Range(r, -1.4f, 1.6f));
            }
        }

        private static void EndGround(Shape s, Random r)
        {
            s.Bump(0f, 0f, 10f, 1.4f);
            s.Bump(-10f, 9f, 5f, -0.6f);
        }

        private static void TorGround(Shape s, Random r)
        {
            s.Bump(1f, -1f, 12f, 3.5f);
            s.Bump(-9f, 8f, 6f, 1.2f);
            s.Bump(10f, 10f, 5f, -0.8f);
        }

        private static readonly Vector2[] StreamCourse =
        {
            new Vector2(-12f, -10f), new Vector2(-5f, -4f), new Vector2(2f, 1f), new Vector2(7f, 7f), new Vector2(12f, 10f)
        };

        private static void StreamGround(Shape s, Random r)
        {
            s.Path(3.4f, 1f, StreamCourse);
            s.Bump(-12f, -10f, 4.5f, -1.2f);
            s.Bump(12f, 10f, 4.5f, -1.2f);
            s.Bump(-8f, 8f, 6f, 1.2f);
            s.Bump(8f, -8f, 6f, 1f);
        }

        private static void BogGround(Shape s, Random r)
        {
            s.Bump(2f, 2f, 7f, -2f);
            s.Bump(-10f, -9f, 5f, 0.8f);
            s.Bump(11f, -10f, 4f, 0.6f);
        }

        private static readonly Vector2[] PathCourse =
        {
            new Vector2(-15f, -9f), new Vector2(-6f, -4f), new Vector2(3f, -3f), new Vector2(9f, 2f), new Vector2(15f, 7f)
        };

        private static void SunkenPathGround(Shape s, Random r)
        {
            s.Path(3.4f, 1f, PathCourse);
            s.Bump(-6f, 7f, 6f, 0.9f);
            s.Bump(8f, -10f, 5f, 1.1f);
        }

        // Dressing recipes

        private static void DressStart(Transform root, Shape s, Materials m, Random r)
        {
            Transform cottage = Group(root, "Cottage");
            Vector3 home = OnGround(s, -6f, 6f);
            Part(PrimitiveType.Cube, "Walls", cottage, home + Vector3.up * 1.4f, Vector3.zero, new Vector3(6f, 3f, 4f), m.StoneWall, true);
            // Gable roof with the ridge along the long side and a little overhang
            GameObject roof = new GameObject("Roof");
            roof.transform.SetParent(cottage, false);
            roof.transform.localPosition = home + Vector3.up * 2.9f;
            roof.transform.localScale = new Vector3(6.6f, 2.2f, 4.8f);
            roof.AddComponent<MeshFilter>().sharedMesh = EnsureRoofMesh();
            roof.AddComponent<MeshRenderer>().sharedMaterial = m.Thatch;
            roof.isStatic = true;
            Part(PrimitiveType.Cube, "Door", cottage, home + new Vector3(0f, 1f, -2.02f), Vector3.zero, new Vector3(1f, 1.9f, 0.05f), m.Wood, false);

            Transform fire = Group(root, "Campfire");
            Vector3 hearth = OnGround(s, 3f, -1f);
            Part(PrimitiveType.Cylinder, "Log A", fire, hearth + Vector3.up * 0.15f, new Vector3(0f, 30f, 90f), new Vector3(0.25f, 0.7f, 0.25f), m.Wood, false);
            Part(PrimitiveType.Cylinder, "Log B", fire, hearth + Vector3.up * 0.15f, new Vector3(0f, -40f, 90f), new Vector3(0.25f, 0.7f, 0.25f), m.Wood, false);
            Part(PrimitiveType.Sphere, "Flame", fire, hearth + Vector3.up * 0.45f, Vector3.zero, new Vector3(0.5f, 0.7f, 0.5f), m.Fire, false);
            Light glow = new GameObject("Fire Light").AddComponent<Light>();
            glow.transform.SetParent(fire, false);
            glow.transform.localPosition = hearth + Vector3.up * 1f;
            glow.type = LightType.Point;
            glow.range = 7f;
            glow.intensity = 2.5f;
            glow.color = new Color(1f, 0.6f, 0.3f);

            Transform spawn = new GameObject(MoorChunk.PlayerSpawnName).transform;
            spawn.SetParent(root.parent, false);
            spawn.localPosition = OnGround(s, 3f, -6f) + Vector3.up * 1.05f;
            Rocks(root, s, m, r, 3);
        }

        private static void DressEnd(Transform root, Shape s, Materials m, Random r)
        {
            Transform circle = Group(root, "Standing Stones");
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * 2f / 9f;
                Vector3 spot = OnGround(s, Mathf.Cos(angle) * 7f, Mathf.Sin(angle) * 7f);
                float height = Range(r, 2.6f, 3.8f);
                bool fallen = i == 5;
                Vector3 euler = fallen ? new Vector3(85f, angle * Mathf.Rad2Deg, 0f) : new Vector3(Range(r, -5f, 5f), -angle * Mathf.Rad2Deg, Range(r, -5f, 5f));
                Vector3 lift = fallen ? Vector3.up * 0.3f : Vector3.up * (height * 0.5f - 0.3f);
                Part(PrimitiveType.Cube, $"Stone {i + 1}", circle, spot + lift, euler, new Vector3(1.1f, height, 0.6f), m.Granite, true);
            }

            Vector3 centre = OnGround(s, 0f, 0f);
            Part(PrimitiveType.Cube, "Altar", circle, centre + Vector3.up * 0.25f, Vector3.zero, new Vector3(2.2f, 0.5f, 1.2f), m.Granite, true);
            Part(PrimitiveType.Cylinder, "Exit Glow", circle, centre + Vector3.up * 2.5f, Vector3.zero, new Vector3(1.2f, 2.5f, 1.2f), m.ExitGlow, false);

            // Ignore Raycast keeps the trigger out of the navmesh and the aim
            GameObject exit = new GameObject("Exit");
            exit.transform.SetParent(root.parent, false);
            exit.transform.localPosition = centre + Vector3.up * 1.2f;
            exit.layer = 2;
            SphereCollider trigger = exit.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.5f;
            exit.AddComponent<MoorExit>();
        }

        private static void DressHeatherFlats(Transform root, Shape s, Materials m, Random r)
        {
            Rocks(root, s, m, r, 7);
        }

        private static void DressTor(Transform root, Shape s, Materials m, Random r)
        {
            Transform tor = Group(root, "Tor");
            Vector2[] stacks = { new Vector2(0f, -1f), new Vector2(3f, 1.5f), new Vector2(-2.5f, 2f) };
            foreach (Vector2 stack in stacks)
            {
                Vector3 baseSpot = OnGround(s, stack.x, stack.y);
                float y = -0.4f;
                int layers = r.Next(3, 5);
                for (int i = 0; i < layers; i++)
                {
                    float width = Mathf.Lerp(3.2f, 1.6f, i / (float)layers) + Range(r, -0.3f, 0.3f);
                    float height = Range(r, 0.9f, 1.4f);
                    Part(PrimitiveType.Cube, "Slab", tor, baseSpot + new Vector3(Range(r, -0.3f, 0.3f), y + height * 0.5f, Range(r, -0.3f, 0.3f)),
                        new Vector3(0f, Range(r, -15f, 15f), Range(r, -4f, 4f)), new Vector3(width, height, width * 0.85f), m.Granite, true);
                    y += height * 0.95f;
                }
            }

            Rocks(root, s, m, r, 14);
        }

        private static void DressStream(Transform root, Shape s, Materials m, Random r)
        {
            const float level = StreamWaterLevel;
            WaterSurface(Group(root, "Stream"), s, m, level, new Rect(-Inner, -Inner, Inner * 2f, Inner * 2f), "Stream");

            // Clapper bridge of granite slabs laid end to end across the stream with posts under the middle
            Transform bridge = Group(root, "Clapper Bridge");
            CrossStream(StreamCourse[1], StreamCourse[2], out Vector2 centre, out Vector2 across);
            float heading = Mathf.Atan2(across.x, across.y) * Mathf.Rad2Deg;
            for (int i = -1; i <= 1; i++)
            {
                Vector2 spot = centre + across * (i * 2.9f);
                float y = Mathf.Max(level + 0.45f, s.MeshHeight(spot.x, spot.y) + 0.12f);
                Part(PrimitiveType.Cube, "Slab", bridge, new Vector3(spot.x, y, spot.y), new Vector3(0f, heading, 0f), new Vector3(1.4f, 0.25f, 3f), m.Granite, true);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 spot = centre + across * (side * 1.45f);
                float bottom = s.MeshHeight(spot.x, spot.y) - 0.2f;
                float top = level + 0.33f;
                Part(PrimitiveType.Cube, "Post", bridge, new Vector3(spot.x, (top + bottom) * 0.5f, spot.y), new Vector3(0f, heading, 0f), new Vector3(1f, top - bottom, 0.6f), m.Granite, true);
            }

            // Stepping stones across the upper stretch
            Transform steps = Group(root, "Stepping Stones");
            CrossStream(StreamCourse[2], StreamCourse[3], out Vector2 ford, out Vector2 over);
            for (int i = 0; i < 4; i++)
            {
                Vector2 spot = ford + over * Mathf.Lerp(-2.1f, 2.1f, i / 3f);

                // Each stone reaches from the stream bed to just above the water
                float bottom = s.MeshHeight(spot.x, spot.y) - 0.1f;
                float top = Mathf.Max(level + 0.12f, bottom + 0.3f);
                Part(PrimitiveType.Cylinder, "Stone", steps, new Vector3(spot.x, (top + bottom) * 0.5f, spot.y), Vector3.zero, new Vector3(0.8f, (top - bottom) * 0.5f, 0.8f), m.Granite, true);
            }
            Rocks(root, s, m, r, 4);
        }

        private static void DressBog(Transform root, Shape s, Materials m, Random r)
        {
            Transform bog = Group(root, "Bog");
            WaterSurface(bog, s, m, BogWaterLevel, new Rect(-7f, -7f, 18f, 18f), "Pond");
            Drape peat = new Drape(s);
            for (int i = 0; i < 9; i++)
            {
                float x = Range(r, -12f, 12f);
                float z = Range(r, -12f, 12f);
                if (Vector2.Distance(new Vector2(x, z), new Vector2(2f, 2f)) < 5.5f)
                {
                    continue;
                }

                float width = Range(r, 2f, 4.5f);
                peat.Disc(x, z, width * 0.5f, width * 0.5f * Range(r, 0.6f, 1f), Range(r, 0f, 180f));
            }

            peat.Save(bog, "Peat", m.Peat);

            Transform reeds = Group(root, "Reeds");
            for (int i = 0; i < 40; i++)
            {
                float angle = Range(r, 0f, Mathf.PI * 2f);
                float radius = Range(r, 4.2f, 6f);
                float x = 2f + Mathf.Cos(angle) * radius;
                float z = 2f + Mathf.Sin(angle) * radius;
                float height = Range(r, 0.8f, 1.6f);
                Part(PrimitiveType.Cylinder, "Reed", reeds, OnGround(s, x, z) + Vector3.up * (height * 0.5f), new Vector3(Range(r, -8f, 8f), 0f, Range(r, -8f, 8f)),
                    new Vector3(0.06f, height * 0.5f, 0.06f), m.Reed, false);
            }
        }

        private static void DressWallField(Transform root, Shape s, Materials m, Random r)
        {
            Transform walls = Group(root, "Dry Stone Walls");

            // Each wall is a run of 2 m blocks that follows the ground and leaves gateways open
            (Vector2 from, Vector2 to, float gapAt)[] runs =
            {
                (new Vector2(-14f, -6f), new Vector2(14f, -6f), 0.35f),
                (new Vector2(-2f, -6f), new Vector2(-2f, 14f), 0.6f),
                (new Vector2(-14f, 8f), new Vector2(-2f, 8f), -1f),
                (new Vector2(6f, -14f), new Vector2(6f, -6f), -1f)
            };

            foreach ((Vector2 from, Vector2 to, float gapAt) in runs)
            {
                float length = Vector2.Distance(from, to);
                int blocks = Mathf.CeilToInt(length / 2f);
                float angle = Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
                for (int i = 0; i < blocks; i++)
                {
                    float t = (i + 0.5f) / blocks;
                    if (gapAt >= 0f && Mathf.Abs(t - gapAt) < 1.6f / length)
                    {
                        continue;
                    }

                    Vector2 spot = Vector2.Lerp(from, to, t);
                    float height = Range(r, 0.95f, 1.2f);
                    Part(PrimitiveType.Cube, "Wall", walls, OnGround(s, spot.x, spot.y) + Vector3.up * (height * 0.5f - 0.1f),
                        new Vector3(0f, angle + Range(r, -2f, 2f), 0f), new Vector3(0.75f, height, length / blocks + 0.05f), m.StoneWall, true);
                }
            }
            Rocks(root, s, m, r, 3);
        }

        private static void DressSunkenPath(Transform root, Shape s, Materials m, Random r)
        {
            Drape track = new Drape(s);
            track.Ribbon(1.8f, PathCourse);
            track.Save(Group(root, "Path"), "Track", m.Peat);

            // A roofless chapel with broken walls
            Transform ruin = Group(root, "Ruin");
            Vector3 floor = OnGround(s, -6f, 8f);
            (Vector3 offset, Vector3 size)[] walls =
            {
                (new Vector3(0f, 0f, 4f), new Vector3(6f, 3.2f, 0.7f)),
                (new Vector3(-3f, 0f, 0f), new Vector3(0.7f, 2.2f, 8f)),
                (new Vector3(3f, 0f, 1.8f), new Vector3(0.7f, 1.4f, 4.4f)),
                (new Vector3(-1.6f, 0f, -4f), new Vector3(2.8f, 1.8f, 0.7f))
            };

            foreach ((Vector3 offset, Vector3 size) in walls)
            {
                Part(PrimitiveType.Cube, "Ruin Wall", ruin, floor + offset + Vector3.up * (size.y * 0.5f - 0.2f), Vector3.zero, size, m.StoneWall, true);
            }

            Part(PrimitiveType.Cube, "Fallen Block", ruin, floor + new Vector3(2f, 0.2f, -3f), new Vector3(10f, 30f, 6f), new Vector3(1.4f, 0.7f, 1f), m.StoneWall, true);
            Rocks(root, s, m, r, 3);
        }

        // Helpers

        private static void Rocks(Transform root, Shape s, Materials m, Random r, int count)
        {
            Transform group = Group(root, "Rocks");
            for (int i = 0; i < count; i++)
            {
                float x = Range(r, -Inner, Inner);
                float z = Range(r, -Inner, Inner);
                float size = Range(r, 0.6f, 1.8f);
                Part(PrimitiveType.Cube, "Rock", group, OnGround(s, x, z) + Vector3.up * (size * 0.25f),
                    new Vector3(Range(r, -25f, 25f), Range(r, 0f, 90f), Range(r, -25f, 25f)), new Vector3(size, size * Range(r, 0.6f, 0.9f), size * Range(r, 0.8f, 1.2f)), m.Granite, true);
            }
        }

        private const float StreamWaterLevel = -0.45f;
        private const float BogWaterLevel = -1.05f;
        private const float WaterStep = 0.5f;

        // A flat sheet at the water line only over ground that dips below it, so water always sits in its hollow
        private static void WaterSurface(Transform parent, Shape s, Materials m, float level, Rect area, string label)
        {
            int cellsX = Mathf.CeilToInt(area.width / WaterStep);
            int cellsZ = Mathf.CeilToInt(area.height / WaterStep);
            Dictionary<int, int> lookup = new Dictionary<int, int>();
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            int Vertex(int i, int j)
            {
                int key = j * (cellsX + 1) + i;
                if (!lookup.TryGetValue(key, out int index))
                {
                    index = vertices.Count;
                    vertices.Add(new Vector3(area.xMin + i * WaterStep, level, area.yMin + j * WaterStep));
                    lookup[key] = index;
                }

                return index;
            }

            for (int j = 0; j < cellsZ; j++)
            {
                for (int i = 0; i < cellsX; i++)
                {
                    float x = area.xMin + i * WaterStep;
                    float z = area.yMin + j * WaterStep;
                    float lowest = Mathf.Min(
                        Mathf.Min(s.MeshHeight(x, z), s.MeshHeight(x + WaterStep, z)),
                        Mathf.Min(s.MeshHeight(x, z + WaterStep), s.MeshHeight(x + WaterStep, z + WaterStep)));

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

            SaveSurface(parent, $"{label} Water", vertices, triangles, m.Water, $"{building}{label}Water");
        }

        // Builds decals whose every vertex sits on the ground triangles
        private class Drape
        {
            private readonly Shape shape;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public Drape(Shape shape)
            {
                this.shape = shape;
            }

            private int Add(float x, float z)
            {
                vertices.Add(new Vector3(x, shape.MeshHeight(x, z) + DecalLift, z));
                return vertices.Count - 1;
            }

            // An oval patch made of rings so it bends over bumps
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

            // A strip along a line sampled every half metre with a centre row so it follows the dip of a track
            public void Ribbon(float width, params Vector2[] points)
            {
                List<Vector2> samples = new List<Vector2>();
                for (int i = 0; i < points.Length - 1; i++)
                {
                    int steps = Mathf.CeilToInt(Vector2.Distance(points[i], points[i + 1]) / 0.5f);
                    for (int k = 0; k < steps; k++)
                    {
                        samples.Add(Vector2.Lerp(points[i], points[i + 1], k / (float)steps));
                    }
                }

                samples.Add(points[points.Length - 1]);
                samples.RemoveAll(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > Inner);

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

            public void Save(Transform parent, string label, Material material)
            {
                SaveSurface(parent, label, vertices, triangles, material, $"{building}{label}");
            }
        }

        // Faces are flipped to point up whichever way they were wound
        private static void SaveSurface(Transform parent, string objectName, List<Vector3> vertices, List<int> triangles, Material material, string assetName)
        {
            for (int t = 0; t < triangles.Count; t += 3)
            {
                Vector3 a = vertices[triangles[t]];
                Vector3 normal = Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a);
                if (normal.y < 0f)
                {
                    (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                }
            }

            Mesh mesh = new Mesh { name = assetName, vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            Vector2[] uvs = new Vector2[vertices.Count];
            for (int i = 0; i < uvs.Length; i++)
            {
                uvs[i] = new Vector2(vertices[i].x, vertices[i].z) * 0.25f;
            }

            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{MeshFolder}/{assetName}.asset");

            GameObject surface = new GameObject(objectName);
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.isStatic = true;
        }

        private static Vector3 OnGround(Shape s, float x, float z) => new Vector3(x, s.Height(x, z), z);

        // Midpoint of a stream stretch and the direction straight across it
        private static void CrossStream(Vector2 a, Vector2 b, out Vector2 centre, out Vector2 across)
        {
            centre = (a + b) * 0.5f;
            Vector2 along = (b - a).normalized;
            across = new Vector2(-along.y, along.x);
        }

        private static float Range(Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        private static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material, bool solid)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            if (!solid)
            {
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }

            Transform transform = part.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localRotation = Quaternion.Euler(euler);
            transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.isStatic = true;
            return transform;
        }

        // Unit triangular prism with its ridge along x and flat shaded faces
        private static Mesh EnsureRoofMesh()
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(RoofMeshPath);
            if (existing != null)
            {
                return existing;
            }

            Vector3 frontLeft = new Vector3(-0.5f, 0f, -0.5f);
            Vector3 frontRight = new Vector3(0.5f, 0f, -0.5f);
            Vector3 backLeft = new Vector3(-0.5f, 0f, 0.5f);
            Vector3 backRight = new Vector3(0.5f, 0f, 0.5f);
            Vector3 ridgeLeft = new Vector3(-0.5f, 1f, 0f);
            Vector3 ridgeRight = new Vector3(0.5f, 1f, 0f);

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            void Face(params Vector3[] corners)
            {
                int first = vertices.Count;
                vertices.AddRange(corners);
                for (int i = 1; i < corners.Length - 1; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + i);
                    triangles.Add(first + i + 1);
                }
            }

            Face(frontLeft, ridgeLeft, ridgeRight, frontRight);
            Face(backRight, ridgeRight, ridgeLeft, backLeft);
            Face(backLeft, ridgeLeft, frontLeft);
            Face(frontRight, ridgeRight, backRight);
            Face(frontLeft, frontRight, backRight, backLeft);

            Mesh mesh = new Mesh { name = "MoorRoofPrism", vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, RoofMeshPath);
            return mesh;
        }

        // Terrain layers material and the profile the generator reads to raise the mountains
        private static void EnsureMountainProfile()
        {
            MountainProfile profile = AssetDatabase.LoadAssetAtPath<MountainProfile>(MountainProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<MountainProfile>();
                AssetDatabase.CreateAsset(profile, MountainProfilePath);
            }

            if (profile.grass == null)
            {
                profile.grass = EnsureLayer("MoorTerrainGrass", new Color(0.42f, 0.46f, 0.27f), new Color(0.36f, 0.42f, 0.22f));
            }

            if (profile.heath == null)
            {
                profile.heath = EnsureLayer("MoorTerrainHeath", new Color(0.4f, 0.32f, 0.27f), new Color(0.45f, 0.3f, 0.36f));
            }

            if (profile.rock == null)
            {
                profile.rock = EnsureLayer("MoorTerrainRock", new Color(0.5f, 0.5f, 0.48f), new Color(0.4f, 0.4f, 0.4f));
            }

            if (profile.terrainMaterial == null)
            {
                string path = $"{TerrainFolder}/MoorTerrain.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Shader shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (material == null && shader != null)
                {
                    material = new Material(shader) { name = "MoorTerrain" };
                    AssetDatabase.CreateAsset(material, path);
                }

                profile.terrainMaterial = material;
            }

            EditorUtility.SetDirty(profile);
        }

        // A small mottled texture so the layer is not one flat colour
        private static TerrainLayer EnsureLayer(string name, Color a, Color b)
        {
            string layerPath = $"{TerrainFolder}/{name}.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer != null)
            {
                return layer;
            }

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name + "Texture", wrapMode = TextureWrapMode.Repeat };
            Random noise = new Random(name.Length * 7919);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float t = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.7f + (float)noise.NextDouble() * 0.3f;
                    // Terrain reads alpha as smoothness so keep it low for matte ground
                    Color colour = Color.Lerp(a, b, t);
                    colour.a = 0.06f;
                    texture.SetPixel(x, y, colour);
                }
            }

            texture.Apply();
            AssetDatabase.CreateAsset(texture, $"{TerrainFolder}/{name}Texture.asset");

            layer = new TerrainLayer { name = name, diffuseTexture = texture, tileSize = new Vector2(6f, 6f) };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }

        private class Materials
        {
            public Material Grass;
            public Material Granite;
            public Material Water;
            public Material Peat;
            public Material Reed;
            public Material StoneWall;
            public Material Wood;
            public Material Thatch;
            public Material Fire;
            public Material ExitGlow;
        }

        private static Materials EnsureMaterials()
        {
            return new Materials
            {
                Grass = Lit("MoorGrass", new Color(0.42f, 0.46f, 0.27f), 0.1f),
                Granite = Lit("MoorGranite", new Color(0.52f, 0.52f, 0.5f), 0.2f),
                Water = Lit("MoorWater", new Color(0.2f, 0.32f, 0.4f), 0.92f),
                Peat = Lit("MoorPeat", new Color(0.2f, 0.15f, 0.1f), 0.35f),
                Reed = Lit("MoorReed", new Color(0.55f, 0.52f, 0.3f), 0.1f),
                StoneWall = Lit("MoorStoneWall", new Color(0.46f, 0.44f, 0.38f), 0.1f),
                Wood = Lit("MoorWood", new Color(0.33f, 0.22f, 0.13f), 0.2f),
                Thatch = Lit("MoorThatch", new Color(0.62f, 0.52f, 0.3f), 0.05f),
                Fire = Lit("MoorFire", new Color(1f, 0.55f, 0.15f), 0f, new Color(2.5f, 1.1f, 0.3f)),
                ExitGlow = Lit("MoorExitGlow", new Color(0.95f, 0.9f, 0.6f), 0f, new Color(1.6f, 1.4f, 0.7f))
            };
        }

        private static Material Lit(string name, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
