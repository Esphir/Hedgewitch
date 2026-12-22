using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace RitualGridSystem
{
    // Shared small UI helpers for the generated demo scenes.
    public static class RitualDemoUI
    {
        public static Font DefaultFont { get { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } }

        public static Canvas CreateCanvas(string name)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        [System.Obsolete]
        public static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            var root = new GameObject("Demo EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            root.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
            root.AddComponent<StandaloneInputModule>();
#endif
        }

        public static RectTransform Place(GameObject obj, Transform parent,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image CreatePanel(Transform parent, string name, Vector2 anchor,
            Vector2 position, Vector2 size, Color colour)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Place(root, parent, anchor, position, size);
            var image = root.GetComponent<Image>();
            image.color = colour;
            return image;
        }

        public static Text CreateText(Transform parent, string name, string value, Vector2 position,
            Vector2 size, int fontSize = 20)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            Place(root, parent, new Vector2(0f, 1f), position, size);
            var text = root.GetComponent<Text>();
            text.font = DefaultFont;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.text = value;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        public static Button CreateButton(Transform parent, string name, string value,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            Image image = CreatePanel(parent, name, anchor, position, size, new Color(0.12f, 0.42f, 0.48f));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = CreateText(image.transform, "Label", value, new Vector2(6f, -6f),
                size - new Vector2(12f, 12f), 21);
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}
