// Doorway trigger that calls once the witch steps through it
using System;
using UnityEngine;

namespace Hedgewitch.Run
{
    [RequireComponent(typeof(Collider))]
    public class CottageDoor : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

        public bool IsOpen { get; set; }

        public event Action<CottageDoor> Reached;

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsOpen && RunVisuals.IsPlayer(other, playerTag))
            {
                Reached?.Invoke(this);
            }
        }
    }
}
