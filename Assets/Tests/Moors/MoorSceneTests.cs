// Play mode smoke tests that the misty MoorTest scene and the saved open moor each build a moor and put the player on it
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hedgewitch.Moors.Tests
{
    public abstract class MoorSceneFixture
    {
        protected abstract string ScenePath { get; }

        protected Scene scene;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            scene = SceneManager.GetSceneByPath(ScenePath);
            SceneManager.SetActiveScene(scene);
            yield return null;
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        // Unload so later fixtures never run inside this scene
        [UnityTearDown]
        public IEnumerator Unload()
        {
            foreach (GameObject persistent in Object.FindObjectsByType<Transform>()
                         .Where(t => t.parent == null && t.gameObject.scene.name == "DontDestroyOnLoad")
                         .Select(t => t.gameObject))
            {
                if (persistent.name.StartsWith("AudioSystem"))
                {
                    Object.Destroy(persistent);
                }
            }

            if (scene.IsValid() && scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }

            yield return null;
        }

    }

    public class MoorSceneTests : MoorSceneFixture
    {
        protected override string ScenePath => "Assets/Scenes/MoorTest.unity";

        [UnityTest]
        public IEnumerator PlayStartsOnASmallFlatMistyMoorWithThePlayerAtTheStart()
        {
            MoorGenerator generator = Object.FindAnyObjectByType<MoorGenerator>();
            Assert.IsNotNull(generator);
            Assert.IsNotNull(generator.GeneratedRoot, "the generator should build a moor when play starts");
            Assert.IsNotNull(generator.StartChunk);
            Assert.AreEqual(2, generator.Width, "the misty moor is a small one");
            Assert.AreEqual(2, generator.Depth);
            Assert.IsNull(generator.EndChunk, "the way out is through the mist, not an exit chunk");
            Assert.IsNull(generator.Mountains, "the mist replaces the mountains");
            Assert.IsTrue(generator.FlatGround, "the misty moor is flat");

            MoorMistBorder border = generator.GetComponent<MoorMistBorder>();
            Assert.IsNotNull(border, "the moor should be ringed by mist");
            Assert.AreEqual(20, border.Slots.Count, "an 80 m moor has five 16 m stretches of edge on each side");

            GameObject player = GameObject.FindWithTag("Player");
            Vector3 spawn = generator.StartChunk.PlayerSpawn.position;
            Vector3 offset = player.transform.position - spawn;
            offset.y = 0f;
            Assert.Less(offset.magnitude, 1.5f, "the player should start at the start chunk's spawn");

            yield return new WaitForSeconds(0.5f);
            Assert.Greater(player.transform.position.y, spawn.y - 2f, "the player should stand on the ground, not fall through");
            Assert.IsTrue(NavMesh.SamplePosition(player.transform.position, out _, 3f, NavMesh.AllAreas), "the moor should have a navmesh under the player");

            // Each spawn point sits on its own chunk centre away from the start
            Transform spawnPoints = scene.GetRootGameObjects().First(g => g.name == "Spawn Points").transform;
            var used = new System.Collections.Generic.HashSet<Vector2Int>();
            foreach (Transform point in spawnPoints)
            {
                Vector2Int cell = new Vector2Int(-1, -1);
                for (int y = 0; y < generator.Depth; y++)
                {
                    for (int x = 0; x < generator.Width; x++)
                    {
                        Vector3 centre = generator.CellCentre(new Vector2Int(x, y));
                        if (new Vector2(point.position.x - centre.x, point.position.z - centre.z).magnitude < 0.01f)
                        {
                            cell = new Vector2Int(x, y);
                        }
                    }
                }

                Assert.AreNotEqual(new Vector2Int(-1, -1), cell, $"{point.name} should sit on a chunk centre");
                Assert.AreNotEqual(generator.StartCell, cell, $"{point.name} should stay off the start chunk");

                // Points share chunks only once every chunk away from the start has one
                bool fresh = used.Add(cell);
                Assert.IsTrue(fresh || used.Count == generator.Width * generator.Depth - 1, $"{point.name} shares a chunk while another is free");
            }

            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Count(l => l.enabled), "exactly one listener should be live");
        }
    }

    public class OpenMoorSceneTests : MoorSceneFixture
    {
        protected override string ScenePath => "Assets/Scenes/MoorOpenWorld.unity";

        [UnityTest]
        public IEnumerator TheSavedOpenMoorStillBuildsWithItsMountainsAndExit()
        {
            MoorGenerator generator = Object.FindAnyObjectByType<MoorGenerator>();
            Assert.IsNotNull(generator, "the saved open moor should keep its generator");
            Assert.IsNotNull(generator.GeneratedRoot);
            Assert.AreEqual(5, generator.Width, "the saved moor keeps its old size");
            Assert.IsNotNull(generator.EndChunk, "the saved moor keeps its exit chunk");
            Assert.IsNotNull(generator.Mountains, "the saved moor keeps its mountains");
            Assert.IsNull(Object.FindAnyObjectByType<MoorMistBorder>(), "the saved moor has no mist border");
            yield return null;
        }
    }
}
