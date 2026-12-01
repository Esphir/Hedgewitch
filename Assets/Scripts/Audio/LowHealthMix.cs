// Turns a health value into muffle and the warning loop each frame so any hook can drive it
using UnityEngine;

namespace Hedgewitch.Audio
{
    public class LowHealthMix
    {
        private readonly Object owner;
        private AudioHandle overlayHandle;
        private float smoothedHealth = 1f;
        private bool started;

        public LowHealthMix(Object owner)
        {
            this.owner = owner;
        }

        // Lets the Audio Studio audition the effect at any health while playing
        public static float? HealthOverride { get; set; }

        // How deep into low health the effect is now, below 0 when healthy
        public float Danger { get; private set; } = -1f;

        public float CurrentMuffle { get; private set; }

        public bool OverlayPlaying => overlayHandle.IsPlaying;

        public void Update(LowHealthAudio settings, float healthFraction, bool alive, float deltaTime)
        {
            if (settings == null)
            {
                Clear(0f);
                return;
            }

            float target = HealthOverride ?? healthFraction;
            if (!alive && HealthOverride == null)
            {
                if (!settings.HoldWhileDead)
                {
                    Clear(settings.OverlayFadeOut);
                    smoothedHealth = 1f;
                    return;
                }

                target = 0f;
            }

            // Smoothing in health space so a big hit eases in rather than snapping
            float time = settings.Smoothing;
            smoothedHealth = !started || time <= 0.001f ? target : Mathf.Lerp(smoothedHealth, target, 1f - Mathf.Exp(-deltaTime * 3f / time));
            started = true;

            Danger = settings.DangerFor(smoothedHealth);
            CurrentMuffle = settings.MuffleFor(Danger);
            if (CurrentMuffle > 0.001f)
            {
                AudioMix.SetMuffle(owner, CurrentMuffle);
            }
            else
            {
                AudioMix.ClearMuffle(owner);
            }

            if (Danger < 0f || settings.Overlay == null)
            {
                StopOverlay(settings.OverlayFadeOut);
                return;
            }

            // An empty warning sound warns once instead of being retried every frame
            if (!settings.Overlay.HasClips)
            {
                AudioWarnings.WarnEmptyOnce(settings.Overlay);
                return;
            }

            if (!overlayHandle.IsPlaying)
            {
                overlayHandle = AudioManager.PlayLoop(settings.Overlay, null);
            }

            overlayHandle.SetVolumeScale(settings.OverlayVolumeFor(Danger));
            overlayHandle.SetPitchScale(settings.OverlayPitchFor(Danger));
        }

        public void Clear(float fadeTime)
        {
            Danger = -1f;
            CurrentMuffle = 0f;
            AudioMix.ClearMuffle(owner);
            StopOverlay(fadeTime);
        }

        private void StopOverlay(float fadeTime)
        {
            if (overlayHandle.IsPlaying)
            {
                overlayHandle.Stop(fadeTime);
            }

            overlayHandle = AudioHandle.None;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            HealthOverride = null;
        }
    }
}
