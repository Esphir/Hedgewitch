// Pooled canvas health bars over everything with health, sorted under menus
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hedgewitch.Combat.UI
{
    [DisallowMultipleComponent]
    public class HealthBarLayer : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;

        [Tooltip("Height above an object's pivot that its health bar floats at, in metres.")]
        [SerializeField] private float barHeight = 1.4f;

        [SerializeField] private Vector2 barSize = new Vector2(54f, 6f);

        [Tooltip("Canvas order, kept under the pause menu's 100 so menus cover the bars.")]
        [SerializeField] private int sortingOrder = 10;

        [SerializeField] private Color backColor = new Color(0f, 0f, 0f, 0.65f);
        [SerializeField] private Color hurtColor = new Color(0.9f, 0.25f, 0.2f);
        [SerializeField] private Color wellColor = new Color(0.4f, 0.9f, 0.4f);

        private readonly List<Bar> bars = new List<Bar>();
        private Canvas canvas;
        private RectTransform root;
        private int shown;

        public Canvas Canvas => canvas;

        public int ShownCount => shown;

        private class Bar
        {
            public RectTransform Back;
            public RectTransform Fill;
            public Image FillImage;
            public float Value = -1f;
        }

        public void Configure(Camera view, float height)
        {
            worldCamera = view;
            barHeight = height;
        }

        private void Awake()
        {
            BuildCanvas();
        }

        private void OnDestroy()
        {
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
            }
        }

        private void LateUpdate()
        {
            if (worldCamera == null)
            {
                worldCamera = Camera.main;
            }

            int used = 0;
            if (worldCamera != null)
            {
                IReadOnlyList<Health> all = Health.Active;
                for (int i = 0; i < all.Count; i++)
                {
                    Health health = all[i];
                    if (health == null || !health.IsAlive)
                    {
                        continue;
                    }

                    Vector3 screen = worldCamera.WorldToScreenPoint(health.transform.position + Vector3.up * barHeight);
                    if (screen.z <= 0f)
                    {
                        continue;
                    }

                    Show(used++, screen, health.Normalized);
                }
            }

            // Spare bars are switched off rather than destroyed so nothing is made again next frame
            for (int i = used; i < shown; i++)
            {
                bars[i].Back.gameObject.SetActive(false);
            }

            shown = used;
        }

        private void Show(int index, Vector3 screen, float value)
        {
            if (index == bars.Count)
            {
                bars.Add(MakeBar(index));
            }

            Bar bar = bars[index];
            if (index >= shown)
            {
                bar.Back.gameObject.SetActive(true);
            }

            bar.Back.anchoredPosition = new Vector2(screen.x, screen.y) / canvas.scaleFactor;

            // Only touch the fill when health changed since resizing a graphic rebuilds its mesh
            if (!Mathf.Approximately(bar.Value, value))
            {
                bar.Value = value;
                bar.Fill.anchorMax = new Vector2(value, 1f);
                bar.FillImage.color = Color.Lerp(hurtColor, wellColor, value);
            }
        }

        private void BuildCanvas()
        {
            GameObject host = new GameObject("Health Bars", typeof(RectTransform), typeof(Canvas));
            canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;
            root = (RectTransform)host.transform;
        }

        // A dark back with a coloured fill inside it, neither catches clicks
        private Bar MakeBar(int index)
        {
            GameObject back = new GameObject($"Bar {index}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform backRect = (RectTransform)back.transform;
            backRect.SetParent(root, false);
            backRect.anchorMin = Vector2.zero;
            backRect.anchorMax = Vector2.zero;
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.sizeDelta = barSize;
            Image backImage = back.GetComponent<Image>();
            backImage.color = backColor;
            backImage.raycastTarget = false;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform fillRect = (RectTransform)fill.transform;
            fillRect.SetParent(backRect, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);
            Image fillImage = fill.GetComponent<Image>();
            fillImage.raycastTarget = false;

            back.SetActive(false);
            return new Bar { Back = backRect, Fill = fillRect, FillImage = fillImage };
        }
    }
}
