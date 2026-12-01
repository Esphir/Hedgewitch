// A live record of every sound the game asks for so the Audio Studio can show what fired and why
using System;
using UnityEngine;

namespace Hedgewitch.Audio
{
    public enum AudioOutcome
    {
        Played,
        NoClips,
        TooSoon,
        ReplacedOldest,
        StoleVoice
    }

    public static class AudioActivity
    {
        public readonly struct Entry
        {
            public readonly float Time;
            public readonly SoundEvent Sound;
            public readonly Vector3? Position;
            public readonly AudioOutcome Outcome;

            public Entry(float time, SoundEvent sound, Vector3? position, AudioOutcome outcome)
            {
                Time = time;
                Sound = sound;
                Position = position;
                Outcome = outcome;
            }
        }

        public static event Action<Entry> Reported;

        public static void Report(SoundEvent sound, Vector3? position, AudioOutcome outcome)
        {
            Reported?.Invoke(new Entry(UnityEngine.Time.unscaledTime, sound, position, outcome));
        }
    }
}
