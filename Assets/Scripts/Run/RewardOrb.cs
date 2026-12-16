// Placeholder reward left when a moor is cleared that opens the gates once the witch walks into it
using System;
using UnityEngine;

namespace Hedgewitch.Run
{
    [DisallowMultipleComponent]
    public class RewardOrb : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        private Transform ball;
        private Vector3 restPosition;
        private bool taken;

        public int Kind { get; private set; }

        public event Action<RewardOrb> Collected;

        public static RewardOrb Create(Vector3 groundPoint, int kind, string kindName, Color color)
        {
            GameObject host = new GameObject($"Reward ({kindName})");
            host.transform.position = groundPoint;

            SphereCollider pickup = host.AddComponent<SphereCollider>();
            pickup.isTrigger = true;
            pickup.radius = 1.4f;
            pickup.center = Vector3.up;

            RewardOrb orb = host.AddComponent<RewardOrb>();
            orb.Kind = kind;
            orb.ball = RunVisuals.Block(PrimitiveType.Sphere, "Orb", host.transform, Vector3.up * 1.1f, Vector3.one * 0.8f, RunVisuals.Solid(color, 0.6f), false).transform;
            orb.restPosition = orb.ball.localPosition;
            RunVisuals.Label($"{kindName}\n(placeholder)", host.transform, Vector3.up * 2.3f, Color.white);

            Light glow = orb.ball.gameObject.AddComponent<Light>();
            glow.color = color;
            glow.range = 5f;
            glow.intensity = 2f;
            return orb;
        }

        private void Update()
        {
            if (ball != null)
            {
                ball.localPosition = restPosition + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.15f);
                ball.Rotate(0f, 90f * Time.deltaTime, 0f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (taken || !RunVisuals.IsPlayer(other, PlayerTag))
            {
                return;
            }

            taken = true;
            Collected?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
