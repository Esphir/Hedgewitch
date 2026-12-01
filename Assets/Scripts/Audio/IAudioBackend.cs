// Everything gameplay audio goes through so a Wwise backend can replace the Unity one
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    public interface IAudioBackend
    {
        // No position plays flat 2D
        AudioHandle Play(SoundEvent sound, Vector3? position);

        // Loops until the handle is stopped or follow is destroyed
        AudioHandle PlayLoop(SoundEvent sound, Transform follow);

        void StopAll(float fadeTime);

        // Linear 0 to 1 where a Wwise backend would set an RTPC
        void SetBusVolume(AudioBus bus, float linear);
    }

    // Backends that need a per frame update from AudioManager
    public interface ITickableAudioBackend
    {
        void Tick(float unscaledDeltaTime);
    }

    // Muffle and room reverb where a Wwise backend would set an RTPC and an aux send
    public interface IAudioEffectsBackend
    {
        void SetMuffle(float amount, float muffledCutoff);

        void SetReverb(ReverbPreset preset, float amount);
    }

    // What is playing right now for the Audio Studio's activity view
    public interface IAudioVoiceList
    {
        int VoiceLimit { get; }

        void DescribeVoices(List<AudioVoiceInfo> results);
    }

    public readonly struct AudioVoiceInfo
    {
        public readonly SoundEvent Sound;
        public readonly float Volume;
        public readonly bool Looping;
        public readonly bool Positioned;
        public readonly Vector3 Position;

        public AudioVoiceInfo(SoundEvent sound, float volume, bool looping, bool positioned, Vector3 position)
        {
            Sound = sound;
            Volume = volume;
            Looping = looping;
            Positioned = positioned;
            Position = position;
        }
    }
}
