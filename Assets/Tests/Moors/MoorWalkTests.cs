// Play mode test that the real player walks freely across a moor and only stops at solid things
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hedgewitch.Moors.Tests
{
    public class MoorWalkTests
    {
        private readonly List<Object> spawned = new List<Object>();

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

        [UnityTest]
        public IEnumerator ThePlayerStaysGroundedAndOnlyStopsAtSolidThings()
        {
#if UNITY_EDITOR
            ChunkDatabase database = UnityEditor.AssetDatabase.LoadAssetAtPath<ChunkDatabase>("Assets/Settings/Moors/MoorChunkDatabase.asset");
            MountainProfile mountains = UnityEditor.AssetDatabase.LoadAssetAtPath<MountainProfile>("Assets/Settings/Moors/MoorMountains.asset");
            GameObject view = new GameObject("Test Camera");
            spawned.Add(view);
            view.AddComponent<Camera>();
            view.AddComponent<AudioListener>();

            GameObject host = new GameObject("Test Moor");
            spawned.Add(host);
            host.SetActive(false);
            MoorGenerator generator = host.AddComponent<MoorGenerator>();
            generator.EditorConfigure(database, mountains, 5, 5, 40f, false);
            generator.EditorSetMountainPrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<MoorMountainRing>("Assets/Prefabs/Moors/MoorMountains.prefab"));
            host.SetActive(true);
            generator.Generate(42);

            GameObject player = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab"));
            spawned.Add(player);
            Rigidbody body = player.GetComponent<Rigidbody>();

            // The test steers the controller itself so no input device is needed
            System.Type type = System.Type.GetType("Hedgewitch.Vacuum.Demo.IsometricPlayerController, Hedgewitch.Vacuum");
            Component controller = player.GetComponent(type);
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo steer = type.GetField("planarInput", flags);
            FieldInfo grounded = type.GetField("grounded", flags);
            yield return null;
            type.GetField("input", flags).SetValue(controller, null);

            int frames = 0;
            int groundedFrames = 0;
            System.Random random = new System.Random(3);
            for (int run = 0; run < 25; run++)
            {
                Vector3 start = new Vector3((float)random.NextDouble() * 160f - 80f, 0f, (float)random.NextDouble() * 160f - 80f);
                Physics.Raycast(start + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore);
                body.linearVelocity = Vector3.zero;
                body.position = hit.point + Vector3.up * 1.05f;
                player.transform.position = body.position;
                Vector3 heading = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;
                yield return new WaitForFixedUpdate();

                float stalled = 0f;
                for (int f = 0; f < 150; f++)
                {
                    steer.SetValue(controller, heading);
                    yield return new WaitForFixedUpdate();
                    frames++;
                    groundedFrames += (bool)grounded.GetValue(controller) ? 1 : 0;

                    Vector3 velocity = body.linearVelocity;
                    velocity.y = 0f;
                    stalled = f > 25 && velocity.magnitude < 1.5f ? stalled + Time.fixedDeltaTime : 0f;
                    if (stalled > 0.3f)
                    {
                        Vector3 p = body.position;
                        string[] touching = Physics.OverlapCapsule(p + Vector3.up * 0.5f, p - Vector3.up * 0.55f, 0.6f, ~0, QueryTriggerInteraction.Ignore)
                            .Where(c => c.attachedRigidbody != body && c.name != "Ground").Select(c => c.name).ToArray();
                        Assert.IsNotEmpty(touching, $"the player got stuck on open ground at {p}");
                        break;
                    }
                }
            }

            Assert.GreaterOrEqual(groundedFrames * 100 / frames, 95, "the controller should know it is on the moor ground");
#else
            yield break;
#endif
        }
    }
}
