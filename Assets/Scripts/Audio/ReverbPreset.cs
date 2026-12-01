// One room sound such as a cave or a stone hall that a Reverb Area applies while the player stands in it
using UnityEngine;

namespace Hedgewitch.Audio
{
    [CreateAssetMenu(menuName = "Hedgewitch/Audio/Reverb Preset", fileName = "Reverb_NewRoom", order = 41)]
    public class ReverbPreset : ScriptableObject
    {
        [Header("Level")]
        [Tooltip("Overall reverb level in millibels. 0 is full and -10000 is silent.")]
        [Range(-10000f, 0f)] public float room = -1000f;

        [Tooltip("High frequency level in millibels. Lower makes the room sound duller.")]
        [Range(-10000f, 0f)] public float roomHF = -100f;

        [Tooltip("Low frequency level in millibels.")]
        [Range(-10000f, 0f)] public float roomLF;

        [Header("Tail")]
        [Tooltip("Seconds the reverb takes to die away. Caves ring for about 3.")]
        [Range(0.1f, 20f)] public float decayTime = 1.5f;

        [Tooltip("How fast the highs die compared with the lows. Below 1 the highs die first.")]
        [Range(0.1f, 2f)] public float decayHFRatio = 0.83f;

        [Header("Echoes")]
        [Tooltip("Early reflection level in millibels.")]
        [Range(-10000f, 1000f)] public float reflections = -2600f;

        [Tooltip("Seconds before the first echoes arrive. Bigger rooms are later.")]
        [Range(0f, 0.3f)] public float reflectionsDelay = 0.007f;

        [Tooltip("Late reverb level in millibels.")]
        [Range(-10000f, 2000f)] public float reverb = 200f;

        [Tooltip("Seconds between the first echoes and the reverb tail.")]
        [Range(0f, 0.1f)] public float reverbDelay = 0.011f;

        [Header("Character")]
        [Tooltip("Hertz above which the high frequency settings apply.")]
        [Range(1000f, 20000f)] public float hfReference = 5000f;

        [Tooltip("Hertz below which the low frequency settings apply.")]
        [Range(20f, 1000f)] public float lfReference = 250f;

        [Tooltip("Echo density in percent. Lower sounds grainier.")]
        [Range(0f, 100f)] public float diffusion = 100f;

        [Tooltip("Modal density in percent. Lower sounds hollower.")]
        [Range(0f, 100f)] public float density = 100f;

#if UNITY_EDITOR
        // Copies the numbers from one of Unity's built in rooms
        public void EditorCopyFrom(AudioReverbZone zone)
        {
            room = zone.room;
            roomHF = zone.roomHF;
            roomLF = zone.roomLF;
            decayTime = zone.decayTime;
            decayHFRatio = zone.decayHFRatio;
            reflections = zone.reflections;
            reflectionsDelay = zone.reflectionsDelay;
            reverb = zone.reverb;
            reverbDelay = zone.reverbDelay;
            hfReference = zone.HFReference;
            lfReference = zone.LFReference;
            diffusion = zone.diffusion;
            density = zone.density;
        }
#endif
    }
}
