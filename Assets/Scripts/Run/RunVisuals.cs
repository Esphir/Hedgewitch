// Plain coloured placeholder pieces for the reward and gates until they get real art
using UnityEngine;

namespace Hedgewitch.Run
{
    public static class RunVisuals
    {
        private static Font font;
        private static Material labelMaterial;

        // Draws after the mist and everything else so a label is never lost in the fog
        public const int LabelQueue = 4000;

        public static Material Solid(Color color, float glow = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material material = new Material(shader) { name = "Run Placeholder (Runtime)" };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            if (glow > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", color * glow);
            }

            return material;
        }

        // A block with no collider unless asked
        public static GameObject Block(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material, bool solid)
        {
            GameObject block = GameObject.CreatePrimitive(type);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = localPosition;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid)
            {
                Collider body = block.GetComponent<Collider>();
                if (Application.isPlaying)
                {
                    Object.Destroy(body);
                }
                else
                {
                    Object.DestroyImmediate(body);
                }
            }

            return block;
        }

        // Floating text that always reads the right way round from the isometric camera
        public static TextMesh Label(string text, Transform parent, Vector3 localPosition, Color color)
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Font.textureRebuilt += KeepLabelTexture;
            }

            if (labelMaterial == null)
            {
                labelMaterial = new Material(font.material) { name = "Run Label (Over Mist)", renderQueue = LabelQueue };
                labelMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            }

            labelMaterial.mainTexture = font.material.mainTexture;

            GameObject host = new GameObject("Label");
            host.transform.SetParent(parent, false);
            host.transform.localPosition = localPosition;
            TextMesh label = host.AddComponent<TextMesh>();
            label.text = text;
            label.font = font;
            label.fontSize = 48;
            label.characterSize = 0.14f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            host.GetComponent<MeshRenderer>().sharedMaterial = labelMaterial;
            host.AddComponent<FaceCamera>();
            return label;
        }

        // The font's atlas is remade as new letters are needed so the label copy has to follow it
        private static void KeepLabelTexture(Font rebuilt)
        {
            if (rebuilt == font && labelMaterial != null)
            {
                labelMaterial.mainTexture = font.material.mainTexture;
            }
        }

        public static bool IsPlayer(Collider other, string playerTag)
        {
            return other != null && other.transform.root.CompareTag(playerTag);
        }
    }

    // Turns a label to face the main camera
    public class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view != null)
            {
                transform.rotation = view.transform.rotation;
            }
        }
    }
}
