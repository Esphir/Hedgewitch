// Fades the screen out, loads the next scene and fades back in, kept across the load
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hedgewitch.Run
{
    public class SceneTravel : MonoBehaviour
    {
        private Image cover;

        public static bool IsTravelling { get; private set; }

        public static string LastDestination { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsTravelling = false;
            LastDestination = null;
        }

        public static void Go(string sceneName, Color colour, float fadeSeconds = 0.6f)
        {
            if (IsTravelling)
            {
                return;
            }

            IsTravelling = true;
            LastDestination = sceneName;
            SceneTravel travel = new GameObject("Scene Travel").AddComponent<SceneTravel>();
            DontDestroyOnLoad(travel.gameObject);
            travel.StartCoroutine(travel.Run(sceneName, colour, fadeSeconds));
        }

        private IEnumerator Run(string sceneName, Color colour, float fadeSeconds)
        {
            BuildCover(colour);
            yield return Fade(0f, 1f, fadeSeconds);

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
            if (load == null)
            {
                Debug.LogError($"[Travel] {sceneName} is not in the build settings.");
                IsTravelling = false;
                Destroy(gameObject);
                yield break;
            }

            while (!load.isDone)
            {
                yield return null;
            }

            // A frame for the new scene to start and place the witch
            yield return null;
            yield return Fade(1f, 0f, fadeSeconds);
            IsTravelling = false;
            Destroy(gameObject);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            float time = 0f;
            while (time < seconds)
            {
                time += Time.unscaledDeltaTime;
                SetAlpha(Mathf.Lerp(from, to, seconds > 0f ? time / seconds : 1f));
                yield return null;
            }

            SetAlpha(to);
        }

        private void SetAlpha(float alpha)
        {
            Color color = cover.color;
            color.a = alpha;
            cover.color = color;
        }

        private void BuildCover(Color colour)
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            GameObject image = new GameObject("Cover", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = (RectTransform)image.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            cover = image.GetComponent<Image>();
            cover.color = new Color(colour.r, colour.g, colour.b, 0f);
            cover.raycastTarget = false;
        }
    }
}
