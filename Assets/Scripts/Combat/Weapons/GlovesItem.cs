// Utility gloves in the third slot with no attack of their own until an upgrade gives them an ability
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    // What an upgrade adds to the gloves such as a shield a deflect or a grip
    public interface IGloveAbility
    {
        string AbilityName { get; }

        // Blocks weapon swaps while true
        bool IsBusy { get; }

        void TickInput(GlovesItem gloves, in CombatInputFrame input);

        void Cancel(GlovesItem gloves);
    }

    public class GlovesItem : Weapon
    {
        [Tooltip("Abilities found on this object at start. Upgrades can add more with AddAbility.")]
        [SerializeField] private bool collectAbilitiesOnObject = true;

        [Tooltip("How far the gloves tip as they come out, in degrees. Only for looks.")]
        [Range(0f, 90f)] [SerializeField] private float raiseTilt = 25f;

        [Tooltip("Optional model lifted when the gloves come out.")]
        [SerializeField] private Transform model;

        private readonly List<IGloveAbility> abilities = new List<IGloveAbility>();
        private Quaternion modelRestRotation = Quaternion.identity;
        private float raise;
        private bool warnedEmpty;

        public override WeaponSlot Slot => WeaponSlot.Utility;

        public override bool IsBusy
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                {
                    if (abilities[i] != null && abilities[i].IsBusy)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public IReadOnlyList<IGloveAbility> Abilities => abilities;

        public bool HasAbility => abilities.Count > 0;

        public event Action<GlovesItem> AbilitiesChanged;

        // Pressed with nothing to do so the HUD or a sound can say so
        public event Action<GlovesItem> UsedWithoutAbility;

        protected override void Awake()
        {
            base.Awake();
            if (model != null)
            {
                modelRestRotation = model.localRotation;
            }

            if (collectAbilitiesOnObject)
            {
                foreach (IGloveAbility ability in GetComponents<IGloveAbility>())
                {
                    abilities.Add(ability);
                }
            }
        }

        public void AddAbility(IGloveAbility ability)
        {
            if (ability == null || abilities.Contains(ability))
            {
                return;
            }

            abilities.Add(ability);
            AbilitiesChanged?.Invoke(this);
        }

        public bool RemoveAbility(IGloveAbility ability)
        {
            if (!abilities.Remove(ability))
            {
                return false;
            }

            ability.Cancel(this);
            AbilitiesChanged?.Invoke(this);
            return true;
        }

        public override void TickInput(in CombatInputFrame input)
        {
            if (abilities.Count == 0)
            {
                if (input.PrimaryPressed || input.SecondaryPressed)
                {
                    if (!warnedEmpty)
                    {
                        warnedEmpty = true;
                        Debug.Log("[Gloves] The gloves have no ability yet. Upgrades will add one.", this);
                    }

                    UsedWithoutAbility?.Invoke(this);
                }

                return;
            }

            for (int i = 0; i < abilities.Count; i++)
            {
                abilities[i]?.TickInput(this, input);
            }
        }

        public override void CancelAction()
        {
            for (int i = 0; i < abilities.Count; i++)
            {
                abilities[i]?.Cancel(this);
            }
        }

        protected override void OnEquipped()
        {
            raise = 0f;
        }

        protected override void OnUnequipped()
        {
            CancelAction();
            if (model != null)
            {
                model.localRotation = modelRestRotation;
            }
        }

        private void Update()
        {
            if (!IsEquipped || model == null)
            {
                return;
            }

            raise = Mathf.MoveTowards(raise, 1f, Time.deltaTime * 6f);
            model.localRotation = modelRestRotation * Quaternion.Euler(-raiseTilt * (1f - raise), 0f, 0f);
        }
    }
}
