// One window for the audio engineer to tune every sound, the mix, music, low health, room reverb, ambience and to watch what plays
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioStudio.EditorTools
{
    public class AudioStudioWindow : EditorWindow
    {
        private enum Tab
        {
            Sounds,
            Mixer,
            Music,
            LowHealth,
            RoomReverb,
            Ambience,
            Activity
        }

        private static readonly string[] TabNames = { "Sounds", "Mixer", "Music", "Low Health", "Room Reverb", "Ambience", "Activity" };
        private const int LogLimit = 300;
        private const float TreeWidth = 300f;

        private static readonly List<AudioActivity.Entry> log = new List<AudioActivity.Entry>();
        private readonly List<AudioVoiceInfo> voiceBuffer = new List<AudioVoiceInfo>();
        private readonly HashSet<string> collapsed = new HashSet<string>();
        private readonly List<Object> selection = new List<Object>();

        private Tab tab;
        private string search = "";
        private List<AudioCatalog.Group> catalog;
        private Vector2 treeScroll;
        private Vector2 detailScroll;
        private Vector2 pageScroll;
        private Editor detailEditor;
        private Editor lowHealthEditor;
        private Editor presetEditor;
        private ReverbPreset selectedPreset;
        private SoundEvent lastClicked;
        private static bool pauseLog;
        private string logFilter = "";
        private float auditionHealth = 1f;
        private bool auditioning;
        private double nextRepaint;
        private string newBusName = "";
        private int newBusParent;

        [MenuItem("Tools/Audio Studio/Audio Studio", false, 0)]
        public static void Open()
        {
            AudioStudioWindow window = GetWindow<AudioStudioWindow>("Audio Studio");
            window.minSize = new Vector2(780f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            AudioActivity.Reported += Record;
            Refresh();
        }

        private void OnDisable()
        {
            AudioActivity.Reported -= Record;
            StopAuditions();
            DestroyImmediate(detailEditor);
            DestroyImmediate(lowHealthEditor);
            DestroyImmediate(presetEditor);
        }

        private void OnProjectChange()
        {
            Refresh();
            Repaint();
        }

        private void Update()
        {
            // Live views repaint a few times a second while the game runs
            if (Application.isPlaying && EditorApplication.timeSinceStartup >= nextRepaint)
            {
                nextRepaint = EditorApplication.timeSinceStartup + 0.15;
                Repaint();
            }
        }

        private void Refresh()
        {
            catalog = AudioCatalog.Build();
            selection.RemoveAll(o => o == null);
        }

        private static void Record(AudioActivity.Entry entry)
        {
            if (pauseLog)
            {
                return;
            }

            log.Add(entry);
            if (log.Count > LogLimit)
            {
                log.RemoveRange(0, log.Count - LogLimit);
            }
        }

        private void OnGUI()
        {
            DrawToolbar();
            switch (tab)
            {
                case Tab.Sounds:
                    DrawSounds();
                    break;
                case Tab.Mixer:
                    Page(DrawMixer);
                    break;
                case Tab.Music:
                    Page(DrawMusic);
                    break;
                case Tab.LowHealth:
                    Page(DrawLowHealth);
                    break;
                case Tab.RoomReverb:
                    Page(DrawReverb);
                    break;
                case Tab.Ambience:
                    Page(DrawAmbience);
                    break;
                case Tab.Activity:
                    DrawActivity();
                    break;
            }
        }

        private void Page(System.Action draw)
        {
            pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
            EditorGUILayout.Space(6f);
            draw();
            EditorGUILayout.Space(12f);
            EditorGUILayout.EndScrollView();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                tab = (Tab)GUILayout.Toolbar((int)tab, TabNames, EditorStyles.toolbarButton, GUILayout.Width(650f));
                GUILayout.FlexibleSpace();
                GUILayout.Label(new GUIContent("After playing", "What happens to audio changes made while the game was running."), EditorStyles.miniLabel);
                AudioLiveTuning.Choice = (AudioLiveTuning.AfterPlay)EditorGUILayout.EnumPopup(AudioLiveTuning.Choice, EditorStyles.toolbarPopup, GUILayout.Width(100f));
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("The game is running. Changes are heard straight away, and when you stop you can keep or undo them.", MessageType.None);
            }
        }

        // Sounds tab

        private void DrawSounds()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(TreeWidth)))
                {
                    DrawSoundTree();
                }

                GUILayout.Box(GUIContent.none, GUILayout.Width(1f), GUILayout.ExpandHeight(true));

                using (new EditorGUILayout.VerticalScope())
                {
                    DrawSoundDetail();
                }
            }
        }

        private void DrawSoundTree()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                if (GUILayout.Button(new GUIContent("↻", "Look for new libraries and sounds."), EditorStyles.miniButton, GUILayout.Width(24f)))
                {
                    Refresh();
                }
            }

            int empty = catalog.SelectMany(g => g.Entries).Count(e => e.Sound != null && !e.Sound.HasClips);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(empty == 0 ? "Every sound has clips" : $"{empty} sounds still need clips", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(empty == 0))
                {
                    if (GUILayout.Button(new GUIContent("Select Them", "Selects every sound that has no clips yet."), EditorStyles.miniButton))
                    {
                        Select(catalog.SelectMany(g => g.Entries).Where(e => e.Sound != null && !e.Sound.HasClips).Select(e => (Object)e.Sound).Distinct());
                    }
                }
            }

            treeScroll = EditorGUILayout.BeginScrollView(treeScroll);
            foreach (AudioCatalog.Group group in catalog)
            {
                List<AudioCatalog.Entry> shown = group.Entries.Where(e => AudioCatalog.Matches(group, e, search)).ToList();
                if (shown.Count == 0 && !string.IsNullOrWhiteSpace(search))
                {
                    continue;
                }

                bool open = !collapsed.Contains(group.Name) || !string.IsNullOrWhiteSpace(search);
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool nowOpen = EditorGUILayout.Foldout(open, GUIContent.none, true, EditorStyles.foldout);
                    if (nowOpen != open)
                    {
                        if (nowOpen)
                        {
                            collapsed.Remove(group.Name);
                        }
                        else
                        {
                            collapsed.Add(group.Name);
                        }
                    }

                    int missing = group.EmptyCount;
                    string label = missing > 0 ? $"{group.Name}  ({missing} need clips)" : group.Name;
                    GUIStyle style = selection.Count == 1 && selection[0] == group.Library ? Styles.SelectedBold : EditorStyles.boldLabel;
                    if (GUILayout.Button(label, style) && group.Library != null)
                    {
                        Select(new Object[] { group.Library });
                    }
                }

                if (!open)
                {
                    continue;
                }

                foreach (AudioCatalog.Entry entry in shown)
                {
                    DrawSoundRow(group, entry);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawSoundRow(AudioCatalog.Group group, AudioCatalog.Entry entry)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(18f);
                string icon = entry.Sound == null ? "○" : !entry.Sound.HasClips ? "⚠" : entry.Sound.Loop ? "↻" : "♪";
                GUIContent content = new GUIContent($"{icon}  {entry.Slot}", entry.Sound == null ? "No sound event in this slot." : $"{entry.Sound.EventName}{(entry.Sound.HasClips ? "" : " has no clips yet")}");
                bool selected = entry.Sound != null && selection.Contains(entry.Sound);
                GUIStyle style = selected ? Styles.Selected : entry.Sound != null && !entry.Sound.HasClips ? Styles.Warning : Styles.Row;
                if (GUILayout.Button(content, style))
                {
                    if (entry.Sound != null)
                    {
                        Click(entry.Sound);
                    }
                    else if (group.Library != null)
                    {
                        Select(new Object[] { group.Library });
                    }
                }

                if (entry.Sound != null && entry.Sound.HasClips && GUILayout.Button(new GUIContent("▶", "Preview"), EditorStyles.miniButton, GUILayout.Width(22f)))
                {
                    SoundPreview.Play(entry.Sound);
                }
            }
        }

        // Click selects one, Ctrl adds or removes one and Shift selects a run
        private void Click(SoundEvent sound)
        {
            Event current = Event.current;
            if (current.control || current.command)
            {
                if (!selection.Remove(sound))
                {
                    selection.RemoveAll(o => !(o is SoundEvent));
                    selection.Add(sound);
                }
            }
            else if (current.shift && lastClicked != null)
            {
                List<SoundEvent> order = catalog.SelectMany(g => g.Entries.Where(e => AudioCatalog.Matches(g, e, search))).Select(e => e.Sound).Where(s => s != null).Distinct().ToList();
                int a = order.IndexOf(lastClicked);
                int b = order.IndexOf(sound);
                if (a >= 0 && b >= 0)
                {
                    Select(order.GetRange(Mathf.Min(a, b), Mathf.Abs(a - b) + 1).Cast<Object>());
                }
            }
            else
            {
                Select(new Object[] { sound });
            }

            lastClicked = sound;
            GUI.FocusControl(null);
        }

        private void Select(IEnumerable<Object> objects)
        {
            selection.Clear();
            selection.AddRange(objects.Where(o => o != null));
            GUI.FocusControl(null);
        }

        private void DrawSoundDetail()
        {
            if (selection.Count == 0)
            {
                EditorGUILayout.HelpBox("Pick a sound on the left to tune it. Ctrl click to pick several and change them all at once. Click a library name to add new sounds to it.", MessageType.Info);
                return;
            }

            Object first = selection[0];
            using (new EditorGUILayout.HorizontalScope())
            {
                string title = selection.Count == 1 ? first.name : $"{selection.Count} sounds";
                GUILayout.Label(title, EditorStyles.largeLabel);
                GUILayout.FlexibleSpace();

                if (first is SoundEvent sound)
                {
                    using (new EditorGUI.DisabledScope(!sound.HasClips))
                    {
                        if (GUILayout.Button("▶ Preview", GUILayout.Width(80f)))
                        {
                            SoundPreview.Play(sound);
                        }
                    }

                    if (GUILayout.Button("■ Stop", GUILayout.Width(60f)))
                    {
                        SoundPreview.Stop();
                    }
                }

                if (GUILayout.Button("Show In Project", GUILayout.Width(110f)))
                {
                    EditorGUIUtility.PingObject(first);
                    Selection.activeObject = first;
                }
            }

            Editor.CreateCachedEditor(selection.ToArray(), null, ref detailEditor);
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
            EditorGUI.BeginChangeCheck();
            detailEditor.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
            {
                Refresh();
            }

            EditorGUILayout.EndScrollView();
        }

        // Mixer tab

        private void DrawMixer()
        {
            AudioMixSettings settings = MixSettings(true);
            if (settings == null)
            {
                return;
            }

            Heading("Bus levels", "The level of each part of the mix in decibels. The player's own volume sliders still work on top. Mute and Solo are only for listening and are never saved.");
            if (Application.isPlaying && AudioManager.HasInstance && AudioManager.Backend is IAudioVoiceList listing)
            {
                listing.DescribeVoices(voiceBuffer);
            }

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath);
            foreach (AudioMixSettings.Bus bus in settings.Buses.ToList())
            {
                DrawBusRow(settings, bus, mixer);
            }

            EditorGUILayout.Space();
            DrawAddBus(settings, mixer);

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clear Mutes And Solos", GUILayout.Width(170f)))
                {
                    AudioVolume.Muted.Clear();
                    AudioVolume.Soloed.Clear();
                    ApplyBuses();
                }

                if (GUILayout.Button(new GUIContent("Read Buses From Mixer", "Lists any bus that was added in the Unity Audio Mixer and is missing here."), GUILayout.Width(170f)))
                {
                    Undo.RecordObject(settings, "Read Buses From Mixer");
                    AudioEffectsSetup.SyncBuses(settings, mixer);
                }

                if (GUILayout.Button(new GUIContent("Open Unity Audio Mixer", "For mixer effects such as compressors and EQ on a bus."), GUILayout.Width(180f)))
                {
                    Selection.activeObject = mixer;
                    EditorApplication.ExecuteMenuItem("Window/Audio/Audio Mixer");
                }
            }

            if (Application.isPlaying && AudioManager.HasInstance && AudioManager.Backend is IAudioVoiceList voices)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField($"Sounds playing now: {voiceBuffer.Count} of {voices.VoiceLimit}", EditorStyles.miniBoldLabel);
            }
        }

        private void DrawBusRow(AudioMixSettings settings, AudioMixSettings.Bus bus, AudioMixer mixer)
        {
            int depth = settings.DepthOf(bus.name);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(depth * 16f);
                bool missing = mixer != null && bus.name != AudioMixSettings.MasterBus && AudioMixerTools.FindGroup(mixer, bus.name) == null;
                GUILayout.Label(new GUIContent(missing ? $"\u26a0 {bus.name}" : bus.name, missing ? "This bus is not in the mixer. Press Read Buses From Mixer or add it in the Unity Audio Mixer." : bus.name), missing ? Styles.Warning : EditorStyles.label, GUILayout.Width(Mathf.Max(60f, 130f - depth * 16f)));

                EditorGUI.BeginChangeCheck();
                float level = EditorGUILayout.Slider(bus.decibels, -40f, 10f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(settings, "Change Bus Level");
                    settings.SetLevel(bus.name, level);
                    EditorUtility.SetDirty(settings);
                    ApplyBuses();
                }

                GUILayout.Label("dB", GUILayout.Width(20f));
                ToggleSet(AudioVolume.Muted, bus.name, "M", "Mute this bus while listening.");
                ToggleSet(AudioVolume.Soloed, bus.name, "S", "Hear only this bus and the buses it feeds or is fed by.");

                if (Application.isPlaying && AudioManager.HasInstance)
                {
                    int count = voiceBuffer.Count(v => v.Sound != null && v.Sound.Output != null && v.Sound.Output.name == bus.name);
                    GUILayout.Label(count > 0 ? $"{count} playing" : "", EditorStyles.miniLabel, GUILayout.Width(64f));
                }
            }
        }

        // A new bus goes into the mixer with its own exposed volume and into the mix settings in one step
        private void DrawAddBus(AudioMixSettings settings, AudioMixer mixer)
        {
            string[] parents = settings.Buses.Select(b => b.name).ToArray();
            if (parents.Length == 0)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("New bus", GUILayout.Width(60f));
                newBusName = EditorGUILayout.TextField(newBusName, GUILayout.Width(140f));
                GUILayout.Label("feeds", GUILayout.Width(40f));
                newBusParent = EditorGUILayout.Popup(Mathf.Clamp(newBusParent, 0, parents.Length - 1), parents, GUILayout.Width(120f));
                string clean = SoundLibraryTools.CleanName(newBusName);
                using (new EditorGUI.DisabledScope(clean.Length == 0 || settings.HasBus(clean) || mixer == null))
                {
                    if (GUILayout.Button("Add Bus", GUILayout.Width(80f)))
                    {
                        Undo.RecordObject(settings, "Add Bus");
                        string parent = parents[Mathf.Clamp(newBusParent, 0, parents.Length - 1)];
                        AudioMixerTools.EnsureGroup(mixer, clean, parent);
                        settings.AddBus(clean, parent);
                        EditorUtility.SetDirty(settings);
                        AssetDatabase.SaveAssets();
                        newBusName = "";
                        ApplyBuses();
                    }
                }
            }
        }

        private void ToggleSet(HashSet<string> set, string bus, string label, string tooltip)
        {
            bool on = set.Contains(bus);
            bool now = GUILayout.Toggle(on, new GUIContent(label, tooltip), EditorStyles.miniButton, GUILayout.Width(24f));
            if (now == on)
            {
                return;
            }

            if (now)
            {
                set.Add(bus);
            }
            else
            {
                set.Remove(bus);
            }

            ApplyBuses();
        }

        private static void ApplyBuses()
        {
            if (Application.isPlaying && AudioManager.HasInstance)
            {
                AudioVolume.ApplyAll();
            }
        }

        // Music tab

        private static readonly (string field, string label)[] MusicSettings =
        {
            ("fadeTime", "Crossfade Time"),
            ("fightRange", "Fight Range"),
            ("leaveFightDelay", "Leave Fight Delay"),
            ("checkInterval", "Enemy Check Interval"),
            ("resumeExplore", "Resume Explore"),
            ("syncExploreAndFight", "Sync Explore And Fight"),
            ("followMuffle", "Music Follows Muffle")
        };

        // The music manager lives on the AudioSystem prefab so these edit the prefab and the running copy while playing
        private void DrawMusic()
        {
            Heading("Music", "How the level music moves between explore and fight tracks. The tracks themselves, including the Home track for the cottage, are picked on the Sounds tab.");
            GameObject system = AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioPaths.SystemPrefabPath);
            MusicManager music = system != null ? system.GetComponent<MusicManager>() : null;
            if (music == null)
            {
                EditorGUILayout.HelpBox("No music manager was found on the AudioSystem prefab. Run Tools > Audio Studio > Set Up Audio Studio first.", MessageType.Info);
                return;
            }

            SerializedObject data = new SerializedObject(music);
            DrawMusicGroup(data, "Switching", "fadeTime", "fightRange", "leaveFightDelay", "checkInterval");
            EditorGUILayout.Space();
            DrawMusicGroup(data, "Where the track starts", "resumeExplore", "syncExploreAndFight");
            if (data.FindProperty("syncExploreAndFight").boolValue && data.FindProperty("resumeExplore").boolValue)
            {
                EditorGUILayout.HelpBox("Sync is on, so it decides where tracks start and Resume Explore is ignored.", MessageType.None);
            }

            EditorGUILayout.Space();
            DrawMusicGroup(data, "Effects", "followMuffle");

            if (data.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(music);
                CopyToLiveMusic(data);
            }

            if (Application.isPlaying && MusicManager.Instance != null)
            {
                EditorGUILayout.Space();
                MusicManager live = MusicManager.Instance;
                string now = live.State == MusicState.Home ? "Home" : live.State == MusicState.Title ? "Title" : live.IntroPlaying ? "Level intro" : live.InFight ? "Fight" : "Explore";
                EditorGUILayout.LabelField("Playing now", now);
                Repaint();
            }
        }

        private static void DrawMusicGroup(SerializedObject data, string title, params string[] fields)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            foreach (string field in fields)
            {
                SerializedProperty property = data.FindProperty(field);
                if (property == null)
                {
                    continue;
                }

                string label = MusicSettings.First(setting => setting.field == field).label;
                EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
            }
        }

        // The running game uses its own copy of the prefab so changes are passed on to be heard straight away
        private static void CopyToLiveMusic(SerializedObject source)
        {
            if (!Application.isPlaying || MusicManager.Instance == null)
            {
                return;
            }

            SerializedObject live = new SerializedObject(MusicManager.Instance);
            foreach ((string field, string _) in MusicSettings)
            {
                SerializedProperty property = source.FindProperty(field);
                if (property != null)
                {
                    live.CopyFromSerializedProperty(property);
                }
            }

            live.ApplyModifiedPropertiesWithoutUndo();
        }

        // Low health tab

        private void DrawLowHealth()
        {
            Heading("Low health", "As the player's health runs low the world muffles and a warning sound such as a heartbeat rises on top. Curves go from just below the start point (left) to almost dead (right).");
            LowHealthAudio lowHealth = AssetDatabase.LoadAssetAtPath<LowHealthAudio>(AudioEffectsSetup.LowHealthPath);
            if (lowHealth == null)
            {
                if (GUILayout.Button("Create Low Health Settings", GUILayout.Width(220f)))
                {
                    AudioEffectsSetup.EnsureLowHealth(AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath));
                }

                return;
            }

            Editor.CreateCachedEditor(lowHealth, null, ref lowHealthEditor);
            lowHealthEditor.OnInspectorGUI();

            AudioMixSettings settings = MixSettings(false);
            if (settings != null)
            {
                EditorGUILayout.Space();
                SerializedObject data = new SerializedObject(settings);
                EditorGUILayout.PropertyField(data.FindProperty("muffledCutoff"), new GUIContent("Fully Muffled Cutoff (Hz)"));
                data.ApplyModifiedProperties();
            }

            DrawMusicFollow();

            EditorGUILayout.Space();
            Heading("Audition", Application.isPlaying
                ? "Drag the slider to hear the game at that health. Let go of Hold to go back to the real health."
                : "Drag the slider, then preview any sound on the Sounds tab to hear it muffled at that health.");

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                auditionHealth = EditorGUILayout.Slider("Health", auditionHealth, 0f, 1f);
                auditioning = GUILayout.Toggle(auditioning, "Hold", EditorStyles.miniButton, GUILayout.Width(50f));
                if (EditorGUI.EndChangeCheck())
                {
                    ApplyAudition(lowHealth);
                }
            }

            float danger = lowHealth.DangerFor(auditionHealth);
            EditorGUILayout.LabelField(" ", danger < 0f ? "Healthy: no effect" : $"Muffle {lowHealth.MuffleFor(danger) * 100f:F0}%, warning volume {lowHealth.OverlayVolumeFor(danger) * 100f:F0}%", EditorStyles.miniLabel);

            if (!Application.isPlaying && lowHealth.Overlay != null)
            {
                using (new EditorGUI.DisabledScope(!lowHealth.Overlay.HasClips))
                {
                    if (GUILayout.Button(lowHealth.Overlay.HasClips ? "▶ Preview Warning Sound" : "Warning sound has no clips yet", GUILayout.Width(220f)))
                    {
                        SoundPreview.Play(lowHealth.Overlay);
                    }
                }
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField(" ", $"Muffle in the game now: {AudioMix.EffectiveMuffle * 100f:F0}%", EditorStyles.miniBoldLabel);
            }
        }

        private void ApplyAudition(LowHealthAudio lowHealth)
        {
            if (!auditioning)
            {
                StopAuditions();
                return;
            }

            if (Application.isPlaying)
            {
                LowHealthMix.HealthOverride = auditionHealth;
                AudioMix.MuffleOverride = null;
            }
            else
            {
                AudioMix.MuffleOverride = lowHealth.MuffleFor(lowHealth.DangerFor(auditionHealth));
            }
        }

        private void StopAuditions()
        {
            auditioning = false;
            LowHealthMix.HealthOverride = null;
            AudioMix.MuffleOverride = null;
        }

        // The music manager lives on the AudioSystem prefab, so its muffle setting is edited there
        private static void DrawMusicFollow()
        {
            GameObject system = AssetDatabase.LoadAssetAtPath<GameObject>(AudioStudioPaths.SystemPrefabPath);
            MusicManager music = system != null ? system.GetComponent<MusicManager>() : null;
            if (music == null)
            {
                return;
            }

            SerializedObject data = new SerializedObject(music);
            EditorGUILayout.PropertyField(data.FindProperty("followMuffle"), new GUIContent("Music Follows Muffle", "0 keeps the music clear and 1 muffles it as much as everything else."));
            if (data.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(system);
                CopyToLiveMusic(data);
            }
        }

        // Room reverb tab

        private void DrawReverb()
        {
            Heading("Room reverb", "Place a Reverb Area over a cave or room. While the player stands in it every sound gets that room's reverb, blending in over the area's edge. Each sound's Reverb Send sets how much it picks up.");
            AudioMixSettings settings = MixSettings(false);
            if (settings != null)
            {
                SerializedObject data = new SerializedObject(settings);
                EditorGUILayout.PropertyField(data.FindProperty("reverbBlendTime"));
                EditorGUILayout.PropertyField(data.FindProperty("outdoorReverb"));
                data.ApplyModifiedProperties();
            }

            if (Application.isPlaying)
            {
                string now = AudioMix.Reverb != null ? $"{AudioMix.Reverb.name} at {AudioMix.ReverbAmount * 100f:F0}%" : "dry, no room";
                EditorGUILayout.LabelField(" ", $"Heard now: {now}", EditorStyles.miniBoldLabel);
            }

            EditorGUILayout.Space();
            Heading("Rooms", "Click a room to tune it.");
            List<ReverbPreset> presets = FindAssets<ReverbPreset>();
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (ReverbPreset preset in presets)
                {
                    if (GUILayout.Toggle(selectedPreset == preset, preset.name.Replace("Reverb_", ""), EditorStyles.miniButton) && selectedPreset != preset)
                    {
                        selectedPreset = preset;
                    }
                }

                if (GUILayout.Button("+ New Room", EditorStyles.miniButton, GUILayout.Width(90f)))
                {
                    selectedPreset = CreatePreset();
                }
            }

            if (selectedPreset != null)
            {
                Editor.CreateCachedEditor(selectedPreset, null, ref presetEditor);
                presetEditor.OnInspectorGUI();
            }

            EditorGUILayout.Space();
            Heading("Reverb Areas in open scenes", "Select one to move or resize it in the Scene view.");
            foreach (ReverbArea area in FindObjectsByType<ReverbArea>(FindObjectsInactive.Include))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(area.name, GUILayout.Width(200f));
                    GUILayout.Label(area.Preset != null ? area.Preset.name : "no room set", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(60f)))
                    {
                        Selection.activeGameObject = area.gameObject;
                        SceneView.lastActiveSceneView?.FrameSelected();
                    }
                }
            }

            if (GUILayout.Button("Add Reverb Area To Scene", GUILayout.Width(200f)))
            {
                GameObject made = CreateInScene("Reverb Area");
                ReverbArea area = made.AddComponent<ReverbArea>();
                area.EditorConfigure(presets.FirstOrDefault(p => p.name.Contains("Cave")) ?? presets.FirstOrDefault(), ReverbArea.AreaShape.Box, new Vector3(20f, 8f, 20f), 10f, 3f);
            }
        }

        private static ReverbPreset CreatePreset()
        {
            AudioStudioSetup.EnsureFolder(AudioEffectsSetup.ReverbFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{AudioEffectsSetup.ReverbFolder}/Reverb_NewRoom.asset");
            ReverbPreset preset = CreateInstance<ReverbPreset>();
            AudioEffectsSetup.CopyUnityRoom(preset, AudioReverbPreset.Room);
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            return preset;
        }

        // Ambience tab

        private void DrawAmbience()
        {
            Heading("Nature ambience", "Put an Ambience Emitter on foliage, water or any environment asset. Its loop plays while the player is within the loop sound's Max Distance, and its occasional sounds pop up nearby now and then. Box and Sphere emitters cover a whole patch.");
            AudioMixSettings settings = MixSettings(false);
            if (settings != null)
            {
                SerializedObject data = new SerializedObject(settings);
                EditorGUILayout.PropertyField(data.FindProperty("maxAmbienceLoops"));
                EditorGUILayout.PropertyField(data.FindProperty("maxCopiesOfOneLoop"));
                EditorGUILayout.PropertyField(data.FindProperty("ambienceFadeIn"));
                EditorGUILayout.PropertyField(data.FindProperty("ambienceFadeOut"));
                data.ApplyModifiedProperties();
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField(" ", $"Nature loops playing now: {AmbienceSystem.PlayingLoops}", EditorStyles.miniBoldLabel);
            }

            EditorGUILayout.Space();
            Heading("Emitters in open scenes", "Emitters on prefabs show up once the prefab is in an open scene.");
            foreach (AmbienceEmitter emitter in FindObjectsByType<AmbienceEmitter>(FindObjectsInactive.Include))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string state = Application.isPlaying && AmbienceSystem.IsPlaying(emitter) ? "♪ " : "";
                    GUILayout.Label(state + emitter.name, GUILayout.Width(200f));
                    string sounds = string.Join(", ", new[] { emitter.Loop, emitter.OneShots }.Where(s => s != null).Select(s => s.EventName));
                    GUILayout.Label(sounds.Length > 0 ? sounds : "no sounds set", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(60f)))
                    {
                        Selection.activeGameObject = emitter.gameObject;
                        SceneView.lastActiveSceneView?.FrameSelected();
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Emitter To Scene", GUILayout.Width(170f)))
                {
                    CreateInScene("Ambience Emitter").AddComponent<AmbienceEmitter>();
                }

                using (new EditorGUI.DisabledScope(Selection.activeGameObject == null || Selection.activeGameObject.GetComponent<AmbienceEmitter>() != null))
                {
                    if (GUILayout.Button(new GUIContent("Add To Selected Object", "Adds an emitter to the object selected in the Hierarchy or an open prefab, such as a bush."), GUILayout.Width(180f)))
                    {
                        Undo.AddComponent<AmbienceEmitter>(Selection.activeGameObject);
                    }
                }
            }

            EditorGUILayout.Space();
            Heading("Ambience sounds", "Pick these in an emitter's Loop or One Shots, or add your own to the AmbienceSfx library.");
            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AudioEffectsSetup.AmbienceLibraryPath);
            if (library != null)
            {
                foreach (SoundSlot slot in library.ExtraSounds)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label($"{slot.name}{(slot.sound != null && slot.sound.Loop ? " (loop)" : "")}", GUILayout.Width(200f));
                        GUILayout.Label(slot.sound == null ? "no event" : slot.sound.HasClips ? "" : "needs clips", EditorStyles.miniLabel);
                        GUILayout.FlexibleSpace();
                        if (slot.sound != null && GUILayout.Button("Edit", EditorStyles.miniButton, GUILayout.Width(50f)))
                        {
                            tab = Tab.Sounds;
                            Select(new Object[] { slot.sound });
                        }
                    }
                }
            }
        }

        // Activity tab

        private void DrawActivity()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                pauseLog = GUILayout.Toggle(pauseLog, "Pause", EditorStyles.toolbarButton, GUILayout.Width(50f));
                if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(50f)))
                {
                    log.Clear();
                }

                GUILayout.Space(8f);
                logFilter = EditorGUILayout.TextField(logFilter, EditorStyles.toolbarSearchField, GUILayout.Width(220f));
                GUILayout.FlexibleSpace();
            }

            if (!Application.isPlaying && log.Count == 0)
            {
                EditorGUILayout.HelpBox("Press Play to see every sound the game asks for, whether it played, and what is playing right now.", MessageType.Info);
                return;
            }

            if (Application.isPlaying && AudioManager.HasInstance && AudioManager.Backend is IAudioVoiceList voices)
            {
                voices.DescribeVoices(voiceBuffer);
                EditorGUILayout.LabelField($"Playing now: {voiceBuffer.Count} of {voices.VoiceLimit} voices", EditorStyles.boldLabel);
                foreach (IGrouping<SoundEvent, AudioVoiceInfo> playing in voiceBuffer.Where(v => v.Sound != null).GroupBy(v => v.Sound).OrderBy(g => g.Key.name))
                {
                    AudioVoiceInfo first = playing.First();
                    EditorGUILayout.LabelField($"   {playing.Key.EventName}{(playing.Count() > 1 ? $" ×{playing.Count()}" : "")}", $"{(first.Looping ? "loop" : "one shot")}, {(first.Positioned ? "3D" : "2D")}, volume {first.Volume:F2}");
                }

                EditorGUILayout.Space();
            }

            EditorGUILayout.LabelField("Recent sounds, newest first", EditorStyles.boldLabel);
            pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
            for (int i = log.Count - 1; i >= 0; i--)
            {
                AudioActivity.Entry entry = log[i];
                if (entry.Sound == null || (!string.IsNullOrWhiteSpace(logFilter) && entry.Sound.EventName.IndexOf(logFilter, System.StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{entry.Time,7:F2}s", EditorStyles.miniLabel, GUILayout.Width(60f));
                    if (GUILayout.Button(entry.Sound.EventName, Styles.Row, GUILayout.Width(220f)))
                    {
                        tab = Tab.Sounds;
                        Select(new Object[] { entry.Sound });
                    }

                    GUILayout.Label(Describe(entry.Outcome), entry.Outcome == AudioOutcome.Played ? EditorStyles.miniLabel : Styles.WarningMini, GUILayout.Width(250f));
                    GUILayout.Label(entry.Position.HasValue ? $"at {entry.Position.Value.x:F0}, {entry.Position.Value.y:F0}, {entry.Position.Value.z:F0}" : "2D", EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private static string Describe(AudioOutcome outcome)
        {
            switch (outcome)
            {
                case AudioOutcome.NoClips:
                    return "silent: no clips yet";
                case AudioOutcome.TooSoon:
                    return "skipped: retriggered too soon";
                case AudioOutcome.ReplacedOldest:
                    return "played, stopped its oldest copy";
                case AudioOutcome.StoleVoice:
                    return "played, all voices busy so one was cut";
                default:
                    return "played";
            }
        }

        // Shared helpers

        private static AudioMixSettings MixSettings(bool offerCreate)
        {
            AudioMixSettings settings = AssetDatabase.LoadAssetAtPath<AudioMixSettings>(AudioEffectsSetup.MixSettingsPath);
            if (settings == null && offerCreate)
            {
                EditorGUILayout.HelpBox("There are no mix settings yet.", MessageType.Warning);
                if (GUILayout.Button("Create Mix Settings", GUILayout.Width(180f)))
                {
                    AudioEffectsSetup.EnsureAll(AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioStudioPaths.MixerPath));
                }
            }

            // While playing the running game uses the same asset so edits are heard live
            if (settings != null && Application.isPlaying && AudioMixSettings.Active == null)
            {
                AudioMixSettings.Active = settings;
            }

            return settings;
        }

        private static void Heading(string title, string help)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(help, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(2f);
        }

        private static List<T> FindAssets<T>() where T : Object
        {
            return AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset != null)
                .OrderBy(asset => asset.name)
                .ToList();
        }

        // New objects land where the Scene view is looking
        private static GameObject CreateInScene(string objectName)
        {
            GameObject made = new GameObject(objectName);
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                made.transform.position = view.pivot;
            }

            Undo.RegisterCreatedObjectUndo(made, $"Add {objectName}");
            Selection.activeGameObject = made;
            return made;
        }

        private static class Styles
        {
            public static readonly GUIStyle Row = new GUIStyle(EditorStyles.label) { padding = new RectOffset(2, 2, 1, 1) };

            public static readonly GUIStyle Selected = new GUIStyle(Row)
            {
                normal = { background = Tint(new Color(0.24f, 0.48f, 0.9f, 0.45f)), textColor = Color.white }
            };

            public static readonly GUIStyle SelectedBold = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { background = Tint(new Color(0.24f, 0.48f, 0.9f, 0.45f)), textColor = Color.white }
            };

            public static readonly GUIStyle Warning = new GUIStyle(Row) { normal = { textColor = new Color(0.95f, 0.7f, 0.25f) } };

            public static readonly GUIStyle WarningMini = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.95f, 0.7f, 0.25f) } };

            private static Texture2D Tint(Color colour)
            {
                Texture2D texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                texture.SetPixel(0, 0, colour);
                texture.Apply();
                return texture;
            }
        }
    }
}
