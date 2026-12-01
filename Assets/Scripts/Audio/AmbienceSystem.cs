// Plays the nature loops of the nearest Ambience Emitters with fades and voice limits and fires their occasional sounds
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    public static class AmbienceSystem
    {
        private sealed class Slot
        {
            public AudioHandle Handle;
            public Transform Anchor;
            public float Gain;
            public bool Wanted;
            public bool InShotRange;
            public float NextShot = -1f;
        }

        private const float ChooseInterval = 0.2f;

        private static readonly Dictionary<AmbienceEmitter, Slot> slots = new Dictionary<AmbienceEmitter, Slot>();
        private static readonly List<(AmbienceEmitter emitter, float distance)> candidates = new List<(AmbienceEmitter, float)>();
        private static readonly Dictionary<SoundEvent, int> copies = new Dictionary<SoundEvent, int>();
        private static readonly List<AmbienceEmitter> gone = new List<AmbienceEmitter>();
        private static float nextChoose;

        // Emitters whose loop is playing now, for the Audio Studio and tests
        public static int PlayingLoops
        {
            get
            {
                int count = 0;
                foreach (Slot slot in slots.Values)
                {
                    if (slot.Wanted && slot.Handle.IsPlaying)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public static bool IsPlaying(AmbienceEmitter emitter)
        {
            return emitter != null && slots.TryGetValue(emitter, out Slot slot) && slot.Wanted && slot.Handle.IsPlaying;
        }

        public static void Tick(float deltaTime)
        {
            if (!AudioListenerLocator.TryGetPosition(out Vector3 listener))
            {
                StopAll();
                return;
            }

            if (Time.unscaledTime >= nextChoose)
            {
                nextChoose = Time.unscaledTime + ChooseInterval;
                Choose(listener);
            }

            AudioMixSettings settings = AudioMixSettings.Active;
            float fadeIn = settings != null ? settings.AmbienceFadeIn : 1.5f;
            float now = Time.unscaledTime;

            foreach (KeyValuePair<AmbienceEmitter, Slot> pair in slots)
            {
                AmbienceEmitter emitter = pair.Key;
                Slot slot = pair.Value;
                if (emitter == null)
                {
                    continue;
                }

                if (slot.Wanted && slot.Anchor != null)
                {
                    slot.Anchor.position = emitter.ClosestPoint(listener);
                    slot.Gain = fadeIn <= 0.001f ? 1f : Mathf.MoveTowards(slot.Gain, 1f, deltaTime / fadeIn);
                    slot.Handle.SetVolumeScale(slot.Gain * emitter.LoopVolume);
                }

                if (slot.InShotRange && emitter.OneShots != null)
                {
                    Vector2 gap = emitter.OneShotGap;
                    if (slot.NextShot < 0f)
                    {
                        slot.NextShot = now + Random.Range(0f, gap.y);
                    }
                    else if (now >= slot.NextShot)
                    {
                        slot.NextShot = now + Random.Range(gap.x, gap.y);
                        Vector2 scatter = Random.insideUnitCircle * emitter.OneShotSpread;
                        AudioManager.Play(emitter.OneShots, emitter.ClosestPoint(listener) + new Vector3(scatter.x, 0f, scatter.y));
                    }
                }
                else
                {
                    slot.NextShot = -1f;
                }
            }
        }

        // Picks which emitters may play, nearest first, within the loop limits
        private static void Choose(Vector3 listener)
        {
            AudioMixSettings settings = AudioMixSettings.Active;
            int maxLoops = settings != null ? settings.MaxAmbienceLoops : 8;
            int maxCopies = settings != null ? settings.MaxCopiesOfOneLoop : 2;
            float fadeOut = settings != null ? settings.AmbienceFadeOut : 2f;

            candidates.Clear();
            copies.Clear();
            IReadOnlyList<AmbienceEmitter> emitters = AmbienceEmitter.Active;
            for (int i = 0; i < emitters.Count; i++)
            {
                AmbienceEmitter emitter = emitters[i];
                if (emitter == null)
                {
                    continue;
                }

                float distance = Vector3.Distance(listener, emitter.ClosestPoint(listener));
                Slot slot = SlotFor(emitter);
                slot.InShotRange = Playable(emitter.OneShots) && distance <= emitter.OneShots.MaxDistance;
                if (Playable(emitter.Loop) && distance <= emitter.Loop.MaxDistance)
                {
                    candidates.Add((emitter, distance));
                }
            }

            candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (Slot slot in slots.Values)
            {
                slot.Wanted = false;
            }

            int chosen = 0;
            foreach ((AmbienceEmitter emitter, float _) in candidates)
            {
                copies.TryGetValue(emitter.Loop, out int used);
                if (chosen >= maxLoops || used >= maxCopies)
                {
                    continue;
                }

                copies[emitter.Loop] = used + 1;
                chosen++;
                Slot slot = SlotFor(emitter);
                slot.Wanted = true;
                if (!slot.Handle.IsPlaying)
                {
                    if (slot.Anchor == null)
                    {
                        slot.Anchor = new GameObject("Ambience Point").transform;
                        slot.Anchor.SetParent(emitter.transform, false);
                    }

                    slot.Anchor.position = emitter.ClosestPoint(listener);
                    slot.Gain = 0f;
                    slot.Handle = AudioManager.PlayLoop(emitter.Loop, slot.Anchor);
                    slot.Handle.SetVolumeScale(0f);
                }
            }

            // Emitters that lost their place fade out and forget their state
            gone.Clear();
            foreach (KeyValuePair<AmbienceEmitter, Slot> pair in slots)
            {
                Slot slot = pair.Value;
                if (!slot.Wanted && slot.Handle.IsPlaying)
                {
                    slot.Handle.Stop(fadeOut);
                    slot.Handle = AudioHandle.None;
                }

                if (pair.Key == null || (!slot.Wanted && !slot.InShotRange))
                {
                    gone.Add(pair.Key);
                }
            }

            foreach (AmbienceEmitter emitter in gone)
            {
                slots.Remove(emitter);
            }
        }

        // Empty events warn once and are then left alone so they never flood the activity log
        private static bool Playable(SoundEvent sound)
        {
            if (sound == null)
            {
                return false;
            }

            if (!sound.HasClips)
            {
                AudioWarnings.WarnEmptyOnce(sound);
                return false;
            }

            return true;
        }

        private static Slot SlotFor(AmbienceEmitter emitter)
        {
            if (!slots.TryGetValue(emitter, out Slot slot))
            {
                slot = new Slot();
                slots[emitter] = slot;
            }

            return slot;
        }

        public static void StopAll()
        {
            float fadeOut = AudioMixSettings.Active != null ? AudioMixSettings.Active.AmbienceFadeOut : 2f;
            foreach (Slot slot in slots.Values)
            {
                slot.Handle.Stop(fadeOut);
            }

            slots.Clear();
        }

        // Makes the next tick choose straight away instead of waiting for the interval
        public static void ChooseNow()
        {
            nextChoose = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            slots.Clear();
            nextChoose = 0f;
        }
    }
}
