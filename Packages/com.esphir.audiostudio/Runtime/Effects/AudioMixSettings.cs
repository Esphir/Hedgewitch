// The audio engineer's mix in one asset: bus levels, how strong muffling gets, reverb blending and ambience limits
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioStudio
{
    [CreateAssetMenu(menuName = "Audio Studio/Audio Mix Settings", fileName = "AudioMixSettings", order = 40)]
    public class AudioMixSettings : ScriptableObject
    {
        public const string MasterBus = "Master";

        // One mixer group the game can set the volume of through its exposed NameVolume parameter
        [Serializable]
        public class Bus
        {
            [Tooltip("Matches the mixer group's name. Its exposed volume parameter is this name plus Volume, such as MusicVolume.")]
            public string name;

            [Tooltip("The bus this one feeds into. Empty for Master.")]
            public string parent;

            [Tooltip("Mix level in decibels added on top of the player's volume setting. 0 leaves the bus as it is, -6 is about half as loud.")]
            [Range(-40f, 10f)] public float decibels;
        }

        // The buses a brand new project starts with
        public static readonly (string name, string parent)[] DefaultBuses =
        {
            (MasterBus, ""),
            ("Music", MasterBus),
            ("SFX", MasterBus),
            ("UI", MasterBus),
            ("Voice", MasterBus),
            ("Ambience", MasterBus)
        };

        [Tooltip("The project's buses and their level in the mix. The player's volume sliders still work on top of these.")]
        [SerializeField] private List<Bus> buses = new List<Bus>();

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

        public IReadOnlyList<Bus> Buses => buses;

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

        public Bus Find(string bus)
        {
            for (int i = 0; i < buses.Count; i++)
            {
                if (buses[i] != null && string.Equals(buses[i].name, bus, StringComparison.OrdinalIgnoreCase))
                {
                    return buses[i];
                }
            }

            return null;
        }

        public bool HasBus(string bus) => Find(bus) != null;

        public float LevelFor(string bus)
        {
            Bus found = Find(bus);
            return found != null ? found.decibels : 0f;
        }

        // The bus this one feeds, or null for Master and unknown buses
        public string ParentOf(string bus)
        {
            Bus found = Find(bus);
            return found == null || string.IsNullOrEmpty(found.parent) ? null : found.parent;
        }

        public void SetLevel(string bus, float decibels)
        {
            Bus found = Find(bus);
            if (found != null)
            {
                found.decibels = Mathf.Clamp(decibels, -40f, 10f);
            }
        }

        // Adds a bus if it is new and returns it either way
        public Bus AddBus(string bus, string parent)
        {
            Bus found = Find(bus);
            if (found != null)
            {
                return found;
            }

            found = new Bus { name = bus, parent = bus == MasterBus ? "" : string.IsNullOrEmpty(parent) ? MasterBus : parent };
            buses.Add(found);
            return found;
        }

        public void RemoveBus(string bus)
        {
            buses.RemoveAll(b => b != null && string.Equals(b.name, bus, StringComparison.OrdinalIgnoreCase));
        }

        // How many buses sit above this one, for indenting lists
        public int DepthOf(string bus)
        {
            int depth = 0;
            for (string parent = ParentOf(bus); parent != null && depth < 16; parent = ParentOf(parent))
            {
                depth++;
            }

            return depth;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Active = null;
        }
    }
}
