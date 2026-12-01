// Finds where the game is listening from so reverb and ambience follow the ears rather than the camera
using UnityEngine;

namespace Hedgewitch.Audio
{
    public static class AudioListenerLocator
    {
        private const float SearchInterval = 0.5f;

        private static AudioListener cached;
        private static float nextSearch;

        // Lets tests and tools pin the listening point
        public static Vector3? Override { get; set; }

        public static bool TryGetPosition(out Vector3 position)
        {
            if (Override.HasValue)
            {
                position = Override.Value;
                return true;
            }

            if ((cached == null || !cached.isActiveAndEnabled) && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + SearchInterval;
                cached = null;
                foreach (AudioListener listener in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                {
                    if (listener.isActiveAndEnabled)
                    {
                        cached = listener;
                        break;
                    }
                }
            }

            if (cached != null && cached.isActiveAndEnabled)
            {
                position = cached.transform.position;
                return true;
            }

            position = default;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            cached = null;
            nextSearch = 0f;
            Override = null;
        }
    }
}
