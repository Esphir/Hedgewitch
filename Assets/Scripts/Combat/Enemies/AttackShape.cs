// Flat see-through shape on the ground showing where a melee hit will land, filling as the hit comes
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    public sealed class AttackShape
    {
        // Shared per colour so a room full of enemies adds no extra materials
        private static readonly Dictionary<Color, Material[]> Materials = new Dictionary<Color, Material[]>();

        private readonly Color color;
        private Transform root;
        private Transform fill;

        public AttackShape(Color color)
        {
            this.color = color;
        }

        public bool IsShown => root != null && root.gameObject.activeSelf;

        public Transform Root => root;

        // Lays a strip from the feet out along the direction, its fill growing from the enemy to the far end
        public void Show(Vector3 feet, Vector3 direction, float length, float width, float progress)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
            {
                return;
            }

            direction.Normalize();
            if (root == null)
            {
                Build();
            }

            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
            }

            root.SetPositionAndRotation(feet + Vector3.up * 0.03f + direction * (length * 0.5f), Quaternion.LookRotation(direction));
            root.localScale = new Vector3(width, 0.01f, length);
            float p = Mathf.Clamp01(progress);
            fill.localScale = new Vector3(1f, 1f, p);
            fill.localPosition = new Vector3(0f, 0.5f, -0.5f + p * 0.5f);
        }

        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (root != null)
            {
                Object.Destroy(root.gameObject);
                root = null;
            }
        }

        private void Build()
        {
            if (!Materials.TryGetValue(color, out Material[] pair) || pair[0] == null)
            {
                pair = new[]
                {
                    WarningMaterial(new Color(color.r, color.g, color.b, color.a * 0.4f)),
                    WarningMaterial(color)
                };
                Materials[color] = pair;
            }

            root = Strip("Attack Warning", null, pair[0]);
            fill = Strip("Attack Warning Fill", root, pair[1]);
            root.gameObject.SetActive(false);
        }

        private static Transform Strip(string stripName, Transform parent, Material material)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = stripName;
            Object.Destroy(strip.GetComponent<Collider>());
            strip.transform.SetParent(parent, false);
            Renderer renderer = strip.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return strip.transform;
        }

        // Unlit see-through material for ground warnings
        public static Material WarningMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = new Material(shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            material.color = color;
            material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
