// Linear 0 to 1 volume sliders saved to PlayerPrefs and sent to the mixer in decibels with the engineer's mix on top
using System.Collections.Generic;
using UnityEngine;

namespace AudioStudio
{
    public static class AudioVolume
    {
        public const float MinDecibels = -80f;
        private const string PrefsPrefix = "AudioStudio.Volume.";

        // The exposed mixer parameter for a bus such as MusicVolume
        public static string ParameterName(string bus)
        {
            return bus + "Volume";
        }

        // The project's buses from the active mix settings
        public static IEnumerable<string> Buses
        {
            get
            {
                AudioMixSettings settings = AudioMixSettings.Active;
                if (settings == null)
                {
                    yield break;
                }

                foreach (AudioMixSettings.Bus bus in settings.Buses)
                {
                    if (bus != null && !string.IsNullOrEmpty(bus.name))
                    {
                        yield return bus.name;
                    }
                }
            }
        }

        public static float LinearToDecibels(float linear)
        {
            linear = Mathf.Clamp01(linear);
            return linear <= 0.0001f ? MinDecibels : Mathf.Max(MinDecibels, 20f * Mathf.Log10(linear));
        }

        // The bus each one feeds so soloing a child keeps its parents open
        public static string ParentOf(string bus)
        {
            return AudioMixSettings.Active != null ? AudioMixSettings.Active.ParentOf(bus) : null;
        }

        // Mutes and solos from the Audio Studio that last until the editor closes and are never saved
        public static readonly HashSet<string> Muted = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        public static readonly HashSet<string> Soloed = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        // Player volume plus the mix level from Audio Mix Settings, silenced by a mute or someone else's solo
        public static float MixDecibels(string bus, float linear)
        {
            if (!IsAudible(bus))
            {
                return MinDecibels;
            }

            float level = AudioMixSettings.Active != null ? AudioMixSettings.Active.LevelFor(bus) : 0f;
            float decibels = LinearToDecibels(linear);
            return decibels <= MinDecibels ? MinDecibels : Mathf.Clamp(decibels + level, MinDecibels, 20f);
        }

        public static bool IsAudible(string bus)
        {
            if (Muted.Contains(bus))
            {
                return false;
            }

            if (Soloed.Count == 0)
            {
                return true;
            }

            // A soloed bus keeps itself its parents and its children open
            foreach (string solo in Soloed)
            {
                if (IsSameOrAbove(bus, solo) || IsSameOrAbove(solo, bus))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSameOrAbove(string upper, string lower)
        {
            int guard = 0;
            for (string current = lower; current != null && guard++ < 16; current = ParentOf(current))
            {
                if (string.Equals(current, upper, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static float DecibelsToLinear(float decibels)
        {
            return decibels <= MinDecibels ? 0f : Mathf.Clamp01(Mathf.Pow(10f, decibels / 20f));
        }

        public static float Get(string bus)
        {
            return Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsPrefix + bus, 1f));
        }

        // Safe to call every frame from a slider
        public static void Set(string bus, float linear)
        {
            linear = Mathf.Clamp01(linear);
            PlayerPrefs.SetFloat(PrefsPrefix + bus, linear);
            AudioManager.Backend?.SetBusVolume(bus, linear);
        }

        // Writes to disk for when a settings menu closes
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        public static void ApplyAll()
        {
            IAudioBackend backend = AudioManager.Backend;
            if (backend == null)
            {
                return;
            }

            foreach (string bus in Buses)
            {
                backend.SetBusVolume(bus, Get(bus));
            }
        }

        public static void ResetAll()
        {
            foreach (string bus in Buses)
            {
                PlayerPrefs.DeleteKey(PrefsPrefix + bus);
            }

            ApplyAll();
        }
    }
}
