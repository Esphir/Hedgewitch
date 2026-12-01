// A box or sphere such as a cave mouth that gives every sound inside it the room reverb of its preset
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    [AddComponentMenu("Hedgewitch/Audio/Reverb Area")]
    public class ReverbArea : MonoBehaviour
    {
        public enum AreaShape
        {
            Box,
            Sphere
        }

        private static readonly List<ReverbArea> active = new List<ReverbArea>();

        [Tooltip("The room sound used inside this area, such as Reverb_Cave.")]
        [SerializeField] private ReverbPreset preset;

        [SerializeField] private AreaShape shape = AreaShape.Box;

        [Tooltip("Width height and depth of the box in metres.")]
        [SerializeField] private Vector3 size = new Vector3(20f, 8f, 20f);

        [Tooltip("Radius of the sphere in metres.")]
        [Min(0.1f)] [SerializeField] private float radius = 10f;

        [Tooltip("Metres inside the edge over which the reverb blends in, so walking in is gradual.")]
        [Min(0f)] [SerializeField] private float blendDistance = 3f;

        [Tooltip("When areas overlap, such as a small chamber inside a big cave, the higher priority wins.")]
        [SerializeField] private int priority;

        public static IReadOnlyList<ReverbArea> Active => active;

        public ReverbPreset Preset => preset;

        public int Priority => priority;

        public AreaShape Shape => shape;

        public Vector3 Size => size;

        public float Radius => radius;

        public float BlendDistance => blendDistance;

#if UNITY_EDITOR
        public void EditorConfigure(ReverbPreset newPreset, AreaShape newShape, Vector3 boxSize, float sphereRadius, float blend, int newPriority = 0)
        {
            preset = newPreset;
            shape = newShape;
            size = boxSize;
            radius = sphereRadius;
            blendDistance = blend;
            priority = newPriority;
        }
#endif

        // 0 outside, rising to 1 once the point is blendDistance inside the edge
        public float WeightAt(Vector3 worldPoint)
        {
            float inside;
            if (shape == AreaShape.Sphere)
            {
                float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
                inside = radius * scale - Vector3.Distance(worldPoint, transform.position);
            }
            else
            {
                // Distance to the nearest face measured in the area's own turned space
                Vector3 local = transform.InverseTransformPoint(worldPoint);
                Vector3 scale = transform.lossyScale;
                Vector3 half = size * 0.5f;
                float x = (half.x - Mathf.Abs(local.x)) * Mathf.Abs(scale.x);
                float y = (half.y - Mathf.Abs(local.y)) * Mathf.Abs(scale.y);
                float z = (half.z - Mathf.Abs(local.z)) * Mathf.Abs(scale.z);
                inside = Mathf.Min(x, Mathf.Min(y, z));
            }

            if (inside <= 0f)
            {
                return 0f;
            }

            return blendDistance <= 0.001f ? 1f : Mathf.Clamp01(inside / blendDistance);
        }

        // The area the listener is in that should win and how strongly
        public static ReverbPreset Evaluate(Vector3 listener, out float weight)
        {
            ReverbArea best = null;
            weight = 0f;
            for (int i = 0; i < active.Count; i++)
            {
                ReverbArea area = active[i];
                if (area == null || area.preset == null)
                {
                    continue;
                }

                float w = area.WeightAt(listener);
                if (w <= 0f)
                {
                    continue;
                }

                if (best == null || area.priority > best.priority || (area.priority == best.priority && w > weight))
                {
                    best = area;
                    weight = w;
                }
            }

            return best != null ? best.preset : null;
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }

        private void OnDrawGizmos()
        {
            DrawShape(new Color(0.55f, 0.4f, 1f, 0.6f));
        }

        private void OnDrawGizmosSelected()
        {
            DrawShape(new Color(0.75f, 0.6f, 1f, 1f));
        }

        private void DrawShape(Color colour)
        {
            Gizmos.color = colour;
            Gizmos.matrix = transform.localToWorldMatrix;
            if (shape == AreaShape.Sphere)
            {
                Gizmos.DrawWireSphere(Vector3.zero, radius);
                if (blendDistance > 0f && blendDistance < radius)
                {
                    Gizmos.color = new Color(colour.r, colour.g, colour.b, colour.a * 0.4f);
                    Gizmos.DrawWireSphere(Vector3.zero, radius - blendDistance);
                }

                return;
            }

            Gizmos.DrawWireCube(Vector3.zero, size);
            Vector3 inner = size - Vector3.one * (blendDistance * 2f);
            if (blendDistance > 0f && inner.x > 0f && inner.y > 0f && inner.z > 0f)
            {
                Gizmos.color = new Color(colour.r, colour.g, colour.b, colour.a * 0.4f);
                Gizmos.DrawWireCube(Vector3.zero, inner);
            }
        }
    }
}
