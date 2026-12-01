// Put on foliage streams or any environment asset so its nature sounds play while the player is near it
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Audio
{
    [AddComponentMenu("Hedgewitch/Audio/Ambience Emitter")]
    public class AmbienceEmitter : MonoBehaviour
    {
        public enum EmitterShape
        {
            Point,
            Box,
            Sphere
        }

        private static readonly List<AmbienceEmitter> active = new List<AmbienceEmitter>();

        [Tooltip("A looping sound such as wind in the heather, insects or a stream. It plays while the player is within the sound's Max Distance.")]
        [SerializeField] private SoundEvent loop;

        [Tooltip("How loud the loop is from this emitter compared with the sound's own volume.")]
        [Range(0f, 1f)] [SerializeField] private float loopVolume = 1f;

        [Tooltip("Occasional sounds such as birdsong or a twig snap, played now and then at random spots near the emitter.")]
        [SerializeField] private SoundEvent oneShots;

        [Tooltip("Fewest and most seconds between occasional sounds.")]
        [SerializeField] private Vector2 oneShotGap = new Vector2(4f, 12f);

        [Tooltip("Occasional sounds play up to this many metres from the emitter.")]
        [Min(0f)] [SerializeField] private float oneShotSpread = 6f;

        [Tooltip("Point plays from this spot. Box and Sphere cover an area such as a patch of reeds, playing from the nearest edge or all around once inside.")]
        [SerializeField] private EmitterShape shape = EmitterShape.Point;

        [Tooltip("Width height and depth of the box in metres.")]
        [SerializeField] private Vector3 size = new Vector3(10f, 4f, 10f);

        [Tooltip("Radius of the sphere in metres.")]
        [Min(0.1f)] [SerializeField] private float radius = 5f;

        public static IReadOnlyList<AmbienceEmitter> Active => active;

        public SoundEvent Loop => loop;

        public float LoopVolume => loopVolume;

        public SoundEvent OneShots => oneShots;

        public Vector2 OneShotGap => new Vector2(Mathf.Max(0.1f, Mathf.Min(oneShotGap.x, oneShotGap.y)), Mathf.Max(0.1f, Mathf.Max(oneShotGap.x, oneShotGap.y)));

        public float OneShotSpread => oneShotSpread;

        public EmitterShape Shape => shape;

#if UNITY_EDITOR
        public void EditorConfigure(SoundEvent loopSound, SoundEvent occasional, EmitterShape newShape, Vector3 boxSize, float sphereRadius)
        {
            loop = loopSound;
            oneShots = occasional;
            shape = newShape;
            size = boxSize;
            radius = sphereRadius;
        }

        public void EditorSetOneShotGap(Vector2 gap)
        {
            oneShotGap = gap;
        }
#endif

        // Nearest point of the emitter to the listener, or the listener itself once inside the area
        public Vector3 ClosestPoint(Vector3 listener)
        {
            switch (shape)
            {
                case EmitterShape.Sphere:
                {
                    float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
                    Vector3 offset = listener - transform.position;
                    float reach = radius * scale;
                    return offset.sqrMagnitude <= reach * reach ? listener : transform.position + offset.normalized * reach;
                }

                case EmitterShape.Box:
                {
                    Vector3 local = transform.InverseTransformPoint(listener);
                    Vector3 half = size * 0.5f;
                    local = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
                    return transform.TransformPoint(local);
                }

                default:
                    return transform.position;
            }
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
            DrawShape(new Color(0.35f, 0.85f, 0.4f, 0.55f), false);
        }

        private void OnDrawGizmosSelected()
        {
            DrawShape(new Color(0.45f, 1f, 0.5f, 1f), true);
        }

        private void DrawShape(Color colour, bool selected)
        {
            Gizmos.color = colour;
            Gizmos.matrix = transform.localToWorldMatrix;
            switch (shape)
            {
                case EmitterShape.Box:
                    Gizmos.DrawWireCube(Vector3.zero, size);
                    break;
                case EmitterShape.Sphere:
                    Gizmos.DrawWireSphere(Vector3.zero, radius);
                    break;
                default:
                    Gizmos.DrawWireSphere(Vector3.zero, 0.4f);
                    break;
            }

            // Selected emitters also show how far away the loop can be heard
            if (selected && loop != null)
            {
                Gizmos.matrix = Matrix4x4.identity;
                Gizmos.color = new Color(colour.r, colour.g, colour.b, 0.25f);
                Gizmos.DrawWireSphere(transform.position, loop.MaxDistance);
            }
        }
    }
}
