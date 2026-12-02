// Builds mixers, adds buses with exposed volumes and reads a mixer's bus tree through the editor's own mixer controller
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioStudio.EditorTools
{
    public static class AudioMixerTools
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // Unity has no public API for building mixers so these reach the editor's internal mixer types
        private static readonly Assembly EditorAssembly = typeof(UnityEditor.Editor).Assembly;
        private static readonly Type ControllerType = EditorAssembly.GetType("UnityEditor.Audio.AudioMixerController", true);
        private static readonly Type GroupType = EditorAssembly.GetType("UnityEditor.Audio.AudioMixerGroupController", true);

        public static AudioMixerGroup FindGroup(AudioMixer mixer, string groupName)
        {
            if (mixer == null || string.IsNullOrEmpty(groupName))
            {
                return null;
            }

            foreach (AudioMixerGroup match in mixer.FindMatchingGroups(groupName))
            {
                if (match.name == groupName)
                {
                    return match;
                }
            }

            return null;
        }

        // A new mixer with Master and every listed bus under its parent, each with an exposed volume
        public static AudioMixer CreateMixer(string path, IEnumerable<(string name, string parent)> buses)
        {
            object controller = ControllerType.GetMethod("CreateMixerControllerAtPath", All).Invoke(null, new object[] { path });
            object master = ControllerType.GetProperty("masterGroup", All).GetValue(controller);
            AddDefaultView(controller, master);
            ExposeVolume(controller, master, AudioVolume.ParameterName(AudioMixSettings.MasterBus));

            AudioMixer mixer = (AudioMixer)controller;
            foreach ((string name, string parent) in buses)
            {
                if (name != AudioMixSettings.MasterBus)
                {
                    EnsureGroup(mixer, name, parent, false);
                }
            }

            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        }

        // Adds a bus under its parent with an exposed NameVolume parameter unless it is already there
        public static AudioMixerGroup EnsureGroup(AudioMixer mixer, string name, string parent, bool save = true)
        {
            AudioMixerGroup existing = FindGroup(mixer, name);
            if (existing != null || mixer == null || string.IsNullOrWhiteSpace(name))
            {
                return existing;
            }

            object controller = mixer;
            object parentGroup = FindGroup(mixer, parent) ?? ControllerType.GetProperty("masterGroup", All).GetValue(controller);
            object group = ControllerType.GetMethod("CreateNewGroup", All).Invoke(controller, new object[] { name, false });
            ControllerType.GetMethod("AddChildToParent", All).Invoke(controller, new[] { group, parentGroup });
            AddToView(controller, group);
            ExposeVolume(controller, group, AudioVolume.ParameterName(name));

            EditorUtility.SetDirty(mixer);
            if (save)
            {
                AssetDatabase.SaveAssets();
            }

            return FindGroup(mixer, name);
        }

        // Every bus below Master with the bus it feeds, parents before children
        public static List<(string name, string parent)> ReadHierarchy(AudioMixer mixer)
        {
            List<(string, string)> found = new List<(string, string)>();
            if (mixer == null)
            {
                return found;
            }

            object master = ControllerType.GetProperty("masterGroup", All).GetValue(mixer);
            PropertyInfo children = GroupType.GetProperty("children", All);
            Queue<object> open = new Queue<object>();
            open.Enqueue(master);
            while (open.Count > 0)
            {
                object group = open.Dequeue();
                string parentName = ((UnityEngine.Object)group).name;
                foreach (object child in (Array)children.GetValue(group))
                {
                    found.Add((((UnityEngine.Object)child).name, parentName));
                    open.Enqueue(child);
                }
            }

            return found;
        }

        private static void ExposeVolume(object controller, object group, string parameterName)
        {
            Type pathType = EditorAssembly.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
            Type parameterPathBase = EditorAssembly.GetType("UnityEditor.Audio.AudioParameterPath", true);
            GUID volume = (GUID)GroupType.GetMethod("GetGUIDForVolume", All).Invoke(group, null);
            ConstructorInfo makePath = pathType.GetConstructor(All, null, new[] { GroupType, typeof(GUID) }, null);
            ControllerType.GetMethod("AddExposedParameter", All, null, new[] { parameterPathBase }, null).Invoke(controller, new[] { makePath.Invoke(new[] { group, (object)volume }) });

            // New exposed parameters are called MyExposedParam so give it the name the game asks for
            PropertyInfo exposedProperty = ControllerType.GetProperty("exposedParameters", All);
            Array exposed = (Array)exposedProperty.GetValue(controller);
            Type exposedType = exposed.GetType().GetElementType();
            FieldInfo guidField = exposedType.GetField("guid", All);
            FieldInfo nameField = exposedType.GetField("name", All);
            for (int i = 0; i < exposed.Length; i++)
            {
                object entry = exposed.GetValue(i);
                if ((GUID)guidField.GetValue(entry) == volume)
                {
                    nameField.SetValue(entry, parameterName);
                    exposed.SetValue(entry, i);
                }
            }

            exposedProperty.SetValue(controller, exposed);
        }

        // A fresh controller has no group view so the mixer window would show nothing
        private static void AddDefaultView(object controller, object master)
        {
            Type viewType = EditorAssembly.GetType("UnityEditor.Audio.MixerGroupView");
            PropertyInfo views = ControllerType.GetProperty("views", All);
            PropertyInfo groupId = GroupType.GetProperty("groupID", All);
            if (viewType == null || views == null || groupId == null)
            {
                Debug.LogWarning("[Audio] Could not add a default mixer view. Open the mixer and add one by hand if groups are hidden.");
                return;
            }

            object view = Activator.CreateInstance(viewType);
            viewType.GetField("name", All).SetValue(view, "View");
            viewType.GetField("guids", All).SetValue(view, new[] { (GUID)groupId.GetValue(master) });
            Array array = Array.CreateInstance(viewType, 1);
            array.SetValue(view, 0);
            views.SetValue(controller, array);
        }

        private static void AddToView(object controller, object group)
        {
            PropertyInfo viewsProperty = ControllerType.GetProperty("views", All);
            PropertyInfo groupId = GroupType.GetProperty("groupID", All);
            if (!(viewsProperty?.GetValue(controller) is Array views) || views.Length == 0 || groupId == null)
            {
                return;
            }

            object view = views.GetValue(0);
            FieldInfo guidsField = view.GetType().GetField("guids", All);
            List<GUID> guids = new List<GUID>((GUID[])guidsField.GetValue(view)) { (GUID)groupId.GetValue(group) };
            guidsField.SetValue(view, guids.ToArray());
            views.SetValue(view, 0);
            viewsProperty.SetValue(controller, views);
        }
    }
}
