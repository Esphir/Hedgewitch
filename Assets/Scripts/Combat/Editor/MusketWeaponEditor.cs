// Musket Inspector with buttons at the top that switch between long shot lob and spray for testing
using UnityEditor;
using UnityEngine;

namespace Hedgewitch.Combat.EditorTools
{
    [CustomEditor(typeof(MusketWeapon))]
    public class MusketWeaponEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            MusketModeBar.Draw((MusketWeapon)target);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }

    public static class MusketModeBar
    {
        private static readonly string[] Labels = { "Long Shot", "Lob", "Spray", "Charged" };

        // Returns true when the mode was changed
        public static bool Draw(MusketWeapon musket)
        {
            if (musket == null)
            {
                return false;
            }

            EditorGUILayout.LabelField("Debug: firing mode", EditorStyles.boldLabel);
            int current = (int)musket.Mode;
            int picked = GUILayout.Toolbar(current, Labels, GUILayout.Height(24f));
            EditorGUILayout.HelpBox("Lob, spray and charged will be unlocked by upgrades. For now pick one here, even while playing.", MessageType.None);
            if (picked == current)
            {
                return false;
            }

            Undo.RecordObject(musket, "Change Musket Mode");
            musket.Mode = (MusketMode)picked;
            if (PrefabUtility.IsPartOfPrefabInstance(musket))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(musket);
            }

            EditorUtility.SetDirty(musket);
            return true;
        }
    }
}
