// The audio engineer's mix in one asset: bus levels, how strong muffling gets, reverb blending and ambience limits
using System;
using UnityEngine;

namespace Hedgewitch.Audio
{
    [CreateAssetMenu(menuName = "Hedgewitch/Audio/Audio Mix Settings", fileName = "AudioMixSettings", order = 40)]
    public class AudioMixSettings : ScriptableObject
    {
        [Serializable]
        public struct BusLevel
        {
            public AudioBus bus;

            [Tooltip("Mix level in decibels added on top of the player's volume setting. 0 leaves the bus as it is, -6 is about half as loud.")]
            [Range(-40f, 10f)] public float decibels;
        }

        [Tooltip("Level of each bus in the mix. The player's volume sliders still work on top of these.")]
        [SerializeField] private BusLevel[] busLevels = new BusLevel[0];

        [Header("Muffle")]
        [Tooltip("Low pass cutoff in hertz when something is fully muffled. Lower sounds more underwater.")]
        [Range(200f, 8000f)] [SerializeField] private float muffledCutoff = 700f;

        [Header("Room reverb")]
        [Tooltip("Seconds reverb takes to blend in or out when walking into or out of a cave or room.")]
        [Range(0f, 3f)] [SerializeField] private float reverbBlendTime = 0.6f;

        [Tooltip("Reverb heard when not inside any Reverb Area. Leave empty for a dry outdoors.")]
        [SerializeField] private ReverbPreset outdoorReverb;

        [Header("Ambience")]
        [Tooltip("Most nature loops that can play at once. The nearest win.")]
        [Range(1, 32)] [SerializeField] private int maxAmbienceLoops = 8;

        [Tooltip("Most copies of the same nature loop at once so twenty bushes do not stack up into a roar.")]
        [Range(1, 8)] [SerializeField] private int maxCopiesOfOneLoop = 2;

        [Tooltip("Seconds a nature loop takes to fade in when the player gets close.")]
        [Range(0f, 5f)] [SerializeField] private float ambienceFadeIn = 1.5f;

        [Tooltip("Seconds a nature loop takes to fade out when the player walks away.")]
        [Range(0f, 5f)] [SerializeField] private float ambienceFadeOut = 2f;

        // The settings the running game uses, set by AudioManager
        public static AudioMixSettings Active { get; set; }

        public float MuffledCutoff => muffledCutoff;

        public float ReverbBlendTime => reverbBlendTime;

        public ReverbPreset OutdoorReverb => outdoorReverb;

        public int MaxAmbienceLoops => maxAmbienceLoops;

        public int MaxCopiesOfOneLoop => maxCopiesOfOneLoop;

        public float AmbienceFadeIn => ambienceFadeIn;

        public float AmbienceFadeOut => ambienceFadeOut;

        // Defaults used when no settings asset is assigned
        public static float CurrentMuffledCutoff => Active != null ? Active.muffledCutoff : 700f;

        public static float CurrentReverbBlendTime => Active != null ? Active.reverbBlendTime : 0.6f;

        public float LevelFor(AudioBus bus)
        {
            if (busLevels == null)
            {
                return 0f;
            }

            for (int i = 0; i < busLevels.Length; i++)
            {
                if (busLevels[i].bus == bus)
                {
                    return busLevels[i].decibels;
                }
            }

            return 0f;
        }

        public void SetLevel(AudioBus bus, float decibels)
        {
            decibels = Mathf.Clamp(decibels, -40f, 10f);
            for (int i = 0; i < busLevels.Length; i++)
            {
                if (busLevels[i].bus == bus)
                {
                    busLevels[i].decibels = decibels;
                    return;
                }
            }

            Array.Resize(ref busLevels, busLevels.Length + 1);
            busLevels[busLevels.Length - 1] = new BusLevel { bus = bus, decibels = decibels };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Active = null;
        }
    }
}
