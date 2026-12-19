// Basic pause menu that freezes the game and has a volume slider for each main mixer bus
using System.Collections.Generic;
using AudioStudio;
using Hedgewitch.Vacuum;
using Hedgewitch.Vacuum.Demo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hedgewitch.UI
{
    // Runs after the input reader so it sees the pause press from the same frame
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public class PauseMenu : MonoBehaviour
    {
        [System.Serializable]
        public struct VolumeRow
        {
            [Tooltip("Mixer bus name from Audio Mix Settings, for example Music.")]
            public string bus;

            [Tooltip("What the player sees next to the slider.")]
            public string label;
        }

        [Tooltip("Found in the scene if left empty.")]
        [SerializeField] private PlayerInputReader input;

        [Tooltip("One slider per bus in this order. Buses missing from the mix are skipped.")]
        [SerializeField] private VolumeRow[] volumes =
        {
            new VolumeRow { bus = "Master", label = "Master" },
            new VolumeRow { bus = "Music", label = "Music" },
            new VolumeRow { bus = "SFX", label = "Sound Effects" },
            new VolumeRow { bus = "Ambience", label = "Ambience" }
        };

        [Tooltip("Silence game sounds while paused.")]
        [SerializeField] private bool pauseAudio = true;

        private readonly List<Slider> sliders = new List<Slider>();
        private GameObject canvasRoot;
        private Button resumeButton;
        private Font font;
        private float timeScaleBefore = 1f;

        public bool IsPaused { get; private set; }

        public IReadOnlyList<Slider> Sliders => sliders;

        private void Awake()
        {
            if (input == null)
            {
                input = GetComponentInChildren<PlayerInputReader>();
                if (input == null)
                {
                    input = FindAnyObjectByType<PlayerInputReader>();
                }
            }
        }

        private void Update()
        {
            if (input == null)
            {
                return;
            }

            bool closeWithBack = IsPaused && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            if (input.PausePressed || closeWithBack)
            {
                SetPaused(!IsPaused);
            }
        }

        private void LateUpdate()
        {
            // Hit stop hands time back when it ends so keep it frozen
            if (IsPaused && Time.timeScale != 0f)
            {
                Time.timeScale = 0f;
            }
        }

        private void OnDisable()
        {
            if (IsPaused)
            {
                SetPaused(false);
            }
        }

        public void SetPaused(bool paused)
        {
            if (paused == IsPaused)
            {
                return;
            }

            IsPaused = paused;
            MenuOverlay.IsOpen = paused;
            if (input != null)
            {
                input.Blocked = paused;
            }

            if (paused)
            {
                timeScaleBefore = Time.timeScale > 0.5f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                if (pauseAudio)
                {
                    AudioListener.pause = true;
                }

                Build();
                RefreshSliders();
                canvasRoot.SetActive(true);
                Select(sliders.Count > 0 ? sliders[0].gameObject : resumeButton.gameObject);
            }
            else
            {
                Time.timeScale = timeScaleBefore;
                AudioListener.pause = false;
                AudioVolume.Save();
                if (canvasRoot != null)
                {
                    canvasRoot.SetActive(false);
                }
            }
        }

        public void Resume()
        {
            SetPaused(false);
        }

        private void RefreshSliders()
        {
            for (int i = 0; i < sliders.Count; i++)
            {
                sliders[i].SetValueWithoutNotify(AudioVolume.Get(BusOf(sliders[i])));
            }
        }

        private static string BusOf(Slider slider)
        {
            return slider.gameObject.name;
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        // Built the first time the game is paused so scenes and tests that never pause pay nothing
        private void Build()
        {
            if (canvasRoot != null)
            {
                return;
            }

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            canvasRoot = new GameObject("Pause Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(transform, false);
            Canvas canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform dim = Panel("Dim", canvasRoot.transform, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim);

            HashSet<string> buses = new HashSet<string>(AudioVolume.Buses, System.StringComparer.OrdinalIgnoreCase);
            List<VolumeRow> rows = new List<VolumeRow>();
            foreach (VolumeRow row in volumes)
            {
                if (!string.IsNullOrEmpty(row.bus) && (buses.Count == 0 || buses.Contains(row.bus)))
                {
                    rows.Add(row);
                }
            }

            float height = 220f + rows.Count * 70f;
            RectTransform panel = Panel("Panel", dim, new Color(0.12f, 0.1f, 0.14f, 0.95f));
            panel.sizeDelta = new Vector2(640f, height);

            Label("Title", panel, "Paused", 56, new Vector2(0f, height * 0.5f - 60f), new Vector2(600f, 80f), TextAnchor.MiddleCenter);
            Label("Audio Heading", panel, "Audio", 30, new Vector2(0f, height * 0.5f - 120f), new Vector2(560f, 40f), TextAnchor.MiddleLeft);

            float y = height * 0.5f - 175f;
            foreach (VolumeRow row in rows)
            {
                sliders.Add(VolumeSlider(panel, row, y));
                y -= 70f;
            }

            resumeButton = MenuButton(panel, "Resume", new Vector2(0f, -height * 0.5f + 55f));
            resumeButton.onClick.AddListener(Resume);
            LinkNavigation();
            canvasRoot.SetActive(false);
        }

        private Slider VolumeSlider(RectTransform panel, VolumeRow row, float y)
        {
            Label(row.label + " Label", panel, row.label, 28, new Vector2(-150f, y), new Vector2(260f, 50f), TextAnchor.MiddleLeft);

            GameObject host = DefaultControls.CreateSlider(new DefaultControls.Resources());
            host.name = row.bus;
            RectTransform rect = host.GetComponent<RectTransform>();
            rect.SetParent(panel, false);
            rect.anchoredPosition = new Vector2(130f, y);
            rect.sizeDelta = new Vector2(280f, 24f);

            Slider slider = host.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = AudioVolume.Get(row.bus);
            string bus = row.bus;
            slider.onValueChanged.AddListener(value => AudioVolume.Set(bus, value));
            Tint(slider.colors, slider);

            Image fill = slider.fillRect != null ? slider.fillRect.GetComponent<Image>() : null;
            if (fill != null)
            {
                fill.color = new Color(0.55f, 0.8f, 0.45f);
            }

            return slider;
        }

        private Button MenuButton(RectTransform panel, string text, Vector2 position)
        {
            GameObject host = DefaultControls.CreateButton(new DefaultControls.Resources());
            host.name = text + " Button";
            RectTransform rect = host.GetComponent<RectTransform>();
            rect.SetParent(panel, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(240f, 60f);

            Text caption = host.GetComponentInChildren<Text>();
            caption.text = text;
            caption.font = font;
            caption.fontSize = 30;
            caption.color = Color.black;

            Button button = host.GetComponent<Button>();
            Tint(button.colors, button);
            return button;
        }

        // Highlight whatever the controller has selected so it is clear what the stick moves
        private static void Tint(ColorBlock colors, Selectable selectable)
        {
            colors.normalColor = new Color(0.85f, 0.85f, 0.85f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(1f, 0.85f, 0.4f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            selectable.colors = colors;
        }

        // Up and down walk the sliders then the button and left and right move the slider
        private void LinkNavigation()
        {
            List<Selectable> order = new List<Selectable>(sliders);
            order.Add(resumeButton);
            for (int i = 0; i < order.Count; i++)
            {
                Navigation navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = order[(i - 1 + order.Count) % order.Count],
                    selectOnDown = order[(i + 1) % order.Count]
                };
                order[i].navigation = navigation;
            }
        }

        private Text Label(string name, Transform parent, string text, int size, Vector2 position, Vector2 box, TextAnchor anchor)
        {
            GameObject host = new GameObject(name, typeof(RectTransform), typeof(Text));
            RectTransform rect = host.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = box;

            Text label = host.GetComponent<Text>();
            label.text = text;
            label.font = font;
            label.fontSize = size;
            label.alignment = anchor;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Panel(string name, Transform parent, Color color)
        {
            GameObject host = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = host.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            host.GetComponent<Image>().color = color;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // Mouse and controller both need an event system to use the menu
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            GameObject host = new GameObject("EventSystem", typeof(EventSystem));
            InputSystemUIInputModule module = host.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
    }
}
