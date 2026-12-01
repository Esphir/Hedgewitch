// Auditions a sound event in or out of play mode for the inspector and the Audio Studio
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Audio.EditorTools
{
    public static class SoundPreview
    {
        private static AudioSource source;
        private static AudioLowPassFilter lowPass;
        private static AudioHandle playModeHandle;

        public static SoundEvent Current { get; private set; }

        public static bool IsPlaying => playModeHandle.IsPlaying || (source != null && source.isPlaying);

        public static void Play(SoundEvent sound)
        {
            Stop();
            if (sound == null || !sound.HasClips)
            {
                return;
            }

            Current = sound;

            // In play mode go through the real system so voice limits muffle and the mixer apply
            if (Application.isPlaying)
            {
                playModeHandle = sound.Loop ? AudioManager.PlayLoop(sound, null) : AudioManager.Play(sound);
                return;
            }

            if (source == null)
            {
                GameObject host = EditorUtility.CreateGameObjectWithHideFlags("Sound Event Preview", HideFlags.HideAndDontSave, typeof(AudioSource), typeof(AudioLowPassFilter));
                source = host.GetComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                lowPass = host.GetComponent<AudioLowPassFilter>();
            }

            // Lets the engineer hear how the muffle setting sounds before playing the game
            float muffle = sound.CanBeMuffled ? AudioMix.MuffleOverride ?? 0f : 0f;
            lowPass.enabled = muffle > 0.001f;
            lowPass.cutoffFrequency = AudioMix.CutoffFor(muffle, AudioMixSettings.CurrentMuffledCutoff);

            source.clip = sound.PickClip();
            source.outputAudioMixerGroup = sound.Output;
            source.volume = sound.PickVolume();
            source.pitch = sound.PickPitch();
            source.loop = sound.Loop;
            source.Play();
        }

        public static void Stop()
        {
            playModeHandle.Stop();
            playModeHandle = AudioHandle.None;
            Current = null;

            if (source != null)
            {
                source.Stop();
            }
        }
    }
}
