// Play mode tests for the pooled canvas health bars
using System.Collections;
using System.Collections.Generic;
using Hedgewitch.Combat.Demo;
using Hedgewitch.Combat.UI;
using Hedgewitch.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hedgewitch.Combat.Tests
{
    public class HealthBarLayerTests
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

        private Health Target(Vector3 at)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Bar Target";
            body.transform.position = at;
            spawned.Add(body);
            Health health = body.AddComponent<Health>();
            health.SetMaxHealth(100f);
            return health;
        }

        private HealthBarLayer Layer()
        {
            GameObject view = new GameObject("Test Camera", typeof(Camera));
            view.tag = "MainCamera";
            view.transform.SetPositionAndRotation(new Vector3(0f, 12f, -12f), Quaternion.Euler(45f, 0f, 0f));
            spawned.Add(view);
            GameObject host = new GameObject("Bars");
            spawned.Add(host);
            return host.AddComponent<HealthBarLayer>();
        }

        private static List<RectTransform> ShownBars(HealthBarLayer layer)
        {
            List<RectTransform> shown = new List<RectTransform>();
            foreach (Transform child in layer.Canvas.transform)
            {
                if (child.gameObject.activeSelf)
                {
                    shown.Add((RectTransform)child);
                }
            }

            return shown;
        }

        [UnityTest]
        public IEnumerator Bars_follow_health_and_are_reused_not_remade()
        {
            HealthBarLayer layer = Layer();
            Health a = Target(new Vector3(-2f, 1f, 0f));
            Health b = Target(new Vector3(2f, 1f, 0f));
            yield return null;
            yield return null;

            Assert.AreEqual(2, layer.ShownCount, "one bar per living thing with health");
            int made = layer.Canvas.transform.childCount;

            a.ApplyDamage(new DamageInfo { Amount = 60f, Point = a.transform.position });
            yield return null;
            float lowest = 1f;
            foreach (RectTransform bar in ShownBars(layer))
            {
                lowest = Mathf.Min(lowest, ((RectTransform)bar.GetChild(0)).anchorMax.x);
            }

            Assert.AreEqual(0.4f, lowest, 0.01f, "the fill should shrink with health");

            b.ApplyDamage(new DamageInfo { Amount = 1e6f, Point = b.transform.position });
            yield return null;
            Assert.AreEqual(1, layer.ShownCount, "the dead lose their bar");

            Target(new Vector3(0f, 1f, 3f));
            yield return null;
            Assert.AreEqual(2, layer.ShownCount);
            Assert.AreEqual(made, layer.Canvas.transform.childCount, "a spare bar should be reused");

            foreach (Image image in layer.Canvas.GetComponentsInChildren<Image>(true))
            {
                Assert.IsFalse(image.raycastTarget, "bars should never catch clicks");
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator The_pause_menu_draws_over_the_bars()
        {
            HealthBarLayer layer = Layer();
            Target(new Vector3(0f, 1f, 0f));
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            GameObject player = Object.Instantiate(prefab, new Vector3(5f, 1.05f, 0f), Quaternion.identity);
            spawned.Add(player);
            yield return null;

            PauseMenu menu = player.GetComponent<PauseMenu>();
            menu.SetPaused(true);
            yield return null;
            try
            {
                Canvas menuCanvas = null;
                foreach (Canvas found in Object.FindObjectsByType<Canvas>())
                {
                    if (found != layer.Canvas && found.isActiveAndEnabled && found.isRootCanvas)
                    {
                        menuCanvas = found;
                    }
                }

                Assert.IsNotNull(menuCanvas);
                Assert.Less(layer.Canvas.sortingOrder, menuCanvas.sortingOrder, "the menu should cover the bars");
                Assert.Greater(layer.ShownCount, 0, "bars stay in place behind the menu");
            }
            finally
            {
                menu.SetPaused(false);
                Time.timeScale = 1f;
                AudioListener.pause = false;
            }
        }
#endif

        [UnityTest]
        public IEnumerator The_debug_hud_brings_canvas_bars_in_old_scenes()
        {
            GameObject host = new GameObject("Hud");
            spawned.Add(host);
            host.AddComponent<CombatDebugHud>();
            yield return null;
            HealthBarLayer layer = Object.FindAnyObjectByType<HealthBarLayer>();
            Assert.IsNotNull(layer, "scenes with the debug hud should still get health bars");
            spawned.Add(layer.Canvas.gameObject);
        }
    }
}
