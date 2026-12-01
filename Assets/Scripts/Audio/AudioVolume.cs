// Linear 0 to 1 volume sliders saved to PlayerPrefs and sent to the mixer in decibels with the engineer's mix on top
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    // Matches the mixer groups and their exposed parameters named like MasterVolume
    public enum AudioBus
    {
        Master,
        Music,
        SFX,
        Player,
        Weapons,
        Enemies,
        UI,
        VO,
        Ambience
    }

    public static class AudioVolume
    {
        public const float MinDecibels = -80f;
        private const string PrefsPrefix = "Hedgewitch.Audio.Volume.";

        public static string ParameterName(AudioBus bus)
        {
            return bus + "Volume";
        }

        public static float LinearToDecibels(float linear)
        {
            linear = Mathf.Clamp01(linear);
            return linear <= 0.0001f ? MinDecibels : Mathf.Max(MinDecibels, 20f * Mathf.Log10(linear));
        }

        // The bus each one feeds so soloing a child keeps its parents open
        public static AudioBus? ParentOf(AudioBus bus)
        {
            switch (bus)
            {
                case AudioBus.Master:
                    return null;
                case AudioBus.Player:
                case AudioBus.Weapons:
                case AudioBus.Enemies:
                    return AudioBus.SFX;
                default:
                    return AudioBus.Master;
            }
        }

        // Mutes and solos from the Audio Studio that last until the editor closes and are never saved
        public static readonly HashSet<AudioBus> Muted = new HashSet<AudioBus>();
        public static readonly HashSet<AudioBus> Soloed = new HashSet<AudioBus>();

        // Player volume plus the mix level from Audio Mix Settings, silenced by a mute or someone else's solo
        public static float MixDecibels(AudioBus bus, float linear)
        {
            if (!IsAudible(bus))
            {
                return MinDecibels;
            }

            float level = AudioMixSettings.Active != null ? AudioMixSettings.Active.LevelFor(bus) : 0f;
            float decibels = LinearToDecibels(linear);
            return decibels <= MinDecibels ? MinDecibels : Mathf.Clamp(decibels + level, MinDecibels, 20f);
        }

        public static bool IsAudible(AudioBus bus)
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
            foreach (AudioBus solo in Soloed)
            {
                if (IsSameOrAbove(bus, solo) || IsSameOrAbove(solo, bus))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSameOrAbove(AudioBus upper, AudioBus lower)
        {
            for (AudioBus? current = lower; current.HasValue; current = ParentOf(current.Value))
            {
                if (current.Value == upper)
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

        public static float Get(AudioBus bus)
        {
            return Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsPrefix + bus, 1f));
        }

        // Safe to call every frame from a slider
        public static void Set(AudioBus bus, float linear)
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

            foreach (AudioBus bus in System.Enum.GetValues(typeof(AudioBus)))
            {
                backend.SetBusVolume(bus, Get(bus));
            }
        }

        public static void ResetAll()
        {
            foreach (AudioBus bus in System.Enum.GetValues(typeof(AudioBus)))
            {
                PlayerPrefs.DeleteKey(PrefsPrefix + bus);
            }

            ApplyAll();
        }
    }
}
