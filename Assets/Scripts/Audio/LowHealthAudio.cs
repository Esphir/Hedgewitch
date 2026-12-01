// How the mix reacts as the player's health runs low: the world muffles and a warning sound such as a heartbeat rises
using UnityEngine;

namespace Hedgewitch.Audio
{
    [CreateAssetMenu(menuName = "Hedgewitch/Audio/Low Health Audio", fileName = "LowHealthAudio", order = 42)]
    public class LowHealthAudio : ScriptableObject
    {
        [Tooltip("The effect starts when health drops below this share of full health. 0.35 means 35 percent.")]
        [Range(0.05f, 1f)] [SerializeField] private float startsBelow = 0.35f;

        [Tooltip("How muffled the world gets. Left is just below the start point and right is almost dead. 1 is fully muffled.")]
        [SerializeField] private AnimationCurve muffle = AnimationCurve.EaseInOut(0f, 0.15f, 1f, 0.8f);

        [Header("Warning sound")]
        [Tooltip("A looping sound such as a heartbeat or a ringing that plays on top while health is low. It is never muffled itself.")]
        [SerializeField] private SoundEvent overlay;

        [Tooltip("Volume of the warning sound from the start point (left) to almost dead (right).")]
        [SerializeField] private AnimationCurve overlayVolume = AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f);

        [Tooltip("Speed of the warning sound. 1 is normal and 1.3 plays a heartbeat a third faster.")]
        [SerializeField] private AnimationCurve overlayPitch = AnimationCurve.Linear(0f, 1f, 1f, 1.25f);

        [Header("Timing")]
        [Tooltip("Seconds the effect takes to catch up with a change in health.")]
        [Range(0f, 3f)] [SerializeField] private float smoothing = 0.5f;

        [Tooltip("Seconds the warning sound takes to fade away after healing.")]
        [Range(0f, 5f)] [SerializeField] private float overlayFadeOut = 1f;

        [Tooltip("Keep the effect going after death until the player respawns. Off clears it the moment the player dies.")]
        [SerializeField] private bool holdWhileDead;

        public float StartsBelow => startsBelow;

        public SoundEvent Overlay => overlay;

        public float Smoothing => smoothing;

        public float OverlayFadeOut => overlayFadeOut;

        public bool HoldWhileDead => holdWhileDead;

        // 0 at the start point rising to 1 at no health, below 0 means healthy
        public float DangerFor(float healthFraction)
        {
            if (healthFraction >= startsBelow)
            {
                return -1f;
            }

            return Mathf.Clamp01(1f - healthFraction / startsBelow);
        }

        public float MuffleFor(float danger) => danger < 0f ? 0f : Mathf.Clamp01(muffle.Evaluate(danger));

        public float OverlayVolumeFor(float danger) => danger < 0f ? 0f : Mathf.Max(0f, overlayVolume.Evaluate(danger));

        public float OverlayPitchFor(float danger) => Mathf.Clamp(overlayPitch.Evaluate(Mathf.Clamp01(danger)), 0.1f, 3f);

#if UNITY_EDITOR
        public void EditorConfigure(float threshold, SoundEvent warning)
        {
            startsBelow = threshold;
            overlay = warning;
        }

        public void EditorSetSmoothing(float seconds)
        {
            smoothing = seconds;
        }
#endif
    }
}
