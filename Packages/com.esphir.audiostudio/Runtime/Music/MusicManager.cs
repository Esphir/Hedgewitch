// Crossfades title home explore and fight music, moves to fight while an enemy is near and plays a one time level intro
using UnityEngine;

namespace AudioStudio
{
    public enum MusicState
    {
        None,
        Title,
        Level,

        // Somewhere safe such as the cottage at the start of a run
        Home
    }

    [DisallowMultipleComponent]
    public class MusicManager : MonoBehaviour
    {
        // Seconds before the intro ends that the explore music is lined up to start
        private const double IntroLookahead = 0.15;

        [SerializeField] private MusicLibrary library;

        [Header("Crossfade")]
        [Tooltip("Seconds every track change takes to crossfade.")]
        [Min(0f)] [SerializeField] private float fadeTime = 1.5f;

        [Header("Fight music")]
        [Tooltip("Fight music starts when an alive enemy is this close to the player.")]
        [Min(0f)] [SerializeField] private float fightRange = 10f;

        [Tooltip("Seconds with no enemy in range before going back to explore music. Stops flipping at the edge of the range.")]
        [Min(0f)] [SerializeField] private float leaveFightDelay = 4f;

        [Tooltip("Seconds between enemy distance checks.")]
        [Min(0.02f)] [SerializeField] private float checkInterval = 0.2f;

        [Header("Effects")]
        [Tooltip("How much the music follows muffle effects such as low health. 0 keeps the music clear and 1 muffles it as much as everything else.")]
        [Range(0f, 1f)] [SerializeField] private float followMuffle = 0.6f;

        [Header("Sync")]
        [Tooltip("Start the incoming explore or fight track at the same point as the outgoing one. Use when both share tempo and length. Overrides Resume Explore.")]
        [SerializeField] private bool syncExploreAndFight;

        [Tooltip("When a fight ends the explore music carries on from where it stopped instead of starting again.")]
        [SerializeField] private bool resumeExplore = true;

        private static MusicManager instance;
        private static bool warnedMissing;

        private readonly AudioSource[] sources = new AudioSource[2];
        private readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[2];
        private readonly SoundEvent[] playing = new SoundEvent[2];
        private readonly float[] gains = new float[2];
        private readonly float[] targets = new float[2];
        private readonly float[] trackVolumes = new float[2];
        private int active;
        private MusicState state;
        private bool inFight;
        private float lastThreatTime = float.NegativeInfinity;
        private float nextCheckTime;

        // Where the explore music stopped so it can pick up there
        private AudioClip resumeClip;
        private int resumeSamples;

        // The level intro plays on its own source and hands over to explore without a gap
        private AudioSource introSource;
        private AudioLowPassFilter introFilter;
        private SoundEvent introTrack;
        private bool introPlaying;
        private bool exploreScheduled;
        private int scheduledIndex = -1;
        private double scheduledStart;

        public static MusicManager Instance => instance;

        public MusicState State => state;

        public bool InFight => inFight;

        public bool IntroPlaying => introPlaying;

        public SoundEvent CurrentTrack
        {
            get
            {
                if (introPlaying)
                {
                    return introTrack;
                }

                return sources[active] != null && sources[active].isPlaying ? playing[active] : null;
            }
        }

        public int CurrentTimeSamples
        {
            get
            {
                if (introPlaying)
                {
                    return introSource.timeSamples;
                }

                return sources[active] != null ? sources[active].timeSamples : 0;
            }
        }

        public static void SetState(MusicState next)
        {
            if (instance != null)
            {
                instance.Play(next);
                return;
            }

            if (!warnedMissing)
            {
                warnedMissing = true;
                Debug.LogWarning("[Audio] No MusicManager in the scene so music is off. Add the AudioSystem prefab.");
            }
        }

        public void Play(MusicState next)
        {
            state = next;
            CancelIntro();

            switch (next)
            {
                case MusicState.Title:
                    inFight = false;
                    CrossfadeTo(library != null ? library.TitleTrack : null, false);
                    break;

                case MusicState.Home:
                    inFight = false;
                    CrossfadeTo(library != null ? library.HomeTrack : null, false);
                    break;

                case MusicState.Level:
                    // A level start or restart begins the explore music fresh
                    ForgetResume();
                    nextCheckTime = Time.unscaledTime + checkInterval;
                    if (StartIntro())
                    {
                        break;
                    }

                    inFight = ThreatInRange();
                    lastThreatTime = inFight ? Time.unscaledTime : float.NegativeInfinity;
                    CrossfadeTo(LevelTrack(), false);
                    break;

                default:
                    inFight = false;
                    FadeOutAll();
                    break;
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(MusicLibrary tracks, float fade, float range, float leaveDelay, float interval, bool sync, bool resume = true)
        {
            library = tracks;
            fadeTime = fade;
            fightRange = range;
            leaveFightDelay = leaveDelay;
            checkInterval = interval;
            syncExploreAndFight = sync;
            resumeExplore = resume;
        }
#endif

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }

            instance = this;
            if (transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = CreateSource(i == 0 ? "Music A" : "Music B", true, out filters[i]);
            }

            introSource = CreateSource("Music Intro", false, out introFilter);
        }

        private AudioSource CreateSource(string sourceName, bool loop, out AudioLowPassFilter filter)
        {
            GameObject host = new GameObject(sourceName);
            host.transform.SetParent(transform, false);

            AudioSource source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = 0f;

            // Music never picks up cave reverb but can follow muffle
            source.reverbZoneMix = 0f;
            filter = host.AddComponent<AudioLowPassFilter>();
            filter.enabled = false;
            return source;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            if (introPlaying)
            {
                TickIntro();
            }
            else if (state == MusicState.Level && now >= nextCheckTime)
            {
                nextCheckTime = now + checkInterval;
                UpdateFight(now);
            }

            float step = fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f;
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource source = sources[i];
                gains[i] = Mathf.MoveTowards(gains[i], targets[i], step);
                source.volume = gains[i] * trackVolumes[i];

                if (gains[i] <= 0f && targets[i] <= 0f && source.isPlaying)
                {
                    StopSource(i);
                }
            }

            ApplyMuffle();
        }

        private void ApplyMuffle()
        {
            float amount = AudioMix.EffectiveMuffle * followMuffle;
            bool on = amount > 0.001f;
            float cutoff = AudioMix.CutoffFor(amount, AudioMixSettings.CurrentMuffledCutoff);
            for (int i = 0; i < filters.Length; i++)
            {
                SetMuffle(filters[i], on, cutoff);
            }

            SetMuffle(introFilter, on, cutoff);
        }

        private static void SetMuffle(AudioLowPassFilter filter, bool on, float cutoff)
        {
            if (filter == null)
            {
                return;
            }

            filter.enabled = on;
            if (on)
            {
                filter.cutoffFrequency = cutoff;
            }
        }

        private void UpdateFight(float now)
        {
            if (ThreatInRange())
            {
                lastThreatTime = now;
                if (!inFight)
                {
                    inFight = true;
                    CrossfadeTo(LevelTrack(), syncExploreAndFight);
                }
            }
            else if (inFight && now - lastThreatTime >= leaveFightDelay)
            {
                inFight = false;
                CrossfadeTo(LevelTrack(), syncExploreAndFight);
            }
        }

        private bool ThreatInRange()
        {
            Transform focus = AudioFocus.Target;
            return focus != null && MusicThreats.AnyWithin(focus.position, fightRange);
        }

        private SoundEvent LevelTrack()
        {
            if (library == null)
            {
                return null;
            }

            return inFight ? library.LevelFight : library.LevelExplore;
        }

        // Plays the level intro once and returns false when there is none so explore starts straight away
        private bool StartIntro()
        {
            SoundEvent intro = library != null ? library.LevelIntro : null;
            SoundEvent explore = library != null ? library.LevelExplore : null;
            if (intro == null || !intro.HasClips || explore == null || !explore.HasClips)
            {
                return false;
            }

            FadeOutAll();
            introSource.Stop();
            introSource.clip = intro.PickClip();
            introSource.outputAudioMixerGroup = intro.Output;
            introSource.pitch = Mathf.Pow(2f, intro.PitchOffset / 12f);
            introSource.volume = intro.Volume;
            introSource.Play();

            introTrack = intro;
            introPlaying = true;
            exploreScheduled = false;
            scheduledIndex = -1;

            // Fight music waits for the intro to finish then takes over as normal
            inFight = false;
            lastThreatTime = float.NegativeInfinity;
            return true;
        }

        private void TickIntro()
        {
            // Game paused so the intro is not moving
            if (AudioListener.pause)
            {
                return;
            }

            if (!exploreScheduled)
            {
                double remaining = IntroRemaining();
                if (remaining <= IntroLookahead)
                {
                    ScheduleExplore(remaining);
                }

                return;
            }

            if (AudioSettings.dspTime >= scheduledStart)
            {
                introPlaying = false;
                introTrack = null;
                active = scheduledIndex;
                nextCheckTime = Time.unscaledTime;
            }
        }

        private double IntroRemaining()
        {
            AudioClip clip = introSource.clip;
            if (clip == null || !introSource.isPlaying || clip.frequency <= 0)
            {
                return 0.0;
            }

            double seconds = (double)(clip.samples - introSource.timeSamples) / clip.frequency;
            return seconds / Mathf.Max(0.01f, Mathf.Abs(introSource.pitch));
        }

        // Starts explore on the sample the intro ends so the drums lead straight into it
        private void ScheduleExplore(double delay)
        {
            SoundEvent explore = library.LevelExplore;
            int index = gains[0] <= gains[1] ? 0 : 1;
            AudioSource source = sources[index];

            source.Stop();
            source.clip = explore.PickClip();
            source.outputAudioMixerGroup = explore.Output;
            source.pitch = Mathf.Pow(2f, explore.PitchOffset / 12f);
            source.volume = explore.Volume;
            scheduledStart = AudioSettings.dspTime + System.Math.Max(0.0, delay);
            source.PlayScheduled(scheduledStart);

            playing[index] = explore;
            trackVolumes[index] = explore.Volume;
            gains[index] = 1f;
            targets[index] = 1f;
            targets[1 - index] = 0f;
            scheduledIndex = index;
            exploreScheduled = true;
        }

        private void CancelIntro()
        {
            if (!introPlaying)
            {
                return;
            }

            introPlaying = false;
            introTrack = null;
            introSource.Stop();

            if (exploreScheduled && scheduledIndex >= 0)
            {
                sources[scheduledIndex].Stop();
                playing[scheduledIndex] = null;
                gains[scheduledIndex] = 0f;
                targets[scheduledIndex] = 0f;
            }

            exploreScheduled = false;
            scheduledIndex = -1;
        }

        private void CrossfadeTo(SoundEvent track, bool sync)
        {
            if (track == null || !track.HasClips)
            {
                AudioWarnings.WarnEmptyOnce(track);
                FadeOutAll();
                return;
            }

            int current = active;
            int other = 1 - active;

            if (playing[current] == track && sources[current].isPlaying)
            {
                targets[current] = 1f;
                targets[other] = 0f;
                return;
            }

            // Turning back mid fade reuses the outgoing source so the music never restarts
            if (playing[other] == track && sources[other].isPlaying)
            {
                active = other;
                targets[other] = 1f;
                targets[current] = 0f;
                return;
            }

            AudioSource incoming = sources[other];
            AudioSource outgoing = sources[current];

            // Explore picks up where the fight interrupted it
            bool resume = !sync && resumeExplore && resumeClip != null && library != null && track == library.LevelExplore;
            AudioClip clip = resume ? resumeClip : track.PickClip();
            int resumeAt = resume ? resumeSamples : -1;
            ForgetResume();

            StopSource(other);
            incoming.clip = clip;
            incoming.outputAudioMixerGroup = track.Output;
            incoming.pitch = Mathf.Pow(2f, track.PitchOffset / 12f);
            incoming.volume = 0f;
            incoming.Play();

            if (resumeAt >= 0 && resumeAt < clip.samples)
            {
                incoming.timeSamples = resumeAt;
            }
            else if (sync && outgoing.isPlaying && outgoing.clip != null && clip.samples > 0)
            {
                long scaled = (long)outgoing.timeSamples * clip.frequency / Mathf.Max(1, outgoing.clip.frequency);
                incoming.timeSamples = (int)(scaled % clip.samples);
            }

            playing[other] = track;
            trackVolumes[other] = track.Volume;
            gains[other] = 0f;
            targets[other] = 1f;
            targets[current] = 0f;
            active = other;
        }

        // Stops a source and remembers the explore position if that is what it was playing
        private void StopSource(int index)
        {
            AudioSource source = sources[index];
            if (resumeExplore && library != null && playing[index] == library.LevelExplore && source.isPlaying && source.clip != null)
            {
                resumeClip = source.clip;
                resumeSamples = source.timeSamples;
            }

            source.Stop();
            playing[index] = null;
        }

        private void ForgetResume()
        {
            resumeClip = null;
            resumeSamples = 0;
        }

        private void FadeOutAll()
        {
            targets[0] = 0f;
            targets[1] = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            warnedMissing = false;
        }
    }
}
