// Every sound library and the sounds in it, plus sounds no library uses, for the Audio Studio's sound list
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Audio.EditorTools
{
    public static class AudioCatalog
    {
        public readonly struct Entry
        {
            public readonly string Slot;
            public readonly SoundEvent Sound;

            public Entry(string slot, SoundEvent sound)
            {
                Slot = slot;
                Sound = sound;
            }
        }

        public class Group
        {
            public SfxLibrary Library;
            public string Name;
            public readonly List<Entry> Entries = new List<Entry>();

            public int EmptyCount
            {
                get
                {
                    int count = 0;
                    foreach (Entry entry in Entries)
                    {
                        if (entry.Sound == null || !entry.Sound.HasClips)
                        {
                            count++;
                        }
                    }

                    return count;
                }
            }
        }

        public const string LooseGroupName = "Not in any library";

        public static List<Group> Build()
        {
            List<Group> groups = new List<Group>();
            HashSet<SoundEvent> listed = new HashSet<SoundEvent>();

            foreach (string guid in AssetDatabase.FindAssets("t:SfxLibrary"))
            {
                SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(AssetDatabase.GUIDToAssetPath(guid));
                if (library == null)
                {
                    continue;
                }

                Group group = new Group { Library = library, Name = library.name };
                foreach (FieldInfo field in SfxLibrary.BuiltInFields(library.GetType()))
                {
                    SoundEvent sound = field.GetValue(library) as SoundEvent;
                    group.Entries.Add(new Entry(ObjectNames.NicifyVariableName(field.Name), sound));
                    if (sound != null)
                    {
                        listed.Add(sound);
                    }
                }

                foreach (SoundSlot extra in library.ExtraSounds)
                {
                    group.Entries.Add(new Entry(string.IsNullOrWhiteSpace(extra.name) ? "(no name)" : extra.name, extra.sound));
                    if (extra.sound != null)
                    {
                        listed.Add(extra.sound);
                    }
                }

                groups.Add(group);
            }

            groups.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase));

            Group loose = new Group { Name = LooseGroupName };
            foreach (string guid in AssetDatabase.FindAssets("t:SoundEvent"))
            {
                SoundEvent sound = AssetDatabase.LoadAssetAtPath<SoundEvent>(AssetDatabase.GUIDToAssetPath(guid));
                if (sound != null && !listed.Contains(sound))
                {
                    loose.Entries.Add(new Entry(sound.EventName, sound));
                }
            }

            if (loose.Entries.Count > 0)
            {
                loose.Entries.Sort((a, b) => string.Compare(a.Slot, b.Slot, System.StringComparison.OrdinalIgnoreCase));
                groups.Add(loose);
            }

            return groups;
        }

        public static bool Matches(Group group, Entry entry, string search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            return Contains(group.Name, search) || Contains(entry.Slot, search) || (entry.Sound != null && Contains(entry.Sound.EventName, search));
        }

        private static bool Contains(string text, string search)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(search.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
