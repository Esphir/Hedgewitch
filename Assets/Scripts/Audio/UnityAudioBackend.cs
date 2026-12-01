// Default backend that plays sound events through a pool of AudioSources with voice limits muffle and room reverb
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Hedgewitch.Audio
{
    public class UnityAudioBackend : IAudioBackend, ITickableAudioBackend, IAudioEffectsBackend, IAudioVoiceList
    {
        private sealed class Voice : IAudioVoice, IAudioVoiceControl
        {
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public SoundEvent Sound;
            public Transform Follow;
            public bool Following;
            public bool Positioned;
            public bool Active;
            public int PlayId;
            public int StartFrame;
            public int Version;
            public float StartTime;
            public float BaseVolume;
            public float BasePitch = 1f;
            public float VolumeScale = 1f;
            public float PitchScale = 1f;
            public float FadeStartGain = 1f;
            public float FadeDuration = -1f;
            public float FadeElapsed;

            public bool Fading => FadeDuration >= 0f;

            public float FadeGain => !Fading ? 1f : FadeDuration > 0f ? FadeStartGain * Mathf.Clamp01(1f - FadeElapsed / FadeDuration) : 0f;

            public bool IsPlaying(int playId)
            {
                return Active && playId == PlayId;
            }

            public void Stop(int playId, float fadeTime)
            {
                if (!IsPlaying(playId))
                {
                    return;
                }

                if (fadeTime <= 0f)
                {
                    Release();
                    return;
                }

                // A shorter fade can cut an existing one short but never lengthen it
                float remaining = Fading ? FadeDuration - FadeElapsed : float.MaxValue;
                if (fadeTime < remaining)
                {
                    FadeStartGain = FadeGain;
                    FadeDuration = fadeTime;
                    FadeElapsed = 0f;
                }
            }

            public void SetVolumeScale(int playId, float scale)
            {
                if (IsPlaying(playId))
                {
                    VolumeScale = Mathf.Max(0f, scale);
                    ApplyVolume();
                }
            }

            public void SetPitchScale(int playId, float scale)
            {
                if (IsPlaying(playId))
                {
                    PitchScale = Mathf.Clamp(scale, 0.1f, 3f);
                    if (Source != null)
                    {
                        Source.pitch = BasePitch * PitchScale;
                    }
                }
            }

            public void ApplyVolume()
            {
                if (Source != null)
                {
                    Source.volume = BaseVolume * VolumeScale * FadeGain;
                }
            }

            public void Release()
            {
                if (Source != null)
                {
                    Source.Stop();
                    Source.clip = null;
                }

                if (LowPass != null)
                {
                    LowPass.enabled = false;
                }

                Active = false;
                Sound = null;
                Follow = null;
                Following = false;
                FadeDuration = -1f;
                VolumeScale = 1f;
                PitchScale = 1f;
            }
        }

        // The numbers an AudioReverbZone takes so two rooms can blend smoothly
        private struct RoomSound
        {
            public float RoomHF;
            public float RoomLF;
            public float DecayTime;
            public float DecayHFRatio;
            public float ReflectionsDelay;
            public float ReverbDelay;
            public float HFReference;
            public float LFReference;
            public float Diffusion;
            public float Density;
            public float Room;
            public float Reflections;
            public float Reverb;

            public static RoomSound From(ReverbPreset preset)
            {
                return new RoomSound
                {
                    Room = preset.room,
                    RoomHF = preset.roomHF,
                    RoomLF = preset.roomLF,
                    DecayTime = preset.decayTime,
                    DecayHFRatio = preset.decayHFRatio,
                    Reflections = preset.reflections,
                    ReflectionsDelay = preset.reflectionsDelay,
                    Reverb = preset.reverb,
                    ReverbDelay = preset.reverbDelay,
                    HFReference = preset.hfReference,
                    LFReference = preset.lfReference,
                    Diffusion = preset.diffusion,
                    Density = preset.density
                };
            }

            public static RoomSound Lerp(RoomSound a, RoomSound b, float t)
            {
                return new RoomSound
                {
                    Room = Mathf.Lerp(a.Room, b.Room, t),
                    RoomHF = Mathf.Lerp(a.RoomHF, b.RoomHF, t),
                    RoomLF = Mathf.Lerp(a.RoomLF, b.RoomLF, t),
                    DecayTime = Mathf.Lerp(a.DecayTime, b.DecayTime, t),
                    DecayHFRatio = Mathf.Lerp(a.DecayHFRatio, b.DecayHFRatio, t),
                    Reflections = Mathf.Lerp(a.Reflections, b.Reflections, t),
                    ReflectionsDelay = Mathf.Lerp(a.ReflectionsDelay, b.ReflectionsDelay, t),
                    Reverb = Mathf.Lerp(a.Reverb, b.Reverb, t),
                    ReverbDelay = Mathf.Lerp(a.ReverbDelay, b.ReverbDelay, t),
                    HFReference = Mathf.Lerp(a.HFReference, b.HFReference, t),
                    LFReference = Mathf.Lerp(a.LFReference, b.LFReference, t),
                    Diffusion = Mathf.Lerp(a.Diffusion, b.Diffusion, t),
                    Density = Mathf.Lerp(a.Density, b.Density, t)
                };
            }
        }

        private const float LostFollowFade = 0.15f;
        private const float Silent = -10000f;

        private readonly Transform root;
        private readonly AudioMixer mixer;
        private readonly int maxVoices;
        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<SoundEvent, float> lastStartTimes = new Dictionary<SoundEvent, float>();
        private readonly HashSet<AudioBus> warnedBuses = new HashSet<AudioBus>();
        private bool warnedNoMixer;
        private int playCounter;

        private float muffle;
        private float muffledCutoff = 700f;

        private AudioReverbZone zone;
        private ReverbPreset targetPreset;
        private float targetReverbAmount;
        private RoomSound currentRoom;
        private bool hasRoom;
        private float currentReverbAmount;

        public UnityAudioBackend(Transform root, int initialVoices, int maxVoices, AudioMixer mixer = null)
        {
            this.root = root;
            this.mixer = mixer;
            this.maxVoices = Mathf.Max(1, maxVoices);

            int warm = Mathf.Clamp(initialVoices, 0, this.maxVoices);
            for (int i = 0; i < warm; i++)
            {
                CreateVoice();
            }
        }

        public int PoolSize => voices.Count;

        public int VoiceLimit => maxVoices;

        // How strongly room reverb is heard right now after blending
        public float CurrentReverbAmount => currentReverbAmount;

        public AudioReverbZone ReverbZone => zone;

        public int ActiveVoiceCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < voices.Count; i++)
                {
                    if (voices[i].Active)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int CountActive(SoundEvent sound)
        {
            int count = 0;
            for (int i = 0; i < voices.Count; i++)
            {
                if (voices[i].Active && voices[i].Sound == sound)
                {
                    count++;
                }
            }

            return count;
        }

        // The AudioSource behind a handle's sound for tests and tools that inspect what is playing
        public AudioSource SourceFor(SoundEvent sound)
        {
            for (int i = 0; i < voices.Count; i++)
            {
                if (voices[i].Active && voices[i].Sound == sound)
                {
                    return voices[i].Source;
                }
            }

            return null;
        }

        public void DescribeVoices(List<AudioVoiceInfo> results)
        {
            results.Clear();
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (voice.Active && voice.Source != null)
                {
                    results.Add(new AudioVoiceInfo(voice.Sound, voice.Source.volume, voice.Source.loop, voice.Positioned, voice.Source.transform.position));
                }
            }
        }

        public AudioHandle Play(SoundEvent sound, Vector3? position)
        {
            return sound != null ? Start(sound, position, null, sound.Loop) : AudioHandle.None;
        }

        public AudioHandle PlayLoop(SoundEvent sound, Transform follow)
        {
            Vector3? position = follow != null ? follow.position : (Vector3?)null;
            return Start(sound, position, follow, true);
        }

        public void StopAll(float fadeTime)
        {
            for (int i = 0; i < voices.Count; i++)
            {
                if (voices[i].Active)
                {
                    voices[i].Stop(voices[i].PlayId, fadeTime);
                }
            }
        }

        public void SetBusVolume(AudioBus bus, float linear)
        {
            if (mixer == null)
            {
                if (!warnedNoMixer)
                {
                    warnedNoMixer = true;
                    Debug.LogWarning("[Audio] AudioManager has no mixer assigned so volume settings do nothing.");
                }

                return;
            }

            string parameter = AudioVolume.ParameterName(bus);
            if (!mixer.SetFloat(parameter, AudioVolume.MixDecibels(bus, linear)) && warnedBuses.Add(bus))
            {
                Debug.LogWarning($"[Audio] Mixer {mixer.name} has no exposed parameter called {parameter}.", mixer);
            }
        }

        public void SetMuffle(float amount, float cutoff)
        {
            muffle = Mathf.Clamp01(amount);
            muffledCutoff = cutoff;
        }

        public void SetReverb(ReverbPreset preset, float amount)
        {
            targetPreset = preset;
            targetReverbAmount = preset != null ? Mathf.Clamp01(amount) : 0f;
        }

        public void Tick(float unscaledDeltaTime)
        {
            float cutoff = AudioMix.CutoffFor(muffle, muffledCutoff);
            bool muffling = muffle > 0.001f;

            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (!voice.Active)
                {
                    continue;
                }

                if (voice.Source == null)
                {
                    voice.Release();
                    continue;
                }

                if (voice.Following)
                {
                    if (voice.Follow != null)
                    {
                        voice.Source.transform.position = voice.Follow.position;
                    }
                    else
                    {
                        // Owner was destroyed so loops fade instead of playing forever
                        voice.Following = false;
                        if (voice.Source.loop)
                        {
                            voice.Stop(voice.PlayId, LostFollowFade);
                        }
                    }
                }

#if UNITY_EDITOR
                // Edits made in the Audio Studio while playing are heard straight away
                if (voice.Sound != null && voice.Version != voice.Sound.Version)
                {
                    Configure(voice, voice.Sound, voice.Positioned);
                }
#endif

                if (voice.Fading)
                {
                    voice.FadeElapsed += unscaledDeltaTime;
                    if (voice.FadeDuration <= 0f || voice.FadeElapsed >= voice.FadeDuration)
                    {
                        voice.Release();
                        continue;
                    }
                }

                voice.ApplyVolume();
                ApplyMuffle(voice, muffling, cutoff);

                // Give a clip one frame to start before treating it as finished
                if (!voice.Source.isPlaying && !AudioListener.pause && Time.frameCount > voice.StartFrame)
                {
                    voice.Release();
                }
            }

            TickReverb(unscaledDeltaTime);
        }

        private static void ApplyMuffle(Voice voice, bool muffling, float cutoff)
        {
            if (voice.LowPass == null)
            {
                return;
            }

            bool on = muffling && voice.Sound != null && voice.Sound.CanBeMuffled;
            voice.LowPass.enabled = on;
            if (on)
            {
                voice.LowPass.cutoffFrequency = cutoff;
            }
        }

        // One reverb zone sits on the listener and blends towards the room it is standing in
        private void TickReverb(float deltaTime)
        {
            if (targetPreset == null && currentReverbAmount <= 0.0005f && zone == null)
            {
                return;
            }

            float blend = AudioMixSettings.CurrentReverbBlendTime;
            float step = blend <= 0.001f ? 1f : 1f - Mathf.Exp(-deltaTime * 3f / blend);

            if (targetPreset != null)
            {
                RoomSound target = RoomSound.From(targetPreset);
                currentRoom = hasRoom ? RoomSound.Lerp(currentRoom, target, step) : target;
                hasRoom = true;
            }

            currentReverbAmount = Mathf.Lerp(currentReverbAmount, targetReverbAmount, step);
            if (Mathf.Abs(currentReverbAmount - targetReverbAmount) < 0.001f)
            {
                currentReverbAmount = targetReverbAmount;
            }

            if (zone == null)
            {
                GameObject host = new GameObject("Room Reverb");
                host.transform.SetParent(root, false);
                zone = host.AddComponent<AudioReverbZone>();
                zone.minDistance = 50f;
                zone.maxDistance = 60f;
                zone.reverbPreset = AudioReverbPreset.User;
            }

            bool audible = hasRoom && currentReverbAmount > 0.001f;
            zone.enabled = audible;
            if (!audible)
            {
                return;
            }

            if (AudioListenerLocator.TryGetPosition(out Vector3 listener))
            {
                zone.transform.position = listener;
            }

            float level = currentReverbAmount <= 0.0001f ? Silent : 2000f * Mathf.Log10(currentReverbAmount);
            zone.room = Mathf.RoundToInt(Mathf.Max(Silent, currentRoom.Room + level));
            zone.roomHF = Mathf.RoundToInt(currentRoom.RoomHF);
            zone.roomLF = Mathf.RoundToInt(currentRoom.RoomLF);
            zone.decayTime = currentRoom.DecayTime;
            zone.decayHFRatio = currentRoom.DecayHFRatio;
            zone.reflections = Mathf.RoundToInt(Mathf.Max(Silent, currentRoom.Reflections + level));
            zone.reflectionsDelay = currentRoom.ReflectionsDelay;
            zone.reverb = Mathf.RoundToInt(Mathf.Max(Silent, currentRoom.Reverb + level));
            zone.reverbDelay = currentRoom.ReverbDelay;
            zone.HFReference = currentRoom.HFReference;
            zone.LFReference = currentRoom.LFReference;
            zone.diffusion = currentRoom.Diffusion;
            zone.density = currentRoom.Density;
        }

        private AudioHandle Start(SoundEvent sound, Vector3? position, Transform follow, bool loop)
        {
            if (sound == null)
            {
                return AudioHandle.None;
            }

            if (!sound.HasClips)
            {
                AudioWarnings.WarnEmptyOnce(sound);
                AudioActivity.Report(sound, position, AudioOutcome.NoClips);
                return AudioHandle.None;
            }

            float now = Time.unscaledTime;
            if (sound.MinRetriggerInterval > 0f
                && lastStartTimes.TryGetValue(sound, out float last)
                && now - last < sound.MinRetriggerInterval)
            {
                AudioActivity.Report(sound, position, AudioOutcome.TooSoon);
                return AudioHandle.None;
            }

            bool replaced = LimitInstances(sound);

            Voice voice = TakeVoice(out bool stole);
            AudioSource source = voice.Source;

            source.clip = sound.PickClip();
            source.loop = loop;
            source.transform.position = position ?? root.position;

            voice.Sound = sound;
            voice.Follow = follow;
            voice.Following = follow != null;
            voice.Positioned = position.HasValue;
            voice.VolumeScale = 1f;
            voice.PitchScale = 1f;
            voice.FadeDuration = -1f;
            voice.FadeElapsed = 0f;
            voice.FadeStartGain = 1f;
            voice.StartTime = now;
            voice.StartFrame = Time.frameCount;
            voice.PlayId = ++playCounter;
            voice.Active = true;
            Configure(voice, sound, position.HasValue);
            ApplyMuffle(voice, muffle > 0.001f, AudioMix.CutoffFor(muffle, muffledCutoff));

            source.Play();

            lastStartTimes[sound] = now;
            AudioActivity.Report(sound, position, stole ? AudioOutcome.StoleVoice : replaced ? AudioOutcome.ReplacedOldest : AudioOutcome.Played);
            return new AudioHandle(voice, voice.PlayId);
        }

        // Copies the event's settings onto the voice at start and again whenever the event is edited
        private static void Configure(Voice voice, SoundEvent sound, bool positioned)
        {
            AudioSource source = voice.Source;
            source.outputAudioMixerGroup = sound.Output;
            source.spatialBlend = positioned ? sound.SpatialBlend : 0f;
            source.minDistance = sound.MinDistance;
            source.maxDistance = sound.MaxDistance;

            // Sounds with no place in the world such as UI stay out of the room reverb
            source.reverbZoneMix = positioned ? sound.ReverbSend : 0f;
            voice.BaseVolume = sound.PickVolume();
            voice.BasePitch = sound.PickPitch();
            source.pitch = voice.BasePitch * voice.PitchScale;
            voice.Version = sound.Version;
            voice.ApplyVolume();
        }

        // Stops the oldest copies so a new one fits under the limit
        private bool LimitInstances(SoundEvent sound)
        {
            bool replaced = false;
            while (CountActive(sound) >= sound.MaxInstances)
            {
                Voice oldest = null;
                for (int i = 0; i < voices.Count; i++)
                {
                    Voice voice = voices[i];
                    if (!voice.Active || voice.Sound != sound)
                    {
                        continue;
                    }

                    if (oldest == null || IsBetterSteal(voice, oldest))
                    {
                        oldest = voice;
                    }
                }

                if (oldest == null)
                {
                    return replaced;
                }

                oldest.Release();
                replaced = true;
            }

            return replaced;
        }

        private Voice TakeVoice(out bool stole)
        {
            stole = false;
            for (int i = 0; i < voices.Count; i++)
            {
                if (!voices[i].Active && voices[i].Source != null)
                {
                    return voices[i];
                }
            }

            if (voices.Count < maxVoices)
            {
                return CreateVoice();
            }

            // Pool is full so steal the oldest one shot before touching loops
            Voice steal = null;
            for (int i = 0; i < voices.Count; i++)
            {
                Voice voice = voices[i];
                if (voice.Source == null)
                {
                    continue;
                }

                bool voiceIsLoop = voice.Source.loop;
                bool stealIsLoop = steal != null && steal.Source.loop;
                if (steal == null || (stealIsLoop && !voiceIsLoop) || (stealIsLoop == voiceIsLoop && IsBetterSteal(voice, steal)))
                {
                    steal = voice;
                }
            }

            if (steal == null)
            {
                voices.RemoveAll(v => v.Source == null);
                return CreateVoice();
            }

            steal.Release();
            stole = true;
            return steal;
        }

        // Fading voices go first then the oldest
        private static bool IsBetterSteal(Voice candidate, Voice current)
        {
            if (candidate.Fading != current.Fading)
            {
                return candidate.Fading;
            }

            return candidate.StartTime < current.StartTime;
        }

        private Voice CreateVoice()
        {
            GameObject host = new GameObject($"Voice {voices.Count}");
            host.transform.SetParent(root, false);

            AudioSource source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;

            // Off until something muffles so it costs nothing the rest of the time
            AudioLowPassFilter lowPass = host.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = AudioMix.OpenCutoff;
            lowPass.enabled = false;

            Voice voice = new Voice { Source = source, LowPass = lowPass };
            voices.Add(voice);
            return voice;
        }
    }
}
