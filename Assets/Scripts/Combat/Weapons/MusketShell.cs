// Lobbed musket shell that arcs to a point and bursts on whatever it meets first
using System;
using UnityEngine;

namespace Hedgewitch.Combat
{
    public class MusketShell : MonoBehaviour
    {
        private readonly RaycastHit[] hits = new RaycastHit[16];

        private Vector3 start;
        private Vector3 target;
        private float flightTime;
        private float arcHeight;
        private float radius;
        private LayerMask hitMask;
        private Transform ignoreRoot;
        private Action<Vector3> onBurst;
        private float progress;
        private bool finished;

        public Vector3 Target => target;

        public event Action<MusketShell, Vector3> Burst;

        public void Launch(
            Vector3 from,
            Vector3 to,
            float seconds,
            float height,
            float shellRadius,
            LayerMask mask,
            Transform ignore,
            Action<Vector3> burstCallback)
        {
            start = from;
            target = to;
            flightTime = Mathf.Max(0.05f, seconds);
            arcHeight = Mathf.Max(0f, height);
            radius = Mathf.Max(0.01f, shellRadius);
            hitMask = mask;
            ignoreRoot = ignore;
            onBurst = burstCallback;
            progress = 0f;
            finished = false;
            transform.position = from;
        }

        // Height peaks halfway along a straight line from start to target
        public Vector3 PointAt(float t)
        {
            return Vector3.Lerp(start, target, t) + Vector3.up * (arcHeight * 4f * t * (1f - t));
        }

        private void Update()
        {
            if (finished)
            {
                return;
            }

            Vector3 from = transform.position;
            progress = Mathf.Min(1f, progress + Time.deltaTime / flightTime);
            Vector3 to = PointAt(progress);

            if (TryHit(from, to, out Vector3 point))
            {
                Explode(point);
                return;
            }

            transform.position = to;
            if (progress >= 1f)
            {
                Explode(target);
            }
        }

        private bool TryHit(Vector3 from, Vector3 to, out Vector3 point)
        {
            point = to;
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 1e-5f)
            {
                return false;
            }

            int count = Physics.SphereCastNonAlloc(from, radius, delta / distance, hits, distance, hitMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == null || (ignoreRoot != null && hitTransform.IsChildOf(ignoreRoot)))
                {
                    continue;
                }

                if (hits[i].distance < nearest)
                {
                    nearest = hits[i].distance;
                    point = hits[i].distance <= 0f ? from : hits[i].point;
                    found = true;
                }
            }

            return found;
        }

        private void Explode(Vector3 point)
        {
            finished = true;
            transform.position = point;
            onBurst?.Invoke(point);
            Burst?.Invoke(this, point);
            Destroy(gameObject);
        }

        // Plain dark shell built without a prefab
        public static MusketShell CreateDefault(Material material)
        {
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Musket Shell";
            shell.transform.localScale = Vector3.one * 0.22f;
            Destroy(shell.GetComponent<Collider>());

            Renderer renderer = shell.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return shell.AddComponent<MusketShell>();
        }

        // A sphere that swells to the blast size then vanishes
        public static void ShowBlast(Vector3 point, float blastRadius, Material material)
        {
            GameObject blast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blast.name = "Musket Blast";
            blast.transform.position = point;
            Destroy(blast.GetComponent<Collider>());

            Renderer renderer = blast.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
            }

            blast.AddComponent<BlastPuff>().Play(blastRadius);
        }

        private class BlastPuff : MonoBehaviour
        {
            private const float Duration = 0.2f;
            private float size;
            private float age;

            public void Play(float blastRadius)
            {
                size = blastRadius * 2f;
                transform.localScale = Vector3.one * (size * 0.2f);
            }

            private void Update()
            {
                age += Time.deltaTime;
                float t = Mathf.Clamp01(age / Duration);
                transform.localScale = Vector3.one * (size * Mathf.Lerp(0.2f, 1f, 1f - (1f - t) * (1f - t)));
                if (t >= 1f)
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
