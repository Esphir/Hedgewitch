// Trigger at the end chunk that fires once when the player reaches the way out
using System;
using UnityEngine;
using UnityEngine.Events;

namespace Hedgewitch.Moors
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class MoorExit : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

        [Tooltip("Runs the first time the player steps in.")]
        public UnityEvent reached = new UnityEvent();

        public bool HasBeenReached { get; private set; }

        public static event Action<MoorExit> AnyReached;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (HasBeenReached || !other.transform.root.CompareTag(playerTag))
            {
                return;
            }

            HasBeenReached = true;
            Debug.Log("[Moor] The player reached the exit.", this);
            reached.Invoke();
            AnyReached?.Invoke(this);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, 2f);
        }
    }
}
