// Rough ground anyone crosses, bog slows and loose rock trips whoever walks onto it, the witch is safe if she dashes over
using System;
using System.Collections.Generic;
using Hedgewitch.Vacuum.Demo;
using UnityEngine;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class GroundZone : MonoBehaviour
    {
        public enum Kind
        {
            Bog,
            Rock
        }

        // How long the witch has walked on rock and when she can trip again, shared across every rock patch
        private class Footing
        {
            public float RockTime;
            public float LastStep = -1f;
            public float GraceUntil;
        }

        [SerializeField] private Kind kind = Kind.Bog;

        [SerializeField] private string playerTag = "Player";

        [Tooltip("Enemies are slowed and tripped too so the witch can lure them across.")]
        [SerializeField] private bool affectEnemies = true;

        [Header("Bog")]
        [Tooltip("Share of her walking speed the witch keeps while wading through bog.")]
        [Range(0.1f, 1f)] [SerializeField] private float bogSpeedScale = 0.55f;

        [Tooltip("Share of their speed enemies keep in bog. Fleeing Clerks get stuck in it.")]
        [Range(0.1f, 1f)] [SerializeField] private float enemyBogSpeedScale = 0.45f;

        [Header("Rock")]
        [Tooltip("Seconds of walking on rock before she trips. Dashing across never trips her.")]
        [Min(0f)] [SerializeField] private float tripAfter = 0.2f;

        [Tooltip("Seconds she is stuck stumbling after a trip.")]
        [Min(0f)] [SerializeField] private float tripStagger = 0.5f;

        [Tooltip("Speed in m/s she lurches forward as she trips.")]
        [Min(0f)] [SerializeField] private float tripLurch = 2f;

        [Tooltip("Seconds after a trip before she can trip again, so she can pick her way off.")]
        [Min(0f)] [SerializeField] private float tripGrace = 1.5f;

        [Tooltip("Slowest flat speed in m/s that counts as walking. Standing still never trips her.")]
        [Min(0f)] [SerializeField] private float walkingSpeed = 1f;

        private static readonly Dictionary<Rigidbody, Footing> footings = new Dictionary<Rigidbody, Footing>();

        public Kind Type => kind;

        // Hook for a stumble sound or effect
        public static event Action<GroundZone, GameObject> Tripped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFootings()
        {
            footings.Clear();
        }

#if UNITY_EDITOR
        public void EditorConfigure(Kind groundKind)
        {
            kind = groundKind;
        }
#endif

        private void OnTriggerStay(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            if (body == null)
            {
                return;
            }

            GroundEnemyAgent enemy = null;
            if (!body.CompareTag(playerTag))
            {
                enemy = affectEnemies ? body.GetComponent<GroundEnemyAgent>() : null;
                if (enemy == null)
                {
                    return;
                }
            }

            if (kind == Kind.Bog)
            {
                if (enemy != null)
                {
                    enemy.HoldGroundScale(enemyBogSpeedScale, 0.1f);
                    return;
                }

                IsometricPlayerController walker = body.GetComponent<IsometricPlayerController>();
                if (walker != null)
                {
                    walker.HoldGroundScale(bogSpeedScale, 0.1f);
                }

                return;
            }

            StepOnRock(body);
        }

        private void OnTriggerExit(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            if (kind == Kind.Rock && body != null && footings.TryGetValue(body, out Footing footing))
            {
                footing.RockTime = 0f;
            }
        }

        private void StepOnRock(Rigidbody body)
        {
            if (!footings.TryGetValue(body, out Footing footing))
            {
                footing = new Footing();
                footings[body] = footing;
            }

            // Touching two rock patches at once still only counts one step
            if (Mathf.Approximately(footing.LastStep, Time.fixedTime))
            {
                return;
            }

            footing.LastStep = Time.fixedTime;
            PlayerDash dash = body.GetComponent<PlayerDash>();
            if (dash != null && dash.IsDashing)
            {
                footing.RockTime = 0f;
                return;
            }

            HitReaction reaction = body.GetComponent<HitReaction>();
            Vector3 flat = body.linearVelocity;
            flat.y = 0f;
            if (Time.time < footing.GraceUntil || (reaction != null && reaction.IsStaggered) || flat.magnitude < walkingSpeed)
            {
                return;
            }

            footing.RockTime += Time.fixedDeltaTime;
            if (footing.RockTime < tripAfter)
            {
                return;
            }

            footing.RockTime = 0f;
            footing.GraceUntil = Time.time + tripGrace;
            Trip(body, flat, reaction);
        }

        private void Trip(Rigidbody body, Vector3 flat, HitReaction reaction)
        {
            if (reaction != null)
            {
                reaction.Stagger(tripStagger);
            }

            Vector3 forward = flat.sqrMagnitude > 1e-4f ? flat.normalized : body.transform.forward;
            body.linearVelocity = new Vector3(forward.x * tripLurch, body.linearVelocity.y, forward.z * tripLurch);
            Tripped?.Invoke(this, body.gameObject);
        }
    }
}
