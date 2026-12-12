// Interfaces that keep weapons separate from the character controller
using UnityEngine;

namespace Hedgewitch.Combat
{
    public struct CombatInputFrame
    {
        // Light attack fire or suck
        public bool PrimaryPressed;
        public bool PrimaryHeld;

        // Heavy attack
        public bool SecondaryPressed;
        public bool SecondaryHeld;

        // Slot picked this frame or -1
        public int SelectSlot;

        // Slot cycle direction this frame or 0
        public int CycleSlot;

        public bool DashPressed;

        // Controller buttons that each reach for their own weapon and switch to it first
        // Light and heavy attack with the broom or gloves
        public bool MeleePressed;
        public bool HeavyPressed;

        // Broom spin straight away without charging
        public bool SpinPressed;

        // Musket shot and held for the charged shot
        public bool RangedPressed;
        public bool RangedHeld;

        // Swaps between the broom and gloves
        public bool ChangeHandPressed;

        // Where the player is steering in world space with length up to 1
        public Vector3 MoveDirection;
    }

    public interface ICombatInput
    {
        CombatInputFrame ReadCombatInput();
    }

    public interface ICombatAim
    {
        bool HasAim { get; }

        Vector3 AimPoint { get; }

        // Where the aim crosses this height so flat attacks match the cursor at any camera angle
        Vector3 AimPointAtHeight(float height);

        // The surface under the cursor so shots can reach things above or below muzzle height
        bool TryGetAimSurface(out Vector3 point, out Vector3 normal);
    }

    // Weapon requests that each expire on their own
    public interface ICombatMotor
    {
        void HoldFacing(Vector3 direction, float seconds);

        void HoldMoveScale(float scale, float seconds);

        void Lunge(Vector3 velocity, float seconds);

        // Exact velocity that ignores steering and seconds of 0 or less ends it early
        void Dash(Vector3 velocity, float seconds);
    }
}
