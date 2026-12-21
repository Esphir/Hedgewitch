// Adds the highlight outline feature to the URP renderer and names the Highlight rendering layer, safe to rerun
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hedgewitch.Rendering.EditorTools
{
    public static class HighlightSetup
    {
        private const string RendererPath = "Assets/Settings/URP-Renderer.asset";
        private const string MaskShaderPath = "Assets/Shaders/HighlightMask.shader";
        private const string OutlineShaderPath = "Assets/Shaders/HighlightOutline.shader";

        [MenuItem("Tools/Hedgewitch/Set Up Highlight Outline")]
        public static void EnsureAll()
        {
            NameRenderingLayer();
            EnsureFeature();
            AssetDatabase.SaveAssets();
        }

        public static HighlightOutlineFeature EnsureFeature()
        {
            ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            HighlightOutlineFeature feature = null;
            foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
            {
                if (existing is HighlightOutlineFeature found)
                {
                    feature = found;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<HighlightOutlineFeature>();
                feature.name = "Highlight Outline";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

                SerializedObject data = new SerializedObject(renderer);
                SerializedProperty features = data.FindProperty("m_RendererFeatures");
                SerializedProperty map = data.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            feature.EditorSetShaders(AssetDatabase.LoadAssetAtPath<Shader>(MaskShaderPath), AssetDatabase.LoadAssetAtPath<Shader>(OutlineShaderPath));
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(renderer);
            return feature;
        }

        // Shows the slot as Highlight in renderers' Rendering Layer Mask
        private static void NameRenderingLayer()
        {
            Object[] found = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (found.Length == 0)
            {
                return;
            }

            SerializedObject tags = new SerializedObject(found[0]);
            SerializedProperty layers = tags.FindProperty("m_RenderingLayers");
            if (layers == null)
            {
                return;
            }

            while (layers.arraySize <= HighlightOutline.RenderingLayer)
            {
                layers.arraySize++;
                layers.GetArrayElementAtIndex(layers.arraySize - 1).stringValue = "";
            }

            layers.GetArrayElementAtIndex(HighlightOutline.RenderingLayer).stringValue = "Highlight";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
