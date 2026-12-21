// Broom leaning by the hearth that the witch takes by walking up to it, its light pulses until it is taken
using System;
using Hedgewitch.Combat;
using UnityEngine;

namespace Hedgewitch.Run
{
    [RequireComponent(typeof(Collider))]
    public class BroomPickup : MonoBehaviour
    {
        [SerializeField] private string playerTag = "Player";

        [Tooltip("Hidden once the broom is taken.")]
        [SerializeField] private GameObject model;

        [Tooltip("Glow that pulses to draw the eye.")]
        [SerializeField] private Light glow;

        private float baseIntensity;

        public bool IsTaken { get; private set; }

        public event Action<BroomPickup> Taken;

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            baseIntensity = glow != null ? glow.intensity : 0f;
        }

        private void Update()
        {
            if (IsTaken)
            {
                return;
            }

            float pulse = Mathf.Sin(Time.time * 3f);
            if (glow != null)
            {
                glow.intensity = baseIntensity * (0.75f + 0.25f * pulse);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsTaken || !RunVisuals.IsPlayer(other, playerTag))
            {
                return;
            }

            WeaponInventory inventory = other.GetComponentInParent<WeaponInventory>();
            if (inventory == null)
            {
                return;
            }

            Take(inventory);
        }

        public void Take(WeaponInventory inventory)
        {
            BroomWeapon broom = inventory.GetWeapon<BroomWeapon>();
            inventory.Unlock(broom);
            inventory.Equip(WeaponSlot.Melee);
            IsTaken = true;
            if (model != null)
            {
                model.SetActive(false);
            }

            if (glow != null)
            {
                glow.enabled = false;
            }

            Taken?.Invoke(this);
        }
    }
}
