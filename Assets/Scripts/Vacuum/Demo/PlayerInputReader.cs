using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hedgewitch.Vacuum.Demo
{
    /// <summary>
    /// One place that turns raw input into the handful of values the player scripts need.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerInputReader : MonoBehaviour
    {
        public Vector2 Move { get; private set; }

        public Vector2 AimStick { get; private set; }

        public Vector2 PointerPosition { get; private set; }

        public bool SuckHeld => PrimaryHeld;

        // Light attack fire or suck
        public bool PrimaryHeld { get; private set; }

        public bool PrimaryPressed { get; private set; }

        // Heavy attack
        public bool SecondaryHeld { get; private set; }

        public bool SecondaryPressed { get; private set; }

        // Slot picked this frame or -1
        public int SelectedSlot { get; private set; } = -1;

        // Weapon cycle direction this frame or 0
        public int CycleDirection { get; private set; }

        public bool JumpPressed { get; private set; }

        public bool DashPressed { get; private set; }

        // Controller attack buttons that each reach for their own weapon
        public bool MeleePressed { get; private set; }

        public bool StabPressed { get; private set; }

        public bool SpinPressed { get; private set; }

        public bool RangedPressed { get; private set; }

        public bool RangedHeld { get; private set; }

        public bool ChangeWeaponPressed { get; private set; }

        // Bound ready for features that are not built yet
        public bool PickupPressed { get; private set; }

        public bool WitchLadderPressed { get; private set; }

        // Opens and closes the pause menu
        public bool PausePressed { get; private set; }

        public float CameraRotate { get; private set; }

        public float CameraZoom { get; private set; }

        public bool UsingPointer { get; private set; } = true;

        // Set while a menu is open so only the pause button gets through
        public bool Blocked { get; set; }

#if ENABLE_INPUT_SYSTEM
        [SerializeField]
        private InputAction moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");

        [Tooltip("Unbound by default because the controller aims where the witch moves instead of twin stick.")]
        [SerializeField]
        private InputAction aimAction = new InputAction("Aim", InputActionType.Value, expectedControlType: "Vector2");

        [SerializeField]
        private InputAction pointerAction = new InputAction("Pointer", InputActionType.Value, expectedControlType: "Vector2");

        [Tooltip("Primary: light attack, fire, suck with whatever is in hand. Mouse and keyboard only, the controller uses the buttons below. Kept under its old name so existing scenes keep their bindings.")]
        [SerializeField]
        private InputAction suckAction = new InputAction("Suck", InputActionType.Button);

        [Tooltip("Secondary: heavy attack with whatever is in hand. Mouse only, the controller uses Stab below.")]
        [SerializeField]
        private InputAction secondaryAction = new InputAction("Secondary", InputActionType.Button);

        [SerializeField]
        private InputAction weaponSlot1Action = new InputAction("WeaponSlot1", InputActionType.Button);

        [SerializeField]
        private InputAction weaponSlot2Action = new InputAction("WeaponSlot2", InputActionType.Button);

        [SerializeField]
        private InputAction weaponSlot3Action = new InputAction("WeaponSlot3", InputActionType.Button);

        [Tooltip("Unbound by default because the controller swaps weapons with the right trigger.")]
        [SerializeField]
        private InputAction nextWeaponAction = new InputAction("NextWeapon", InputActionType.Button);

        [Tooltip("Unbound by default because the controller swaps weapons with the right trigger.")]
        [SerializeField]
        private InputAction previousWeaponAction = new InputAction("PreviousWeapon", InputActionType.Button);

        [Tooltip("Unbound by default because dash took Space and pad A.")]
        [SerializeField]
        private InputAction jumpAction = new InputAction("Jump", InputActionType.Button);

        [SerializeField]
        private InputAction dashAction = new InputAction("Dash", InputActionType.Button);

        [SerializeField]
        private InputAction cameraRotateAction = new InputAction("CameraRotate", InputActionType.Value, expectedControlType: "Axis");

        [Tooltip("Controller light attack with the broom or gloves. Pad X.")]
        [SerializeField]
        private InputAction meleeAction = new InputAction("Melee", InputActionType.Button);

        [Tooltip("Controller heavy attack with the broom or gloves. Pad left trigger.")]
        [SerializeField]
        private InputAction stabAction = new InputAction("Stab", InputActionType.Button);

        [Tooltip("Controller broom spin. Pad Y.")]
        [SerializeField]
        private InputAction spinAction = new InputAction("Spin", InputActionType.Button);

        [Tooltip("Controller musket shot. Pad B.")]
        [SerializeField]
        private InputAction rangedAction = new InputAction("Ranged", InputActionType.Button);

        [Tooltip("Controller swap between the broom and gloves. Pad right trigger.")]
        [SerializeField]
        private InputAction changeWeaponAction = new InputAction("ChangeWeapon", InputActionType.Button);

        [Tooltip("Pick something up. Nothing uses it yet. Pad right bumper.")]
        [SerializeField]
        private InputAction pickupAction = new InputAction("Pickup", InputActionType.Button);

        [Tooltip("Open the Witch Ladder. Nothing uses it yet. Pad View.")]
        [SerializeField]
        private InputAction witchLadderAction = new InputAction("WitchLadder", InputActionType.Button);

        [Tooltip("Opens and closes the pause menu. Pad Menu and Escape.")]
        [SerializeField]
        private InputAction pauseAction = new InputAction("Pause", InputActionType.Button);

        [SerializeField]
        private InputAction cameraZoomAction = new InputAction("CameraZoom", InputActionType.Value, expectedControlType: "Axis");

        [Tooltip("Controller stick push above which aiming switches from the mouse to the direction the witch moves.")]
        [Range(0.05f, 0.9f)] [SerializeField] private float stickAimDeadzone = 0.25f;

        private InputAction[] allActions;

        private void Awake()
        {
            EnsureActions();
            EnsureDefaultBindings();

            allActions = new[]
            {
                moveAction, aimAction, pointerAction, suckAction, secondaryAction,
                weaponSlot1Action, weaponSlot2Action, weaponSlot3Action,
                nextWeaponAction, previousWeaponAction,
                jumpAction, dashAction, cameraRotateAction, cameraZoomAction,
                meleeAction, stabAction, spinAction, rangedAction, changeWeaponAction,
                pickupAction, witchLadderAction, pauseAction
            };
        }

        private void OnEnable()
        {
            for (int i = 0; i < allActions.Length; i++)
            {
                allActions[i].Enable();
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < allActions.Length; i++)
            {
                allActions[i].Disable();
            }

            ClearValues();
        }

        private void ClearValues()
        {
            Move = Vector2.zero;
            AimStick = Vector2.zero;
            CameraRotate = 0f;
            CameraZoom = 0f;
            PrimaryHeld = false;
            PrimaryPressed = false;
            SecondaryHeld = false;
            SecondaryPressed = false;
            SelectedSlot = -1;
            CycleDirection = 0;
            JumpPressed = false;
            DashPressed = false;
            MeleePressed = false;
            StabPressed = false;
            SpinPressed = false;
            RangedPressed = false;
            RangedHeld = false;
            ChangeWeaponPressed = false;
            PickupPressed = false;
            WitchLadderPressed = false;
            PausePressed = false;
        }

        private void Update()
        {
            if (Blocked)
            {
                ClearValues();
                PausePressed = pauseAction.WasPressedThisFrame();
                return;
            }

            Move = moveAction.ReadValue<Vector2>();
            AimStick = aimAction.ReadValue<Vector2>();
            PrimaryHeld = suckAction.IsPressed();
            PrimaryPressed = suckAction.WasPressedThisFrame();
            SecondaryHeld = secondaryAction.IsPressed();
            SecondaryPressed = secondaryAction.WasPressedThisFrame();
            JumpPressed = jumpAction.WasPressedThisFrame();
            DashPressed = dashAction.WasPressedThisFrame();
            MeleePressed = meleeAction.WasPressedThisFrame();
            StabPressed = stabAction.WasPressedThisFrame();
            SpinPressed = spinAction.WasPressedThisFrame();
            RangedPressed = rangedAction.WasPressedThisFrame();
            RangedHeld = rangedAction.IsPressed();
            ChangeWeaponPressed = changeWeaponAction.WasPressedThisFrame();
            PickupPressed = pickupAction.WasPressedThisFrame();
            WitchLadderPressed = witchLadderAction.WasPressedThisFrame();
            PausePressed = pauseAction.WasPressedThisFrame();
            CameraRotate = cameraRotateAction.ReadValue<float>();
            CameraZoom = cameraZoomAction.ReadValue<float>();

            SelectedSlot = weaponSlot1Action.WasPressedThisFrame() ? 0
                : weaponSlot2Action.WasPressedThisFrame() ? 1
                : weaponSlot3Action.WasPressedThisFrame() ? 2
                : -1;

            CycleDirection = nextWeaponAction.WasPressedThisFrame() ? 1
                : previousWeaponAction.WasPressedThisFrame() ? -1
                : 0;

            Vector2 pointer = pointerAction.ReadValue<Vector2>();
            if (pointer.sqrMagnitude > 0f)
            {
                PointerPosition = pointer;
            }

            // Any controller use hands aim to the move stick and moving the mouse takes it back
            if (ControllerUsed())
            {
                UsingPointer = false;
            }
            else if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 1f)
            {
                UsingPointer = true;
            }
        }

        private bool ControllerUsed()
        {
            if (MeleePressed || StabPressed || SpinPressed || RangedPressed || ChangeWeaponPressed || AimStick.magnitude > stickAimDeadzone)
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            return pad != null && (pad.leftStick.ReadValue().magnitude > stickAimDeadzone || pad.buttonSouth.wasPressedThisFrame);
        }

        // Recreate any action cleared from script or the inspector
        private void EnsureActions()
        {
            moveAction ??= new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            aimAction ??= new InputAction("Aim", InputActionType.Value, expectedControlType: "Vector2");
            pointerAction ??= new InputAction("Pointer", InputActionType.Value, expectedControlType: "Vector2");
            suckAction ??= new InputAction("Suck", InputActionType.Button);
            secondaryAction ??= new InputAction("Secondary", InputActionType.Button);
            weaponSlot1Action ??= new InputAction("WeaponSlot1", InputActionType.Button);
            weaponSlot2Action ??= new InputAction("WeaponSlot2", InputActionType.Button);
            weaponSlot3Action ??= new InputAction("WeaponSlot3", InputActionType.Button);
            nextWeaponAction ??= new InputAction("NextWeapon", InputActionType.Button);
            previousWeaponAction ??= new InputAction("PreviousWeapon", InputActionType.Button);
            jumpAction ??= new InputAction("Jump", InputActionType.Button);
            dashAction ??= new InputAction("Dash", InputActionType.Button);
            cameraRotateAction ??= new InputAction("CameraRotate", InputActionType.Value, expectedControlType: "Axis");
            cameraZoomAction ??= new InputAction("CameraZoom", InputActionType.Value, expectedControlType: "Axis");
            meleeAction ??= new InputAction("Melee", InputActionType.Button);
            stabAction ??= new InputAction("Stab", InputActionType.Button);
            spinAction ??= new InputAction("Spin", InputActionType.Button);
            rangedAction ??= new InputAction("Ranged", InputActionType.Button);
            changeWeaponAction ??= new InputAction("ChangeWeapon", InputActionType.Button);
            pickupAction ??= new InputAction("Pickup", InputActionType.Button);
            witchLadderAction ??= new InputAction("WitchLadder", InputActionType.Button);
            pauseAction ??= new InputAction("Pause", InputActionType.Button);
        }

        private void EnsureDefaultBindings()
        {
            if (moveAction.bindings.Count == 0)
            {
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/upArrow")
                    .With("Down", "<Keyboard>/downArrow")
                    .With("Left", "<Keyboard>/leftArrow")
                    .With("Right", "<Keyboard>/rightArrow");
                moveAction.AddBinding("<Gamepad>/leftStick");
            }

            if (pointerAction.bindings.Count == 0)
            {
                pointerAction.AddBinding("<Mouse>/position");
                pointerAction.AddBinding("<Pen>/position");
            }

            if (suckAction.bindings.Count == 0)
            {
                suckAction.AddBinding("<Mouse>/leftButton");
                suckAction.AddBinding("<Keyboard>/f");
            }

            if (secondaryAction.bindings.Count == 0)
            {
                secondaryAction.AddBinding("<Mouse>/rightButton");
            }

            if (weaponSlot1Action.bindings.Count == 0)
            {
                weaponSlot1Action.AddBinding("<Keyboard>/1");
                weaponSlot1Action.AddBinding("<Keyboard>/numpad1");
            }

            if (weaponSlot2Action.bindings.Count == 0)
            {
                weaponSlot2Action.AddBinding("<Keyboard>/2");
                weaponSlot2Action.AddBinding("<Keyboard>/numpad2");
            }

            if (weaponSlot3Action.bindings.Count == 0)
            {
                weaponSlot3Action.AddBinding("<Keyboard>/3");
                weaponSlot3Action.AddBinding("<Keyboard>/numpad3");
            }


            if (dashAction.bindings.Count == 0)
            {
                dashAction.AddBinding("<Keyboard>/space");
                dashAction.AddBinding("<Gamepad>/buttonSouth");
            }

            if (cameraRotateAction.bindings.Count == 0)
            {
                cameraRotateAction.AddCompositeBinding("1DAxis")
                    .With("Negative", "<Keyboard>/q")
                    .With("Positive", "<Keyboard>/e");
            }

            if (cameraZoomAction.bindings.Count == 0)
            {
                cameraZoomAction.AddBinding("<Mouse>/scroll/y");
            }

            // Controller layout from the Hedgewitch controller scheme, set by button position so Switch pads match too
            if (meleeAction.bindings.Count == 0)
            {
                meleeAction.AddBinding("<Gamepad>/buttonWest");
            }

            if (stabAction.bindings.Count == 0)
            {
                stabAction.AddBinding("<Gamepad>/leftTrigger");
            }

            if (spinAction.bindings.Count == 0)
            {
                spinAction.AddBinding("<Gamepad>/buttonNorth");
            }

            if (rangedAction.bindings.Count == 0)
            {
                rangedAction.AddBinding("<Gamepad>/buttonEast");
            }

            if (changeWeaponAction.bindings.Count == 0)
            {
                changeWeaponAction.AddBinding("<Gamepad>/rightTrigger");
            }

            if (pickupAction.bindings.Count == 0)
            {
                pickupAction.AddBinding("<Gamepad>/rightShoulder");
            }

            if (witchLadderAction.bindings.Count == 0)
            {
                witchLadderAction.AddBinding("<Gamepad>/select");
            }

            if (pauseAction.bindings.Count == 0)
            {
                pauseAction.AddBinding("<Gamepad>/start");
                pauseAction.AddBinding("<Keyboard>/escape");
            }
        }
#else
        [SerializeField] private string horizontalAxis = "Horizontal";
        [SerializeField] private string verticalAxis = "Vertical";
        [SerializeField] private KeyCode suckKey = KeyCode.F;
        [SerializeField] private KeyCode jumpKey = KeyCode.None;
        [SerializeField] private KeyCode dashKey = KeyCode.Space;

        private void Update()
        {
            Move = new Vector2(Input.GetAxisRaw(horizontalAxis), Input.GetAxisRaw(verticalAxis));
            AimStick = Vector2.zero;
            PointerPosition = Input.mousePosition;
            PrimaryHeld = Input.GetMouseButton(0) || Input.GetKey(suckKey);
            PrimaryPressed = Input.GetMouseButtonDown(0) || Input.GetKeyDown(suckKey);
            SecondaryHeld = Input.GetMouseButton(1);
            SecondaryPressed = Input.GetMouseButtonDown(1);
            SelectedSlot = Input.GetKeyDown(KeyCode.Alpha1) ? 0
                : Input.GetKeyDown(KeyCode.Alpha2) ? 1
                : Input.GetKeyDown(KeyCode.Alpha3) ? 2
                : -1;
            CycleDirection = 0;
            JumpPressed = jumpKey != KeyCode.None && Input.GetKeyDown(jumpKey);
            DashPressed = Input.GetKeyDown(dashKey);
            CameraRotate = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            CameraZoom = Input.mouseScrollDelta.y;
            UsingPointer = true;
        }
#endif
    }
}
