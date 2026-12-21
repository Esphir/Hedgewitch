// Hanging straw sack to practise on that swings when hit and never wears out
using System;
using Hedgewitch.Combat;
using UnityEngine;

namespace Hedgewitch.Run
{
    [RequireComponent(typeof(Health))]
    public class PracticeSack : MonoBehaviour
    {
        [Tooltip("Pivot the sack swings from, usually the top of its rope.")]
        [SerializeField] private Transform swing;

        [Tooltip("How hard a hit pushes it.")]
        [Min(0f)] [SerializeField] private float kick = 22f;

        [Tooltip("Pull back to hanging straight. Lower swings slower and wider.")]
        [Min(0.1f)] [SerializeField] private float stiffness = 16f;

        [Tooltip("How fast the swinging dies down. Lower sways for longer.")]
        [Min(0f)] [SerializeField] private float damping = 1.2f;

        [Tooltip("Furthest it can swing so a flurry of hits never throws it over the bar.")]
        [Range(5f, 85f)] [SerializeField] private float maxAngle = 55f;

        private const float Sturdy = 100000f;
        private Health health;
        private Vector3 angle;
        private Vector3 spin;

        public event Action<PracticeSack, DamageInfo> Hit;

        private void Awake()
        {
            health = GetComponent<Health>();
            health.SetMaxHealth(Sturdy);
            health.Damaged += HandleDamaged;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
            }
        }

        private void HandleDamaged(DamageInfo info, DamageResult result)
        {
            Vector3 push = info.Direction;
            push.y = 0f;
            if (push.sqrMagnitude < 1e-4f)
            {
                push = transform.position - info.Point;
                push.y = 0f;
            }

            // Swings the bottom of the sack along the push, away from whoever hit it
            Vector3 axis = push.sqrMagnitude > 1e-4f ? Vector3.Cross(push.normalized, Vector3.up) : Vector3.right;
            spin += axis * kick * 6f;
            health.SetMaxHealth(Sturdy);
            Hit?.Invoke(this, info);
        }

        private void Update()
        {
            if (swing == null)
            {
                return;
            }

            float step = Time.deltaTime;
            spin += (-angle * stiffness - spin * damping) * step;
            angle += spin * step;
            if (angle.magnitude > maxAngle)
            {
                angle = angle.normalized * maxAngle;
                spin = Vector3.ProjectOnPlane(spin, angle.normalized);
            }

            swing.localRotation = Quaternion.Euler(angle);
        }
    }
}
