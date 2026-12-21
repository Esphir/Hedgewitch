// The weapon belt where slot order matches the number keys and controller buttons reach straight for their weapon
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    // Subscribe here for every hit and defeat from every weapon
    [DisallowMultipleComponent]
    public class WeaponInventory : MonoBehaviour
    {
        [Tooltip("In key order: element 0 is key 1.")]
        [SerializeField] private List<Weapon> weapons = new List<Weapon>();

        [Tooltip("Slot in hand at the start. -1 starts empty-handed.")]
        [SerializeField] private int startingSlot;

        [Tooltip("How long a controller button for another weapon waits for the current attack to finish before cutting it short, in seconds.")]
        [Min(0f)] [SerializeField] private float switchBuffer = 0.3f;

        [Header("Wiring (found on this object if left empty)")]
        [Tooltip("A component implementing ICombatInput.")]
        [SerializeField] private MonoBehaviour inputSource;

        [Tooltip("A component implementing ICombatAim.")]
        [SerializeField] private MonoBehaviour aimSource;

        [Tooltip("A component implementing ICombatMotor.")]
        [SerializeField] private MonoBehaviour motorSource;

        private readonly HashSet<Weapon> locked = new HashSet<Weapon>();
        private int currentIndex = -1;
        private int handIndex = -1;
        private int pendingIndex = -1;
        private CombatInputFrame pendingFrame;
        private float pendingTime;

        public ICombatInput Input { get; private set; }

        public ICombatAim Aim { get; private set; }

        public ICombatMotor Motor { get; private set; }

        public IReadOnlyList<Weapon> Weapons => weapons;

        public int CurrentIndex => currentIndex;

        // Set while a dash runs so no attacks or swaps happen mid move
        public bool InputSuspended { get; set; }

        public Weapon Current => currentIndex >= 0 && currentIndex < weapons.Count ? weapons[currentIndex] : null;

        // Old weapon then new and either may be null
        public event Action<Weapon, Weapon> WeaponChanged;
        public event Action<Weapon, IDamageable, DamageInfo, DamageResult> HitLanded;
        public event Action<Weapon, IDamageable, DamageInfo> Defeated;

        private void Awake()
        {
            ResolveSources();

            for (int i = 0; i < weapons.Count; i++)
            {
                BindWeapon(weapons[i]);
            }
        }

        private void Start()
        {
            if (currentIndex < 0 && startingSlot >= 0)
            {
                Equip(startingSlot);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                UnbindWeapon(weapons[i]);
            }
        }

        private void Update()
        {
            if (Input == null || InputSuspended)
            {
                // A press made before a dash should not fire when it ends
                pendingIndex = -1;
                return;
            }

            CombatInputFrame frame = Input.ReadCombatInput();

            if (frame.SelectSlot >= 0)
            {
                Equip(frame.SelectSlot);
            }
            else if (frame.CycleSlot != 0)
            {
                Cycle(frame.CycleSlot);
            }
            else if (frame.ChangeHandPressed)
            {
                ChangeHand();
            }

            QueueReach(frame);
            frame.MeleePressed = false;
            frame.HeavyPressed = false;
            frame.SpinPressed = false;
            frame.RangedPressed = false;

            // Switch once the current attack is done or has waited long enough
            if (pendingIndex >= 0)
            {
                Weapon holding = Current;
                bool ready = pendingIndex == currentIndex || holding == null || !holding.IsBusy || Time.time - pendingTime >= switchBuffer;
                if (ready)
                {
                    if (Equip(pendingIndex))
                    {
                        frame.PrimaryPressed |= pendingFrame.PrimaryPressed;
                        frame.SecondaryPressed |= pendingFrame.SecondaryPressed;
                        frame.SpinPressed = pendingFrame.SpinPressed;
                    }

                    pendingIndex = -1;
                }
            }

            Weapon current = Current;

            // Holding the ranged button counts as holding the trigger so the musket can charge
            if (current != null && current.Slot == WeaponSlot.Ranged && frame.RangedHeld)
            {
                frame.PrimaryHeld = true;
            }

            if (current != null)
            {
                current.TickInput(frame);
            }
        }

        // Works out which weapon a controller attack button wants and what it should do with it
        private void QueueReach(in CombatInputFrame frame)
        {
            int index = -1;
            CombatInputFrame reach = new CombatInputFrame { SelectSlot = -1 };

            if (frame.RangedPressed)
            {
                index = IndexOf(WeaponSlot.Ranged);
                reach.PrimaryPressed = true;
            }
            else if (frame.SpinPressed)
            {
                index = IndexOf(WeaponSlot.Melee);
                reach.SpinPressed = true;
            }
            else if (frame.MeleePressed || frame.HeavyPressed)
            {
                index = HandIndex();
                reach.PrimaryPressed = frame.MeleePressed;
                reach.SecondaryPressed = frame.HeavyPressed && !frame.MeleePressed;
            }

            if (index < 0)
            {
                return;
            }

            pendingIndex = index;
            pendingFrame = reach;
            pendingTime = Time.time;
        }

        // The broom or gloves whichever was last in hand
        private int HandIndex()
        {
            if (IsHand(currentIndex))
            {
                return currentIndex;
            }

            return IsHand(handIndex) ? handIndex : IndexOf(WeaponSlot.Melee);
        }

        private bool IsHand(int index)
        {
            return index >= 0 && index < weapons.Count && weapons[index] != null && weapons[index].Slot != WeaponSlot.Ranged;
        }

        private int IndexOf(WeaponSlot slot)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null && weapons[i].Slot == slot)
                {
                    return i;
                }
            }

            return -1;
        }

        // Swaps to the next non ranged weapon so the musket stays on its own button
        public void ChangeHand()
        {
            int start = HandIndex();
            if (weapons.Count == 0)
            {
                return;
            }

            for (int i = 1; i <= weapons.Count; i++)
            {
                int index = ((start < 0 ? -1 : start) + i + weapons.Count) % weapons.Count;
                if (IsHand(index) && index != start)
                {
                    Equip(index);
                    return;
                }
            }

            if (IsHand(start))
            {
                Equip(start);
            }
        }

        // Returns false if the slot is empty or its weapon has not been found yet
        public bool Equip(int index)
        {
            if (index < 0 || index >= weapons.Count || weapons[index] == null || locked.Contains(weapons[index]))
            {
                return false;
            }

            if (index == currentIndex)
            {
                return true;
            }

            Weapon previous = Current;
            previous?.Unequip();

            currentIndex = index;
            Weapon next = weapons[index];
            next.Equip();
            if (next.Slot != WeaponSlot.Ranged)
            {
                handIndex = index;
            }

            WeaponChanged?.Invoke(previous, next);
            return true;
        }

        public bool Equip(WeaponSlot slot)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null && weapons[i].Slot == slot)
                {
                    return Equip(i);
                }
            }

            return false;
        }

        public void Unequip()
        {
            Weapon previous = Current;
            if (previous == null)
            {
                return;
            }

            previous.Unequip();
            currentIndex = -1;
            WeaponChanged?.Invoke(previous, null);
        }

        public void Cycle(int direction)
        {
            if (weapons.Count == 0)
            {
                return;
            }

            int step = direction >= 0 ? 1 : -1;
            int start = currentIndex < 0 ? (step > 0 ? -1 : 0) : currentIndex;

            for (int i = 1; i <= weapons.Count; i++)
            {
                int index = ((start + step * i) % weapons.Count + weapons.Count) % weapons.Count;
                if (weapons[index] != null && Equip(index))
                {
                    return;
                }
            }
        }

        // Keeps a weapon on the belt but out of reach until it is found, such as the broom in the cottage
        public void Lock(Weapon weapon)
        {
            if (weapon == null)
            {
                return;
            }

            locked.Add(weapon);
            if (Current == weapon)
            {
                Unequip();
            }
        }

        public void Unlock(Weapon weapon)
        {
            locked.Remove(weapon);
        }

        public bool IsLocked(Weapon weapon) => weapon != null && locked.Contains(weapon);

        public T GetWeapon<T>() where T : Weapon
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] is T match)
                {
                    return match;
                }
            }

            return null;
        }

        public Weapon GetWeapon(WeaponSlot slot)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null && weapons[i].Slot == slot)
                {
                    return weapons[i];
                }
            }

            return null;
        }

        // Appends unless a slot index is given
        public void AddWeapon(Weapon weapon, int index = -1)
        {
            if (weapon == null || weapons.Contains(weapon))
            {
                return;
            }

            if (index < 0 || index >= weapons.Count)
            {
                weapons.Add(weapon);
            }
            else
            {
                weapons.Insert(index, weapon);
                if (currentIndex >= index)
                {
                    currentIndex++;
                }

                if (handIndex >= index)
                {
                    handIndex++;
                }
            }

            BindWeapon(weapon);
        }

        public void SetSources(ICombatInput input, ICombatAim aim, ICombatMotor motor)
        {
            Input = input;
            Aim = aim;
            Motor = motor;
        }

        private void ResolveSources()
        {
            Input = inputSource as ICombatInput ?? GetComponent<ICombatInput>();
            Aim = aimSource as ICombatAim ?? GetComponent<ICombatAim>();
            Motor = motorSource as ICombatMotor ?? GetComponent<ICombatMotor>();
        }

        private void BindWeapon(Weapon weapon)
        {
            if (weapon == null)
            {
                return;
            }

            weapon.Bind(this);
            weapon.HitLanded += ForwardHit;
            weapon.Defeated += ForwardDefeat;
        }

        private void UnbindWeapon(Weapon weapon)
        {
            if (weapon == null)
            {
                return;
            }

            weapon.HitLanded -= ForwardHit;
            weapon.Defeated -= ForwardDefeat;
        }

        private void ForwardHit(Weapon weapon, IDamageable target, DamageInfo info, DamageResult result)
        {
            HitLanded?.Invoke(weapon, target, info, result);
        }

        private void ForwardDefeat(Weapon weapon, IDamageable target, DamageInfo info)
        {
            Defeated?.Invoke(weapon, target, info);
        }
    }
}
