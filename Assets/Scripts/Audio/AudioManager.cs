// Persistent owner of the audio backend and the one entry point gameplay calls
using UnityEngine;
using UnityEngine.Audio;

namespace Hedgewitch.Audio
{
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        [Tooltip("Mixer with the exposed volume parameters such as MasterVolume.")]
        [SerializeField] private AudioMixer mixer;

        [Tooltip("The audio engineer's mix: bus levels, muffle strength, reverb blending and ambience limits.")]
        [SerializeField] private AudioMixSettings mixSettings;

        [Tooltip("AudioSources made up front.")]
        [Min(0)] [SerializeField] private int initialVoices = 16;

        [Tooltip("Most sounds that can play at once across the whole game.")]
        [Min(1)] [SerializeField] private int maxVoices = 48;

        private static AudioManager instance;
        private static bool quitting;
        private static bool warnedAutoCreate;

        private IAudioBackend backend;

        public static bool HasInstance => instance != null;

        public static AudioMixer Mixer => instance != null ? instance.mixer : null;

        // The running AudioManager without making one, for tools that only look
        public static AudioManager Current => instance;

        public static IAudioBackend Backend
        {
            get
            {
                AudioManager manager = GetOrCreate();
                return manager != null ? manager.backend : null;
            }
        }

        public static AudioHandle Play(SoundEvent sound, Vector3? position = null)
        {
            if (sound == null)
            {
                return AudioHandle.None;
            }

            IAudioBackend active = Backend;
            return active != null ? active.Play(sound, position) : AudioHandle.None;
        }

        public static AudioHandle PlayLoop(SoundEvent sound, Transform follow)
        {
            if (sound == null)
            {
                return AudioHandle.None;
            }

            IAudioBackend active = Backend;
            return active != null ? active.PlayLoop(sound, follow) : AudioHandle.None;
        }

        public static void StopAll(float fadeTime = 0f)
        {
            if (instance != null)
            {
                instance.backend?.StopAll(fadeTime);
            }
        }

        // Swap in another backend such as Wwise without touching gameplay code
        public static void SetBackend(IAudioBackend replacement)
        {
            AudioManager manager = GetOrCreate();
            if (manager == null || replacement == null)
            {
                return;
            }

            manager.backend?.StopAll(0f);
            manager.backend = replacement;
            AudioVolume.ApplyAll();
        }

        private static AudioManager GetOrCreate()
        {
            if (instance != null)
            {
                return instance;
            }

            if (quitting || !Application.isPlaying)
            {
                return null;
            }

            if (!warnedAutoCreate)
            {
                warnedAutoCreate = true;
                Debug.Log("[Audio] No AudioSystem in the scene so a default AudioManager was made. Add the AudioSystem prefab to use mixer volumes and music.");
            }

            new GameObject("AudioManager (auto)").AddComponent<AudioManager>();
            return instance;
        }

        protected virtual void Awake()
        {
            if (instance != null && instance != this)
            {
                // Deactivate first so siblings like the listener anchor never wake up
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            instance = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (mixSettings != null)
            {
                AudioMixSettings.Active = mixSettings;
            }

            backend = new UnityAudioBackend(transform, initialVoices, maxVoices, mixer);
        }

        // Mixer values only stick after Awake
        private void Start()
        {
            if (instance == this && mixer != null)
            {
                AudioVolume.ApplyAll();
            }
        }

        private void LateUpdate()
        {
            if (instance != this)
            {
                return;
            }

            UpdateRoomReverb();
            AmbienceSystem.Tick(Time.unscaledDeltaTime);

            if (backend is IAudioEffectsBackend effects)
            {
                effects.SetMuffle(AudioMix.EffectiveMuffle, AudioMixSettings.CurrentMuffledCutoff);
                effects.SetReverb(AudioMix.Reverb, AudioMix.ReverbAmount);
            }

            if (backend is ITickableAudioBackend tickable)
            {
                tickable.Tick(Time.unscaledDeltaTime);
            }
        }

        // The Reverb Area the listener stands in wins, otherwise the outdoor reverb if there is one
        private static void UpdateRoomReverb()
        {
            ReverbPreset preset = null;
            float amount = 0f;
            if (AudioListenerLocator.TryGetPosition(out Vector3 listener))
            {
                preset = ReverbArea.Evaluate(listener, out amount);
            }

            ReverbPreset outdoors = AudioMixSettings.Active != null ? AudioMixSettings.Active.OutdoorReverb : null;
            if (preset == null && outdoors != null)
            {
                preset = outdoors;
                amount = 1f;
            }

            AudioMix.SetReverb(preset, amount);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            quitting = true;
            AudioVolume.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            quitting = false;
            warnedAutoCreate = false;
        }
    }
}
