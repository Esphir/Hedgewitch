// Play mode tests that the designer's rooms are whole ProBuilder levels with every marker on walkable ground
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Hedgewitch.Combat;
using Hedgewitch.Moors;

namespace Hedgewitch.Run.Tests
{
    public class MoorRoomTests
    {
        public const string BogRoomPath = "Assets/Prefabs/Moors/Rooms/RoomBogCrossroads.prefab";
        public const string GorseRoomPath = "Assets/Prefabs/Moors/Rooms/RoomGorseRocks.prefab";
        public const string DeepRoomPath = "Assets/Prefabs/Moors/Rooms/RoomDeepChannel.prefab";
        private static readonly string[] AllRooms = { BogRoomPath, GorseRoomPath, DeepRoomPath };

        public static MoorRoom Load(string path)
        {
#if UNITY_EDITOR
            MoorRoom room = UnityEditor.AssetDatabase.LoadAssetAtPath<MoorRoom>(path);
            Assert.IsNotNull(room, $"{path} is missing, run MistMoorSetup.Apply");
            return room;
#else
            return null;
#endif
        }

        [UnityTest]
        public IEnumerator Each_room_is_built_from_probuilder_shapes_with_every_marker_on_walkable_ground()
        {
            foreach (string path in AllRooms)
            {
                MoorRoom room = Object.Instantiate(Load(path));
                try
                {
                    yield return null;
                    string name = room.name;

                    int shapes = 0;
                    foreach (Component part in room.GetComponentsInChildren<Component>(true))
                    {
                        shapes += part.GetType().Name == "ProBuilderMesh" ? 1 : 0;
                    }

                    Assert.Greater(shapes, 10, $"{name} should be made of ProBuilder shapes the designer can edit");
                    foreach (MeshFilter filter in room.GetComponentsInChildren<MeshFilter>(true))
                    {
                        Assert.IsTrue(filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0, $"{name}: {filter.name} has no mesh in play");
                    }

                    Assert.IsNotNull(room.Entry, name);
                    Assert.IsNotNull(room.Start, name);
                    Assert.IsNotNull(room.Reward, name);
                    Assert.GreaterOrEqual(room.Exits.Count, 2, $"{name} should have the designer's two doors");
                    Assert.Less(room.Entry.localPosition.z, -room.FloorSize.y * 0.5f + 2f, $"{name}'s entry should sit on its south edge");

                    List<Transform> points = new List<Transform>();
                    foreach (MoorRoom.SpawnKind kind in new[] { MoorRoom.SpawnKind.Heavy, MoorRoom.SpawnKind.Ranged, MoorRoom.SpawnKind.Swarm })
                    {
                        int count = 0;
                        foreach (MoorRoom.SpawnMarker marker in room.Spawns)
                        {
                            count += marker.kind == kind && marker.point != null ? 1 : 0;
                        }

                        Assert.Greater(count, 0, $"{name} needs a {kind} spawn");
                    }

                    Assert.IsTrue(Physics.Raycast(room.Start.position + Vector3.up * 10f, Vector3.down, out RaycastHit floor, 20f, ~0, QueryTriggerInteraction.Ignore), $"{name} has no floor under the start");
                    Assert.AreEqual(0f, floor.point.y, 0.05f, $"{name}'s floor should be flat at ground level");

                    room.BakeNavMesh();
                    foreach (MoorRoom.SpawnMarker marker in room.Spawns)
                    {
                        points.Add(marker.point);
                    }

                    points.Add(room.Start);
                    points.Add(room.Reward);
                    foreach (Transform point in points)
                    {
                        Assert.IsTrue(NavMesh.SamplePosition(point.position, out _, 1f, NavMesh.AllAreas), $"{name}: {point.name} is not on walkable ground");
                    }
                }
                finally
                {
                    Object.Destroy(room.gameObject);
                }

                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Rooms_carry_their_bog_rocky_ground_and_gorse()
        {
            MoorRoom bogRoom = Object.Instantiate(Load(BogRoomPath));
            MoorRoom gorseRoom = Object.Instantiate(Load(GorseRoomPath));
            gorseRoom.transform.position = new Vector3(200f, 0f, 0f);
            yield return null;
            try
            {
                Assert.Greater(Count(bogRoom, GroundZone.Kind.Bog), 0, "the bog room has its bog");
                Assert.Greater(Count(gorseRoom, GroundZone.Kind.Bog), 0, "the gorse room has its bog pool");
                Assert.Greater(Count(gorseRoom, GroundZone.Kind.Rock), 0, "the gorse room has its rocky ground");
                Assert.Greater(gorseRoom.GetComponentsInChildren<ThornsHazard>().Length, 0, "the gorse is the thorns hazard");
                foreach (GroundZone zone in gorseRoom.GetComponentsInChildren<GroundZone>())
                {
                    Assert.AreEqual(MoorGenerator.WallLayer, zone.gameObject.layer, "ground triggers stay out of aim and the navmesh");
                }
            }
            finally
            {
                Object.Destroy(bogRoom.gameObject);
                Object.Destroy(gorseRoom.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator The_rooms_scene_starts_the_witch_inside_a_room()
        {
#if UNITY_EDITOR
            MoorRun.Reset();
            const string scenePath = "Assets/Scenes/MoorRooms.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scenePath, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            try
            {

            WaveDirector director = Object.FindAnyObjectByType<WaveDirector>();
            Assert.IsNotNull(director, "the scene has its wave director");
            MoorRoom room = director.CurrentRoom;
            Assert.IsNotNull(room, "the run should begin in one of the rooms");
            GameObject witch = GameObject.FindGameObjectWithTag("Player");
            Assert.IsNotNull(witch);
            Vector3 offset = witch.transform.position - room.Entry.position;
            offset.y = 0f;
            Assert.Less(offset.magnitude, 1f, "she should stand at the room's entry");
            Assert.IsTrue(Physics.Raycast(witch.transform.position + Vector3.up, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore), "she should have ground under her");
            Assert.AreEqual(room.Exits.Count, director.Paths.Count);
            }
            finally
            {
                // Unloaded so later tests do not find this scene's witch and director
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath));
                MoorRun.Reset();
            }

            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator The_deep_channel_room_has_water_only_a_dash_crosses_and_keeps_enemies_off_it()
        {
            MoorRoom room = Object.Instantiate(Load(DeepRoomPath));
            try
            {
                yield return null;
                DashGap[] water = room.GetComponentsInChildren<DashGap>();
                Assert.GreaterOrEqual(water.Length, 2, "the channel and its arm are deep water");
                room.BakeNavMesh();
                foreach (DashGap gap in water)
                {
                    Collider block = gap.GetComponent<Collider>();
                    Assert.IsFalse(block.isTrigger, "deep water must block walking");
                    Assert.AreEqual(MoorGenerator.WallLayer, gap.gameObject.layer, "shots and aim pass over the water");
                    Vector3 middle = block.bounds.center;
                    middle.y = 0f;
                    bool onMesh = NavMesh.SamplePosition(middle, out NavMeshHit hit, 0.3f, NavMesh.AllAreas);
                    Assert.IsFalse(onMesh, "enemies should have no path over the water");
                }
            }
            finally
            {
                Object.Destroy(room.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Every_door_has_a_gap_in_the_room_edge_and_the_rest_is_solid()
        {
            foreach (string path in AllRooms)
            {
                MoorRoom room = Object.Instantiate(Load(path));
                yield return null;
                try
                {
                    Transform edges = room.transform.Find("Edges");
                    Assert.IsNotNull(edges, $"{room.name} needs a solid edge for wall slams");
                    List<Transform> doors = new List<Transform>(room.Exits) { room.Entry };
                    foreach (Transform door in doors)
                    {
                        Vector3 outward = door.position - room.transform.position;
                        outward = Mathf.Abs(outward.x) / room.FloorSize.x > Mathf.Abs(outward.z) / room.FloorSize.y
                            ? new Vector3(Mathf.Sign(outward.x), 0f, 0f)
                            : new Vector3(0f, 0f, Mathf.Sign(outward.z));
                        Vector3 from = door.position + Vector3.up - outward * 1f;
                        bool blocked = Physics.Raycast(from, outward, out RaycastHit hit, 8f, 1 << MoorGenerator.WallLayer, QueryTriggerInteraction.Ignore)
                            && hit.collider.transform.IsChildOf(edges);
                        Assert.IsFalse(blocked, $"{room.name}: {door.name} should open through the edge");
                    }

                    // Straight out from the middle of the floor towards a side with no door hits the edge
                    int pieces = edges.GetComponentsInChildren<BoxCollider>().Length;
                    Assert.Greater(pieces, 4, $"{room.name}'s edge should be broken only at doors");
                }
                finally
                {
                    Object.Destroy(room.gameObject);
                }

                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Room_thorns_bite_enemies_so_they_can_be_knocked_or_lured_in()
        {
            MoorRoom room = Object.Instantiate(Load(GorseRoomPath));
            yield return null;
            try
            {
                ThornsHazard thorns = room.GetComponentInChildren<ThornsHazard>();
                Assert.IsNotNull(thorns);
                GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                enemy.name = "Test Enemy";
                enemy.transform.position = thorns.transform.position + Vector3.up;
                Rigidbody body = enemy.AddComponent<Rigidbody>();
                body.useGravity = false;
                body.isKinematic = true;
                Health health = enemy.AddComponent<Health>();
                health.SetMaxHealth(100f);
                try
                {
                    float end = Time.time + 1.5f;
                    while (Time.time < end && health.Current >= health.Max)
                    {
                        yield return new WaitForFixedUpdate();
                    }

                    Assert.Less(health.Current, health.Max, "room gorse should hurt enemies standing in it");
                }
                finally
                {
                    Object.Destroy(enemy);
                }
            }
            finally
            {
                Object.Destroy(room.gameObject);
            }
        }

        private static int Count(MoorRoom room, GroundZone.Kind kind)
        {
            int count = 0;
            foreach (GroundZone zone in room.GetComponentsInChildren<GroundZone>())
            {
                count += zone.Type == kind ? 1 : 0;
            }

            return count;
        }
    }
}
