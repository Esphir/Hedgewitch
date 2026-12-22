using System.Collections;
using UnityEngine;

namespace RitualGridSystem
{
    [RequireComponent(typeof(CharacterController), typeof(PlayerHealth))]
    public sealed class PlayerDash : ActiveAbilityAction
    {
        private CharacterController controller;
        private PlayerHealth health;
        private bool isDashing;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
        }

        public override bool TryUse(AbilitySettings settings)
        {
            if (!isActiveAndEnabled || !controller.enabled ||
                !health.IsAlive || isDashing || settings.dashDistance <= 0f)
            {
                return false;
            }

            Vector3 direction = transform.forward;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                return false;

            direction.Normalize();
            health.GrantInvulnerability(settings.invulnerabilityDuration);

            if (settings.teleport)
            {
                // One collision-constrained move gives an instant dash.
                controller.Move(direction * settings.dashDistance);
            }
            else
            {
                isDashing = true;
                StartCoroutine(DashOverTime(direction, settings));
            }

            return true;
        }

        private IEnumerator DashOverTime(Vector3 direction, AbilitySettings settings)
        {
            float duration = Mathf.Max(0.01f, settings.dashDuration);
            float speed = settings.dashDistance / duration;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (!controller.enabled || !health.IsAlive)
                    break;

                float stepTime = Mathf.Min(Time.deltaTime, duration - elapsed);
                controller.Move(direction * speed * stepTime);
                elapsed += stepTime;

                yield return null;
            }

            isDashing = false;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            isDashing = false;
        }
    }
}
