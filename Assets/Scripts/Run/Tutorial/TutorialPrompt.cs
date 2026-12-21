// Bar along the bottom of the screen with the current tutorial step, worded for keyboard or controller, and can freeze the game while it is read
using System.Collections;
using Hedgewitch.Vacuum;
using Hedgewitch.Vacuum.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class TutorialPrompt : MonoBehaviour
    {
        [Tooltip("Canvas order, above health bars and under the pause menu.")]
        [SerializeField] private int sortingOrder = 50;

        [SerializeField] private Color textColor = new Color(0.96f, 0.93f, 0.84f);
        [SerializeField] private Color detailColor = new Color(0.78f, 0.76f, 0.7f);
        [SerializeField] private Color doneColor = new Color(0.6f, 0.95f, 0.45f);
        [SerializeField] private Color backColor = new Color(0.05f, 0.05f, 0.08f, 0.72f);

        [Tooltip("Seconds a finished step stays green before the next one shows.")]
        [Min(0f)] [SerializeField] private float doneTime = 0.8f;

        [Tooltip("Seconds a frozen prompt stays up before it can be carried on from, so it is not skipped by a held key.")]
        [Min(0f)] [SerializeField] private float minReadTime = 0.75f;

        [SerializeField] private Color hintColor = new Color(0.95f, 0.8f, 0.45f);

        private Canvas canvas;
        private GameObject panel;
        private Text main;
        private Text detail;
        private Text hint;
        private PlayerInputReader input;
        private bool continueRequested;
        private float timeScaleBefore = 1f;
        private string keyboardText = "";
        private string padText = "";
        private bool wordedForPointer = true;
        private float doneUntil = -1f;

        public string Shown => main != null && panel.activeSelf ? main.text : "";

        public string Detail => detail != null && panel.activeSelf ? detail.text : "";

        public bool IsShowingDone => Time.unscaledTime < doneUntil;

        public float DoneTime => doneTime;

        // True while the game is frozen for the player to read
        public bool Holding { get; private set; }

        public string Hint => hint != null && hint.gameObject.activeSelf ? hint.text : "";

        public static TutorialPrompt Create()
        {
            return new GameObject("Tutorial Prompt").AddComponent<TutorialPrompt>();
        }

        private void Awake()
        {
            Build();
            panel.SetActive(false);
        }

        private void OnDestroy()
        {
            Release();
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
            }
        }

        // Same words whatever the player holds
        public void Show(string both, string note = "")
        {
            Show(both, both, note);
        }

        public void Show(string keyboard, string pad, string note = "")
        {
            keyboardText = keyboard;
            padText = pad;
            detail.text = note;
            detail.gameObject.SetActive(!string.IsNullOrEmpty(note));
            doneUntil = -1f;
            main.color = textColor;
            panel.SetActive(true);
            Refresh(true);
        }

        // Flashes the step green to show it was done
        public void Done()
        {
            doneUntil = Time.unscaledTime + doneTime;
            main.color = doneColor;
        }

        public void Hide()
        {
            panel.SetActive(false);
        }

        // Carries on from a frozen prompt as if the player pressed to continue
        public void Continue()
        {
            continueRequested = true;
        }

        // Freezes the game with the prompt up until the player presses to carry on
        public IEnumerator HoldUntilContinue()
        {
            Holding = true;
            continueRequested = false;
            timeScaleBefore = Time.timeScale > 0.5f ? Time.timeScale : 1f;
            hint.gameObject.SetActive(true);
            Refresh(true);
            float readyAt = Time.unscaledTime + minReadTime;
            while (true)
            {
                // The pause menu takes over time and input while it is open
                if (!MenuOverlay.IsOpen)
                {
                    Time.timeScale = 0f;
                    if (input != null)
                    {
                        input.Blocked = true;
                    }

                    if (continueRequested || (Time.unscaledTime >= readyAt && ContinuePressed()))
                    {
                        break;
                    }
                }

                yield return null;
            }

            hint.gameObject.SetActive(false);
            Time.timeScale = timeScaleBefore;

            // Input comes back a frame later so the continue press is not also a dash or a swing
            yield return null;
            Release();
        }

        private void Release()
        {
            if (!Holding)
            {
                return;
            }

            Holding = false;
            continueRequested = false;
            if (Time.timeScale == 0f && !MenuOverlay.IsOpen)
            {
                Time.timeScale = timeScaleBefore;
            }

            if (input != null && !MenuOverlay.IsOpen)
            {
                input.Blocked = false;
            }

            if (hint != null)
            {
                hint.gameObject.SetActive(false);
            }
        }

        private static bool ContinuePressed()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame))
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        private void Update()
        {
            if (!panel.activeSelf)
            {
                return;
            }

            Refresh(false);
            if (doneUntil > 0f && Time.unscaledTime >= doneUntil)
            {
                main.color = textColor;
            }
        }

        // Swaps the wording when the player moves between mouse and controller
        private void Refresh(bool force)
        {
            if (input == null)
            {
                input = FindAnyObjectByType<PlayerInputReader>();
            }

            bool pointer = input == null || input.UsingPointer;
            if (force || pointer != wordedForPointer)
            {
                wordedForPointer = pointer;
                main.text = pointer ? keyboardText : padText;
                hint.text = pointer ? "Press Enter or Space to carry on" : "Press A to carry on";
            }
        }

        private void Build()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject host = new GameObject("Tutorial Prompt Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            RectTransform panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(host.transform, false);
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 70f);
            Image back = panel.GetComponent<Image>();
            back.color = backColor;
            back.raycastTarget = false;
            VerticalLayoutGroup layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 16, 18);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fit = panel.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            main = Line("Step", panelRect, font, 38, FontStyle.Bold, textColor);
            detail = Line("Detail", panelRect, font, 24, FontStyle.Normal, detailColor);
            hint = Line("Continue", panelRect, font, 22, FontStyle.Italic, hintColor);
            hint.gameObject.SetActive(false);
        }

        private static Text Line(string lineName, RectTransform parent, Font font, int size, FontStyle style, Color color)
        {
            GameObject host = new GameObject(lineName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            host.transform.SetParent(parent, false);
            Text text = host.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
