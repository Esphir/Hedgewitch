// Shared mix state such as muffle and room reverb that effects ask for and the backend applies
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    public static class AudioMix
    {
        // Highest cutoff where a filter is left switched off because it would change nothing
        public const float OpenCutoff = 22000f;

        private static readonly Dictionary<Object, float> muffleRequests = new Dictionary<Object, float>();

        // 0 is clear and 1 is fully muffled, the strongest request wins
        public static float Muffle { get; private set; }

        // Room reverb the listener is standing in and how strongly it applies
        public static ReverbPreset Reverb { get; private set; }

        public static float ReverbAmount { get; private set; }

        // Lets the Audio Studio window force a muffle amount to audition it
        public static float? MuffleOverride { get; set; }

        public static float EffectiveMuffle => Mathf.Clamp01(MuffleOverride ?? Muffle);

        public static void SetMuffle(Object owner, float amount)
        {
            if (owner == null)
            {
                return;
            }

            muffleRequests[owner] = Mathf.Clamp01(amount);
            Recalculate();
        }

        public static void ClearMuffle(Object owner)
        {
            if (owner != null && muffleRequests.Remove(owner))
            {
                Recalculate();
            }
        }

        public static void SetReverb(ReverbPreset preset, float amount)
        {
            Reverb = preset;
            ReverbAmount = preset != null ? Mathf.Clamp01(amount) : 0f;
        }

        // Low pass cutoff for a muffle amount spread evenly in pitch rather than in hertz
        public static float CutoffFor(float amount, float muffledCutoff)
        {
            amount = Mathf.Clamp01(amount);
            float low = Mathf.Clamp(muffledCutoff, 100f, OpenCutoff);
            return Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoff), Mathf.Log(low), amount));
        }

        private static void Recalculate()
        {
            float strongest = 0f;
            List<Object> gone = null;
            foreach (KeyValuePair<Object, float> request in muffleRequests)
            {
                if (request.Key == null)
                {
                    (gone ??= new List<Object>()).Add(request.Key);
                    continue;
                }

                strongest = Mathf.Max(strongest, request.Value);
            }

            if (gone != null)
            {
                foreach (Object owner in gone)
                {
                    muffleRequests.Remove(owner);
                }
            }

            Muffle = strongest;
        }

        public static void Reset()
        {
            muffleRequests.Clear();
            Muffle = 0f;
            MuffleOverride = null;
            Reverb = null;
            ReverbAmount = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Reset();
        }
    }
}
