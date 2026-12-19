// Builds the designer's graybox rooms as ProBuilder prefabs with bog, rocky ground, gorse, deep water, standing stones and every marker, safe to rerun
using System.Collections.Generic;
using Hedgewitch.Combat;
using Hedgewitch.Moors;
using UnityEditor;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.ProBuilder;

namespace Hedgewitch.Run.EditorTools
{
    public static class MoorRoomBuilder
    {
        public const string RoomFolder = "Assets/Prefabs/Moors/Rooms";
        public const string BogCrossroadsPath = RoomFolder + "/RoomBogCrossroads.prefab";
        public const string GorseRocksPath = RoomFolder + "/RoomGorseRocks.prefab";
        public const string DeepChannelPath = RoomFolder + "/RoomDeepChannel.prefab";
        private const string MaterialFolder = "Assets/Prefabs/Moors/Materials";
        private const string ThornsPrefabPath = "Assets/Prefabs/Hazards/Thorns.prefab";

        // One graybox floor tile in metres, rooms stay near one screen so fights stay in view
        public const float Tile = 3f;

        // Rocky ground stays narrow enough to clear in one dash
        private const float MaxRockWidth = 2.75f;
        private const float MistMargin = 2.5f;
        private const float MistDepth = 4.5f;
        private const float ThornTile = 2f;

        // Solid edge just inside the mist so knockback slams enemies into it, with gaps at the doors
        private const float EdgeInset = 1.5f;
        private const float DoorGap = 8f;

        // Deep water blocks walking for everyone, only the witch's dash clears it
        private const float WaterBlockHeight = 1.2f;

        // Everything in a room in graybox tiles from the floor's middle, x east and z north, the witch comes in from the south
        private class Layout
        {
            public string Name;
            public Vector2 Tiles;
            public readonly List<Rect> Bogs = new List<Rect>();
            public readonly List<Rect> Rocks = new List<Rect>();
            public readonly List<Rect> Gorse = new List<Rect>();
            public readonly List<Rect> Water = new List<Rect>();
            public readonly List<Vector3> Stones = new List<Vector3>();
            public readonly List<Vector3> Slabs = new List<Vector3>();
            public readonly List<Vector2> Posts = new List<Vector2>();
            public Vector2 Stump;
            public Vector2 Reward;
            public Vector2 Entry;
            public Vector2 Start;
            public Vector2 Facing;
            public readonly List<Vector2> Exits = new List<Vector2>();
            public readonly List<Vector2> Heavy = new List<Vector2>();
            public readonly List<Vector2> Ranged = new List<Vector2>();
            public readonly List<Vector2> Swarm = new List<Vector2>();
        }

        private class Kit
        {
            public Material Grass;
            public Material Bog;
            public Material Bank;
            public Material Scree;
            public Material Granite;
            public Material Wood;
            public Material Reed;
            public Material Deep;
            public GameObject Thorns;
        }

        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(RoomFolder))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs/Moors", "Rooms");
            }

            Kit kit = LoadKit();
            Build(BogCrossroads(), BogCrossroadsPath, kit);
            Build(GorseRocks(), GorseRocksPath, kit);
            Build(DeepChannel(), DeepChannelPath, kit);
            AssetDatabase.SaveAssets();
            Debug.Log("[Rooms] Built the graybox rooms.");
        }

        // First graybox, a bog channel bending round two standing stones
        private static Layout BogCrossroads()
        {
            Layout room = new Layout { Name = "RoomBogCrossroads", Tiles = new Vector2(12f, 10f) };

            // The bog splits the entry side from the reward and north door, wade slowly or dash over
            room.Bogs.Add(Centred(-0.4f, 1f, 7.2f, 1.2f));

            // Its arm wraps the heavy spawn so the Bruiser can be knocked in and slowed
            room.Bogs.Add(Centred(2.25f, -0.9f, 1.5f, 2.6f));

            // Thorns close the walk round the bog's west end and catch wolves charging south
            room.Gorse.Add(Centred(-5f, 1f, 2f, 0.7f));

            // Loose rock behind the east Clerk so it trips when it runs from her
            room.Rocks.Add(Centred(5.4f, 1.6f, 0.9f, 3.2f));

            room.Stones.Add(new Vector3(1.6f, 2.6f, 3.6f));
            room.Stones.Add(new Vector3(3.8f, -0.6f, 3.2f));
            room.Posts.Add(new Vector2(-2.4f, -1.6f));
            room.Stump = new Vector2(-0.4f, 3.6f);
            room.Reward = new Vector2(-0.3f, 2.8f);
            room.Heavy.Add(new Vector2(0.4f, -0.6f));
            room.Ranged.Add(new Vector2(0.6f, 3.9f));
            room.Ranged.Add(new Vector2(4.6f, 1.6f));
            room.Swarm.Add(new Vector2(-4.9f, 2.4f));
            room.Swarm.Add(new Vector2(4.6f, -2.2f));
            room.Entry = new Vector2(-3.6f, -4.7f);
            room.Start = new Vector2(-3.2f, -3f);
            room.Facing = new Vector2(1f, 0.6f);
            room.Exits.Add(new Vector2(-6f, 3.4f));
            room.Exits.Add(new Vector2(2.6f, 5f));
            return room;
        }

        // Second graybox, a bog pool behind gorse with a wall of rocky ground across the east side
        private static Layout GorseRocks()
        {
            Layout room = new Layout { Name = "RoomGorseRocks", Tiles = new Vector2(10f, 10f) };

            // The west Clerk is pinned between the bog pool and the gorse so running away hurts or slows it
            room.Bogs.Add(Centred(-3f, 0.4f, 2f, 1.8f));
            room.Gorse.Add(Centred(-2.6f, -2f, 2.4f, 1.2f));

            // Rock walls off the east Clerk, dash across or go round by the south gap the wolves funnel through
            room.Rocks.Add(Centred(2.5f, 0.3f, 0.9f, 6.6f));

            // Thorns under the slab so a knockback north lands enemies in them or slams them into the stone
            room.Gorse.Add(Centred(-0.6f, 2.4f, 2f, 0.7f));

            room.Stones.Add(new Vector3(-1.6f, 0.6f, 3.4f));
            room.Stones.Add(new Vector3(0.8f, 1.6f, 3f));
            room.Slabs.Add(new Vector3(-0.6f, 3.2f, 10f));
            room.Posts.Add(new Vector2(1f, -2.3f));
            room.Stump = new Vector2(-3f, 3.8f);
            room.Reward = new Vector2(-2.4f, 3f);
            room.Heavy.Add(new Vector2(0f, -0.4f));
            room.Ranged.Add(new Vector2(-4.3f, -0.9f));
            room.Ranged.Add(new Vector2(1.9f, 3.9f));
            room.Ranged.Add(new Vector2(4.1f, 2.6f));
            room.Swarm.Add(new Vector2(-4.2f, 3.7f));
            room.Swarm.Add(new Vector2(3.9f, -3.6f));
            room.Entry = new Vector2(-0.4f, -4.7f);
            room.Start = new Vector2(0f, -3.3f);
            room.Facing = new Vector2(0.3f, 1f);
            room.Exits.Add(new Vector2(-5f, 2f));
            room.Exits.Add(new Vector2(-2.2f, 5f));
            return room;
        }

        // Third graybox, deep water bending round the heavy spawn that only a dash can cross
        private static Layout DeepChannel()
        {
            Layout room = new Layout { Name = "RoomDeepChannel", Tiles = new Vector2(12f, 10f) };

            // The channel cuts the entry side off from the reward, the north doors and the east
            room.Water.Add(Centred(0.1f, 2f, 6.6f, 0.9f));
            room.Water.Add(Centred(2.95f, -0.375f, 0.9f, 3.85f));

            // Each way round the channel costs something, loose rock to the west and bog to the south east
            room.Rocks.Add(Centred(-4.6f, 2f, 2.8f, 0.9f));
            room.Bogs.Add(Centred(3f, -3.65f, 1.2f, 2.7f));

            // Thorns behind the north Clerk so it backs into them when she lands across the water
            room.Gorse.Add(Centred(0.9f, 4.6f, 1.8f, 0.6f));

            room.Stones.Add(new Vector3(1.9f, 3f, 3.6f));
            room.Stones.Add(new Vector3(4f, -0.3f, 3.2f));
            room.Posts.Add(new Vector2(-2.4f, -1.4f));
            room.Stump = new Vector2(-0.7f, 4.3f);
            room.Reward = new Vector2(-0.6f, 3.4f);

            // The Bruiser starts in the channel's elbow where knockback slams it into the water's edge
            room.Heavy.Add(new Vector2(1.3f, 0.4f));
            room.Ranged.Add(new Vector2(0.4f, 4.1f));
            room.Ranged.Add(new Vector2(4.9f, 1.4f));
            room.Swarm.Add(new Vector2(-4.7f, 0.6f));
            room.Swarm.Add(new Vector2(4.9f, -1.2f));
            room.Entry = new Vector2(-4.8f, -4.7f);
            room.Start = new Vector2(-3.6f, -2.6f);
            room.Facing = new Vector2(1f, 0.3f);
            room.Exits.Add(new Vector2(-4.2f, 5f));
            room.Exits.Add(new Vector2(2.6f, 5f));
            return room;
        }

        private static Rect Centred(float x, float z, float width, float depth)
        {
            return new Rect(x - width * 0.5f, z - depth * 0.5f, width, depth);
        }

        private static Kit LoadKit()
        {
            return new Kit
            {
                Grass = LoadMaterial("MoorGrass"),
                Bank = LoadMaterial("MoorPeat"),
                Granite = LoadMaterial("MoorGranite"),
                Wood = LoadMaterial("MoorWood"),
                Reed = LoadMaterial("MoorReed"),
                Bog = EnsureMaterial("RoomBog", new Color(0.11f, 0.15f, 0.12f), 0.85f),
                Scree = EnsureMaterial("RoomScree", new Color(0.13f, 0.12f, 0.12f), 0.08f),
                Deep = EnsureMaterial("RoomDeepWater", new Color(0.03f, 0.07f, 0.09f), 0.95f),
                Thorns = AssetDatabase.LoadAssetAtPath<GameObject>(ThornsPrefabPath)
            };
        }

        private static Material LoadMaterial(string materialName)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{materialName}.mat");
            if (material == null)
            {
                Debug.LogWarning($"[Rooms] {materialName} is missing from {MaterialFolder}.");
            }

            return material;
        }

        private static Material EnsureMaterial(string materialName, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Build(Layout layout, string path, Kit kit)
        {
            GameObject root = new GameObject(layout.Name);
            try
            {
                System.Random random = new System.Random(layout.Name.GetHashCode());
                Vector2 floor = layout.Tiles * Tile;
                Vector2 mist = floor + Vector2.one * (MistMargin * 2f);

                // Grass runs a little past the mist's thickest edge so the ground never ends in view
                Vector2 groundSize = mist + Vector2.one * 3f;
                ProBuilderMesh ground = Plane("Ground", root.transform, Vector3.zero, groundSize, kit.Grass);
                BoxCollider groundCollider = ground.gameObject.AddComponent<BoxCollider>();
                groundCollider.size = new Vector3(groundSize.x, 1f, groundSize.y);
                groundCollider.center = new Vector3(0f, -0.5f, 0f);

                Transform features = Group(root.transform, "Features");
                for (int i = 0; i < layout.Bogs.Count; i++)
                {
                    BuildBog(features, $"Bog {i + 1}", layout.Bogs[i], kit, random);
                }

                for (int i = 0; i < layout.Rocks.Count; i++)
                {
                    BuildRocks(features, $"Rocky Ground {i + 1}", layout.Rocks[i], kit, random);
                }

                for (int i = 0; i < layout.Gorse.Count; i++)
                {
                    BuildGorse(features, $"Gorse {i + 1}", layout.Gorse[i], kit, random);
                }

                for (int i = 0; i < layout.Water.Count; i++)
                {
                    BuildWater(features, $"Deep Water {i + 1}", layout.Water[i], layout.Water, kit);
                }

                for (int i = 0; i < layout.Stones.Count; i++)
                {
                    Vector3 stone = layout.Stones[i];
                    BuildStandingStone(features, $"Standing Stone {i + 1}", At(stone.x, stone.y), stone.z, kit, random);
                }

                for (int i = 0; i < layout.Slabs.Count; i++)
                {
                    Vector3 slab = layout.Slabs[i];
                    ProBuilderMesh block = Box($"Stone Slab {i + 1}", features, At(slab.x, slab.y) + Vector3.up * 0.35f, new Vector3(2.6f, 0.7f, 1.3f), kit.Granite);
                    block.transform.localRotation = Quaternion.Euler(0f, slab.z, 0f);
                    block.gameObject.AddComponent<BoxCollider>();
                }

                for (int i = 0; i < layout.Posts.Count; i++)
                {
                    ProBuilderMesh post = Cylinder($"Waymark Post {i + 1}", features, At(layout.Posts[i].x, layout.Posts[i].y) + Vector3.up * 0.9f, 0.35f, 1.8f, kit.Granite);
                    CapsuleCollider body = post.gameObject.AddComponent<CapsuleCollider>();
                    body.radius = 0.35f;
                    body.height = 1.8f;
                }

                ProBuilderMesh stump = Cylinder("Stump", features, At(layout.Stump.x, layout.Stump.y) + Vector3.up * 0.3f, 0.55f, 0.6f, kit.Wood);
                CapsuleCollider stumpBody = stump.gameObject.AddComponent<CapsuleCollider>();
                stumpBody.radius = 0.55f;
                stumpBody.height = 0.6f;

                Transform markers = Group(root.transform, "Markers");
                Transform entry = Marker(markers, "Entry", layout.Entry, Vector2.up);
                Transform start = Marker(markers, "Start", layout.Start, layout.Facing);
                Transform reward = Marker(markers, "Reward", layout.Reward, Vector2.up);
                List<Transform> exits = new List<Transform>();
                for (int i = 0; i < layout.Exits.Count; i++)
                {
                    exits.Add(Marker(markers, $"Exit {i + 1}", layout.Exits[i], Vector2.up));
                }

                List<MoorRoom.SpawnMarker> spawns = new List<MoorRoom.SpawnMarker>();
                AddSpawns(markers, "Heavy Spawn", MoorRoom.SpawnKind.Heavy, layout.Heavy, spawns);
                AddSpawns(markers, "Ranged Spawn", MoorRoom.SpawnKind.Ranged, layout.Ranged, spawns);
                AddSpawns(markers, "Swarm Spawn", MoorRoom.SpawnKind.Swarm, layout.Swarm, spawns);

                BuildWalls(root.transform, mist);
                List<Vector2> doors = new List<Vector2>(layout.Exits) { layout.Entry };
                BuildEdges(root.transform, floor, doors);

                MoorRoom room = root.AddComponent<MoorRoom>();
                room.EditorConfigure(floor, MistMargin, MistDepth, entry, start, reward, exits, spawns);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Dark still water in a muddy bank with reeds along it, slowing the witch while she wades
        private static void BuildBog(Transform parent, string bogName, Rect tiles, Kit kit, System.Random random)
        {
            Transform bog = Group(parent, bogName);
            Vector2 size = tiles.size * Tile;
            Vector3 middle = At(tiles.center.x, tiles.center.y);
            bog.localPosition = middle;
            Plane("Bank", bog, Vector3.up * 0.015f, size + Vector2.one * 0.8f, kit.Bank);
            Plane("Water", bog, Vector3.up * 0.03f, size, kit.Bog);

            // Reed clumps round the edge, more for longer banks
            Vector2 half = size * 0.5f - Vector2.one * 0.3f;
            int clumps = Mathf.Max(2, Mathf.RoundToInt((size.x + size.y) / 8f));
            for (int i = 0; i < clumps; i++)
            {
                float along = Range(random, -1f, 1f);
                int edge = random.Next(4);
                Vector3 spot = edge == 0 ? new Vector3(along * half.x, 0f, half.y)
                    : edge == 1 ? new Vector3(along * half.x, 0f, -half.y)
                    : edge == 2 ? new Vector3(half.x, 0f, along * half.y)
                    : new Vector3(-half.x, 0f, along * half.y);
                Reeds(bog, spot, kit, random);
            }
            Zone(bog, GroundZone.Kind.Bog, size);
        }

        // Dark scree strewn with loose stones that trip the witch unless she dashes over
        private static void BuildRocks(Transform parent, string rockName, Rect tiles, Kit kit, System.Random random)
        {
            Transform rocks = Group(parent, rockName);
            Vector2 size = tiles.size * Tile;
            if (size.x < size.y)
            {
                size.x = Mathf.Min(size.x, MaxRockWidth);
            }
            else
            {
                size.y = Mathf.Min(size.y, MaxRockWidth);
            }

            rocks.localPosition = At(tiles.center.x, tiles.center.y);
            Plane("Scree", rocks, Vector3.up * 0.02f, size, kit.Scree);

            int count = Mathf.RoundToInt(size.x * size.y * 1.6f);
            for (int i = 0; i < count; i++)
            {
                float scale = Range(random, 0.15f, 0.45f);
                Vector3 spot = new Vector3(Range(random, -0.5f, 0.5f) * (size.x - 0.3f), scale * 0.25f, Range(random, -0.5f, 0.5f) * (size.y - 0.3f));
                ProBuilderMesh stone = Box($"Stone {i + 1}", rocks, spot, new Vector3(scale, scale * Range(random, 0.5f, 0.9f), scale * Range(random, 0.7f, 1.2f)), kit.Granite);
                stone.transform.localRotation = Quaternion.Euler(Range(random, -20f, 20f), Range(random, 0f, 360f), Range(random, -20f, 20f));
            }

            Zone(rocks, GroundZone.Kind.Rock, size);
        }

        // Thorn tiles laid over the patch, each turned a random quarter so the bramble does not repeat in rows
        private static void BuildGorse(Transform parent, string gorseName, Rect tiles, Kit kit, System.Random random)
        {
            Transform gorse = Group(parent, gorseName);
            Vector2 size = tiles.size * Tile;
            gorse.localPosition = At(tiles.center.x, tiles.center.y);
            if (kit.Thorns == null)
            {
                Debug.LogWarning($"[Rooms] {ThornsPrefabPath} is missing so {gorseName} is left empty.");
                return;
            }

            int across = Mathf.Max(1, Mathf.RoundToInt(size.x / ThornTile));
            int deep = Mathf.Max(1, Mathf.RoundToInt(size.y / ThornTile));
            for (int x = 0; x < across; x++)
            {
                for (int z = 0; z < deep; z++)
                {
                    GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(kit.Thorns, gorse);
                    tile.name = $"Thorns {x * deep + z + 1}";
                    tile.transform.localPosition = new Vector3((x - (across - 1) * 0.5f) * ThornTile, 0f, (z - (deep - 1) * 0.5f) * ThornTile);
                    tile.transform.localRotation = Quaternion.Euler(0f, 90f * random.Next(4), 0f);

                    // Room gorse bites enemies too so the witch can knock or lure them in
                    foreach (ThornsHazard thorns in tile.GetComponentsInChildren<ThornsHazard>(true))
                    {
                        SerializedObject settings = new SerializedObject(thorns);
                        settings.FindProperty("hurtEnemies").boolValue = true;
                        settings.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
        }

        // Sunken black water in a stone rim, a solid block over it stops walking and the dash ghosts through it
        private static void BuildWater(Transform parent, string waterName, Rect tiles, List<Rect> allWater, Kit kit)
        {
            Transform water = Group(parent, waterName);
            Vector2 size = tiles.size * Tile;
            water.localPosition = At(tiles.center.x, tiles.center.y);

            Plane("Water", water, Vector3.up * 0.02f, size, kit.Deep);
            WaterRims(water, tiles, allWater, kit);

            // On Ignore Raycast so shots and aim pass over
            GameObject block = new GameObject("Deep Water Block") { layer = MoorGenerator.WallLayer };
            block.transform.SetParent(water, false);
            BoxCollider solid = block.AddComponent<BoxCollider>();
            solid.size = new Vector3(size.x, WaterBlockHeight, size.y);
            solid.center = new Vector3(0f, WaterBlockHeight * 0.5f, 0f);
            block.AddComponent<DashGap>();

            // On the default layer since the room's bake skips Ignore Raycast and anything on it
            GameObject keepOffHost = new GameObject("Keep Enemies Off");
            keepOffHost.transform.SetParent(water, false);
            NavMeshModifierVolume keepOff = keepOffHost.AddComponent<NavMeshModifierVolume>();
            keepOff.size = new Vector3(size.x + 0.4f, 2f, size.y + 0.4f);
            keepOff.center = new Vector3(0f, 1f, 0f);
            keepOff.area = 1;
        }

        // Stone rim round the water, left open wherever another stretch of water joins on
        private static void WaterRims(Transform water, Rect tiles, List<Rect> allWater, Kit kit)
        {
            const float rim = 0.35f;
            const float touch = 0.02f;
            Rect r = new Rect(tiles.position * Tile, tiles.size * Tile);
            Vector3 centre = new Vector3(r.center.x, 0f, r.center.y);
            List<Rect> others = new List<Rect>();
            foreach (Rect other in allWater)
            {
                if (other != tiles)
                {
                    others.Add(new Rect(other.position * Tile, other.size * Tile));
                }
            }

            // North and south rims run along x, east and west along z
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float line = side == 0 ? r.yMax : side == 1 ? r.yMin : side == 2 ? r.xMax : r.xMin;
                float outward = side == 0 || side == 2 ? 1f : -1f;
                List<Vector2> spans = new List<Vector2>
                {
                    alongX ? new Vector2(r.xMin - rim, r.xMax + rim) : new Vector2(r.yMin, r.yMax)
                };

                foreach (Rect other in others)
                {
                    float near = alongX ? other.yMin : other.xMin;
                    float far = alongX ? other.yMax : other.xMax;
                    bool joins = outward > 0f ? near <= line + touch && far > line + touch : far >= line - touch && near < line - touch;
                    if (joins)
                    {
                        spans = Cut(spans, alongX ? other.xMin : other.yMin, alongX ? other.xMax : other.yMax);
                    }
                }

                int piece = 0;
                foreach (Vector2 span in spans)
                {
                    float length = span.y - span.x;
                    if (length < 0.05f)
                    {
                        continue;
                    }

                    float mid = (span.x + span.y) * 0.5f;
                    float offset = line + outward * rim * 0.5f;
                    Vector3 spot = alongX ? new Vector3(mid, 0.08f, offset) : new Vector3(offset, 0.08f, mid);
                    Vector3 extent = alongX ? new Vector3(length, 0.16f, rim) : new Vector3(rim, 0.16f, length);
                    Box($"Rim {side + 1}.{++piece}", water, spot - centre, extent, kit.Granite);
                }
            }
        }

        // Spans with the stretch from a to b taken out
        private static List<Vector2> Cut(List<Vector2> spans, float a, float b)
        {
            List<Vector2> kept = new List<Vector2>();
            foreach (Vector2 span in spans)
            {
                if (b <= span.x || a >= span.y)
                {
                    kept.Add(span);
                    continue;
                }

                if (a > span.x)
                {
                    kept.Add(new Vector2(span.x, a));
                }

                if (b < span.y)
                {
                    kept.Add(new Vector2(b, span.y));
                }
            }

            return kept;
        }

        // Solid room edge a little into the mist with a gap at every door, for wall slams
        private static void BuildEdges(Transform root, Vector2 floor, List<Vector2> doors)
        {
            Transform edges = Group(root, "Edges");
            Vector2 half = floor * 0.5f + Vector2.one * EdgeInset;
            List<float> north = new List<float>();
            List<float> south = new List<float>();
            List<float> east = new List<float>();
            List<float> west = new List<float>();
            foreach (Vector2 door in doors)
            {
                Vector2 spot = door * Tile;
                float toNorth = floor.y * 0.5f - spot.y;
                float toSouth = spot.y + floor.y * 0.5f;
                float toEast = floor.x * 0.5f - spot.x;
                float toWest = spot.x + floor.x * 0.5f;
                float nearest = Mathf.Min(Mathf.Min(toNorth, toSouth), Mathf.Min(toEast, toWest));
                if (nearest == toNorth) north.Add(spot.x);
                else if (nearest == toSouth) south.Add(spot.x);
                else if (nearest == toEast) east.Add(spot.y);
                else west.Add(spot.y);
            }

            EdgeRun(edges, "North", north, half.x, p => new Vector3(p, 0f, half.y), true);
            EdgeRun(edges, "South", south, half.x, p => new Vector3(p, 0f, -half.y), true);
            EdgeRun(edges, "East", east, half.y, p => new Vector3(half.x, 0f, p), false);
            EdgeRun(edges, "West", west, half.y, p => new Vector3(-half.x, 0f, p), false);
        }

        // Lays wall pieces along one side from -reach to reach leaving a door wide gap round each door
        private static void EdgeRun(Transform parent, string side, List<float> gaps, float reach, System.Func<float, Vector3> place, bool alongX)
        {
            gaps.Sort();
            float from = -reach;
            int piece = 0;
            foreach (float gap in gaps)
            {
                EdgePiece(parent, $"Edge {side} {++piece}", from, gap - DoorGap * 0.5f, place, alongX);
                from = gap + DoorGap * 0.5f;
            }

            EdgePiece(parent, $"Edge {side} {++piece}", from, reach, place, alongX);
        }

        private static void EdgePiece(Transform parent, string pieceName, float from, float to, System.Func<float, Vector3> place, bool alongX)
        {
            float length = to - from;
            if (length < 0.2f)
            {
                return;
            }

            const float thick = 1f;
            const float tall = 3f;
            GameObject piece = new GameObject(pieceName) { layer = MoorGenerator.WallLayer };
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = place((from + to) * 0.5f) + Vector3.up * (tall * 0.5f);
            piece.AddComponent<BoxCollider>().size = alongX ? new Vector3(length, tall, thick) : new Vector3(thick, tall, length);
        }

        // Tall granite stone narrowing to the top with a slight lean
        private static void BuildStandingStone(Transform parent, string stoneName, Vector3 spot, float height, Kit kit, System.Random random)
        {
            ProBuilderMesh stone = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(1.3f, height, 1f));
            Vector3[] positions = new Vector3[stone.positions.Count];
            stone.positions.CopyTo(positions, 0);
            for (int i = 0; i < positions.Length; i++)
            {
                if (positions[i].y > 0f)
                {
                    positions[i].x *= 0.6f;
                    positions[i].z *= 0.65f;
                }
            }

            stone.positions = positions;
            Finish(stone, stoneName, parent, spot + Vector3.up * height * 0.5f, kit.Granite);
            stone.transform.localRotation = Quaternion.Euler(Range(random, -3f, 3f), Range(random, 0f, 360f), Range(random, -3f, 3f));
            BoxCollider body = stone.gameObject.AddComponent<BoxCollider>();
            body.size = new Vector3(1.2f, height, 0.9f);
        }

        private static void Reeds(Transform parent, Vector3 spot, Kit kit, System.Random random)
        {
            for (int i = 0; i < 6; i++)
            {
                float tall = Range(random, 0.6f, 1.1f);
                Vector3 place = spot + new Vector3(Range(random, -0.4f, 0.4f), tall * 0.5f, Range(random, -0.4f, 0.4f));
                ProBuilderMesh reed = Box("Reed", parent, place, new Vector3(0.05f, tall, 0.05f), kit.Reed);
                reed.transform.localRotation = Quaternion.Euler(Range(random, -12f, 12f), 0f, Range(random, -12f, 12f));
            }
        }

        // Trigger on Ignore Raycast so it never blocks aim or shapes the navmesh
        private static void Zone(Transform parent, GroundZone.Kind kind, Vector2 size)
        {
            GameObject zone = new GameObject($"{kind} Zone") { layer = MoorGenerator.WallLayer };
            zone.transform.SetParent(parent, false);
            BoxCollider area = zone.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(size.x, 2f, size.y);
            area.center = new Vector3(0f, 1f, 0f);
            zone.AddComponent<GroundZone>().EditorConfigure(kind);
        }

        // Invisible walls just past the mist's thickest edge like the generated moor's
        private static void BuildWalls(Transform root, Vector2 mist)
        {
            Transform walls = Group(root, "Walls");
            const float thickness = 4f;
            const float gap = 0.5f;
            const float tall = 30f;
            float pushX = mist.x * 0.5f + gap + thickness * 0.5f;
            float pushZ = mist.y * 0.5f + gap + thickness * 0.5f;
            float spanX = mist.x + (gap + thickness) * 2f;
            float spanZ = mist.y + (gap + thickness) * 2f;
            Wall(walls, "Wall North", new Vector3(0f, 0f, pushZ), new Vector3(spanX, tall, thickness));
            Wall(walls, "Wall South", new Vector3(0f, 0f, -pushZ), new Vector3(spanX, tall, thickness));
            Wall(walls, "Wall East", new Vector3(pushX, 0f, 0f), new Vector3(thickness, tall, spanZ));
            Wall(walls, "Wall West", new Vector3(-pushX, 0f, 0f), new Vector3(thickness, tall, spanZ));
        }

        private static void Wall(Transform parent, string wallName, Vector3 centre, Vector3 size)
        {
            GameObject wall = new GameObject(wallName) { layer = MoorGenerator.WallLayer };
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = centre + Vector3.up * (size.y * 0.5f - 1f);
            wall.AddComponent<BoxCollider>().size = size;
        }

        private static void AddSpawns(Transform parent, string markerName, MoorRoom.SpawnKind kind, List<Vector2> spots, List<MoorRoom.SpawnMarker> spawns)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                Transform point = Marker(parent, $"{markerName} {i + 1}", spots[i], Vector2.up);
                spawns.Add(new MoorRoom.SpawnMarker { kind = kind, point = point });
            }
        }

        private static Transform Marker(Transform parent, string markerName, Vector2 tiles, Vector2 facing)
        {
            Transform marker = new GameObject(markerName).transform;
            marker.SetParent(parent, false);
            marker.localPosition = At(tiles.x, tiles.y);
            marker.localRotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.y).normalized);
            return marker;
        }

        private static Transform Group(Transform parent, string groupName)
        {
            Transform group = new GameObject(groupName).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static ProBuilderMesh Plane(string planeName, Transform parent, Vector3 spot, Vector2 size, Material material)
        {
            // ProBuilder lays an upward plane's width along z so the sizes go in swapped
            ProBuilderMesh plane = ShapeGenerator.GeneratePlane(PivotLocation.Center, size.y, size.x, 0, 0, Axis.Up);
            Finish(plane, planeName, parent, spot, material);
            return plane;
        }

        private static ProBuilderMesh Box(string boxName, Transform parent, Vector3 spot, Vector3 size, Material material)
        {
            ProBuilderMesh box = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            Finish(box, boxName, parent, spot, material);
            return box;
        }

        private static ProBuilderMesh Cylinder(string cylinderName, Transform parent, Vector3 spot, float radius, float height, Material material)
        {
            ProBuilderMesh cylinder = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 12, radius, height, 0);
            Finish(cylinder, cylinderName, parent, spot, material);
            return cylinder;
        }

        private static void Finish(ProBuilderMesh shape, string shapeName, Transform parent, Vector3 spot, Material material)
        {
            shape.gameObject.name = shapeName;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = spot;
            shape.SetMaterial(shape.faces, material);
            shape.ToMesh();
            shape.Refresh();
        }

        private static Vector3 At(float x, float z)
        {
            return new Vector3(x * Tile, 0f, z * Tile);
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
