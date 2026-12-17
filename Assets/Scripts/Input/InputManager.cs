using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class InputManager : MonoBehaviour
    {
        // References
        private PlayerControls inputActions;
        private PlayerAttacker playerAttacker;
        private PlayerInventory playerInventory;
        private PlayerManager playerManager;
        private PlayerStats playerStats;
        private PlayerWeaponSlotManager weaponSlotManager;
        private WeaponInventorySlot weaponInventorySlot;
        private CameraManager cameraManager;
        private UIManager uiManager;
        private PlayerAnimatorHandler playerAnimatorHandler;
        private PlayerLocomotion playerLocomotion;
        private bool _rightTriggerHeld;
        private bool _leftTriggerHeld;
        private bool _criticalAttackHeld;
        private bool _attackInputHeld;
        private bool _blockInputHeld;
        private bool _discardAttackUntilRelease;
        private WeaponItem _attackInputWeapon;
        private AttackHand _attackInputHand;

        // Direction Variables
        [Header("Direction")]
        public float horizontal;
        public float vertical;

        // Mouse Variables
        [Header("Mouse")]
        public float moveAmount;
        public float mouseX;
        public float mouseY;

        public float mouseScrollY;
        private float mouseScrollYMinimum = 0;
        private float mouseScrollYMaximum = 12;

        // Input Variables
        [Header("Inputs")]
        public bool input_B;
        public bool input_A;
        public bool input_RT;
        public bool input_LT;
        public bool input_RB;
        public bool input_RBHold;
        public bool input_LB { get; set; }
        public bool input_CriticalAttack;
        public bool input_Jump;
        public bool input_Crouch;
        public bool input_LeftPanel;
        public bool input_Dpad_Up;
        public bool input_Dpad_Down;
        public bool input_Dpad_Left;
        public bool input_Dpad_Right;

        // Flag Variables
        [Header("Flags")]
        public bool flag_Roll;
        public bool GuardDodgeRequested { get; private set; }
        public bool flag_Sprint;
        public bool flag_Combo;
        public bool flag_LeftPanel;

        // Timer Variables
        [Header("Timers")]
        public float timer_Roll_Input;
        public float timer_RB_Input;
        public float timer_LB_Input;

        [Header("Backstab")]
        public Transform criticalAttackRayCastStartPoint;

        // Input Vectors
        private Vector2 playerMoveInput;
        private Vector2 cameraMoveInput;

        // Camera Zoom variables
        private float cameraZoomMoveInput;

        private void Awake()
        {
            playerAttacker = GetComponentInChildren<PlayerAttacker>();
            playerInventory = GetComponent<PlayerInventory>();
            playerManager = GetComponent<PlayerManager>();
            playerStats = GetComponent<PlayerStats>();
            weaponSlotManager = GetComponentInChildren<PlayerWeaponSlotManager>();
            weaponInventorySlot = GetComponentInChildren<WeaponInventorySlot>();
            uiManager = FindObjectOfType<UIManager>();
            cameraManager = FindObjectOfType<CameraManager>();
            playerAnimatorHandler = GetComponentInChildren<PlayerAnimatorHandler>();
            playerLocomotion = GetComponent<PlayerLocomotion>();
        }

        private void Update()
        {
            //Debug.Log("timer_RB: " + timer);
        }

        public void OnEnable()
        {
            if (inputActions == null)
            {
                inputActions = new PlayerControls();
                inputActions.PlayerMovement.PlayerMove.performed += inputActions => playerMoveInput = inputActions.ReadValue<Vector2>();
                inputActions.PlayerMovement.PlayerMove.canceled += i => playerMoveInput = Vector2.zero;
                inputActions.PlayerMovement.CameraMove.performed += i => cameraMoveInput = i.ReadValue<Vector2>();
                inputActions.PlayerMovement.CameraMove.canceled += i => cameraMoveInput = Vector2.zero;
                inputActions.PlayerMovement.CameraZoom.performed += i => cameraZoomMoveInput = i.ReadValue<float>();
                inputActions.PlayerMovement.CameraZoom.canceled += i => cameraZoomMoveInput = 0;

                inputActions.PlayerActions.RT.performed += i => { input_RT = true; _rightTriggerHeld = true; };
                inputActions.PlayerActions.RT.canceled += i => _rightTriggerHeld = false;
                inputActions.PlayerActions.LT.performed += i => { input_LT = true; _leftTriggerHeld = true; };
                inputActions.PlayerActions.LT.canceled += i => _leftTriggerHeld = false;
                // Legacy action names: RB = left mouse/RT, LB = right mouse/LT.
                inputActions.PlayerActions.RB.performed += i => input_RB = true;
                inputActions.PlayerActions.RB.canceled += i => input_RB = false;

                inputActions.PlayerActions.LB.performed += i => input_LB = true;
                inputActions.PlayerActions.LB.canceled += i => input_LB = false;

                inputActions.PlayerQuickslots.DPadRight.performed += inputActions => input_Dpad_Right = true;
                inputActions.PlayerQuickslots.DPadLeft.performed += inputActions => input_Dpad_Left = true;

                inputActions.PlayerActions.Interact.performed += i => input_A = true;
                inputActions.PlayerActions.Jump.performed += i => input_Jump = true;
                var crouch = inputActions.asset.FindAction("Player Actions/Crouch", true);
                crouch.performed += i => input_Crouch = true;
                crouch.canceled += i => input_Crouch = false;
                inputActions.PlayerActions.Roll.performed += i => input_B = true;
                inputActions.PlayerActions.Roll.canceled += i => input_B = false; // Legacy action name; now sprint only.
                inputActions.PlayerActions.UICharacter.performed += i => input_LeftPanel = true;
                inputActions.PlayerActions.CriticalAttack.performed += i => { input_CriticalAttack = true; _criticalAttackHeld = true; };
                inputActions.PlayerActions.CriticalAttack.canceled += i => _criticalAttackHeld = false;
            }

            inputActions.Enable();
        }

        private void OnDisable()
        {
            inputActions?.Disable();
            playerMoveInput = cameraMoveInput = Vector2.zero;
            cameraZoomMoveInput = 0;
            horizontal = vertical = moveAmount = 0;
            input_RB = input_LB = input_B = false;
            input_Crouch = false;
            _rightTriggerHeld = _leftTriggerHeld = _criticalAttackHeld = false;
            _blockInputHeld = false;
            input_RT = input_LT = input_CriticalAttack = false;
            timer_RB_Input = timer_LB_Input = timer_Roll_Input = 0;
            ResetAttackInput(false);
            input_Jump = flag_Roll = flag_Sprint = false;
            if (playerLocomotion != null) playerLocomotion.ClearBufferedMovementActions();
            if (playerLocomotion != null) playerLocomotion.ClearCombatInputHold();
            if (playerAttacker != null) playerAttacker.SetBlockingHand(BlockingHand.None);
            if (playerAnimatorHandler != null) playerAnimatorHandler.ClearAttackCharge();
        }

        public void TickInput(float _delta)
        {
            GuardDodgeRequested = false;
            HandleLeftPanelInput();
            HandlePlayerMoveInput(_delta);
            if (uiManager.leftPanel.activeSelf)
            {
                mouseX = mouseY = 0;
                input_A = input_Jump = flag_Sprint = false;
                HandleWeaponInput(_delta);
                return;
            }
            HandleCameraMoveInput(_delta);
            HandleCameraZoomInput(_delta);
            HandleQuickSlotInput();
            playerLocomotion.UpdateCrouch(input_Crouch && !input_RB && !playerStats.isDead &&
                !uiManager.leftPanel.activeSelf && !uiManager.selectWindow.activeSelf);
            HandleSprintInput();
            HandleWeaponInput(_delta);
            HandleCriticalAttackInput();
        }

        private void HandlePlayerMoveInput(float _delta)
        {
            // player move input
            Vector2 movement = Vector2.ClampMagnitude(playerMoveInput, 1f);
            horizontal = movement.x;
            vertical = movement.y;
            moveAmount = movement.magnitude;
        }

        public void ClearMenuActionInputs()
        {
            // Closing with a click, B or a held trigger must not become a gameplay action.
            input_A = input_B = input_Jump = input_Crouch = input_RB = input_LB = false;
            input_RT = input_LT = input_CriticalAttack = input_Dpad_Left = input_Dpad_Right = false;
            _rightTriggerHeld = _leftTriggerHeld = _criticalAttackHeld = _blockInputHeld = false;
            flag_Roll = flag_Sprint = false;
            ResetAttackInput(true);
        }

        private void HandleCameraMoveInput(float _delta)
        {
            // camera move input
            mouseX = cameraMoveInput.x;
            mouseY = cameraMoveInput.y;
        }

        private void HandleCameraZoomInput(float _delta)
        {
            // camera zoom move input
            if (cameraZoomMoveInput > 0 && cameraManager.cameraTransform.localPosition.z < cameraManager.getCameraZoomMinimum())
                mouseScrollY++;

            else if (mouseScrollY > cameraManager.getCameraZoomDifference())
                mouseScrollY = cameraManager.getCameraZoomDifference();

            if (cameraZoomMoveInput < 0 && cameraManager.cameraTransform.localPosition.z > cameraManager.getCameraZoomMaximum())
                mouseScrollY--;

            else if (mouseScrollY < -cameraManager.getCameraZoomDifference())
                mouseScrollY = -cameraManager.getCameraZoomDifference();
        }

        private void HandleSprintInput()
        {
            // Presses/releases/double taps of sprint never request a dodge.
            timer_Roll_Input = 0;
            flag_Sprint = !playerStats.isDead && !uiManager.leftPanel.activeSelf && !uiManager.selectWindow.activeSelf &&
                input_B && !input_LB && moveAmount > 0.5f;
        }

        private void ResetAttackInput(bool suppressUntilRelease)
        {
            _attackInputHeld = false;
            _attackInputWeapon = null;
            _discardAttackUntilRelease = suppressUntilRelease;
            timer_RB_Input = timer_LB_Input = 0;
            if (playerAnimatorHandler != null) playerAnimatorHandler.ClearAttackCharge();
        }

        private void HandleWeaponInput(float _delta)
        {
            bool blockPressed = input_LB && !_blockInputHeld;
            _blockInputHeld = input_LB;
            if (playerStats.isDead || uiManager.leftPanel.activeSelf || uiManager.selectWindow.activeSelf)
            {
                ResetAttackInput(input_RB);
                playerAttacker.ClearBufferedAttack();
                playerAttacker.SetBlockingHand(BlockingHand.None);
                playerLocomotion.ClearCombatInputHold();
                input_Jump = flag_Roll = flag_Sprint = false;
                playerLocomotion.ClearBufferedMovementActions();
                return;
            }

            // Held state is separate from the RT/LT press flags cleared in LateUpdate.
            // This covers charging melee, drawing/aiming bows, casters and shield holds.
            bool dual = playerInventory.IsDualWielding;
            playerLocomotion.SetCombatInputHeld(input_LB || _leftTriggerHeld || _criticalAttackHeld ||
                input_RB || _rightTriggerHeld);

            WeaponItem right = playerInventory.rightWeapon;
            WeaponItem left = playerInventory.leftWeapon;
            HandEquipment rightKind = playerInventory.GetHandEquipment(right);
            HandEquipment leftKind = playerInventory.GetHandEquipment(left);
            AttackHand hand = CombatInputRules.ResolveAttackHand(rightKind, leftKind);
            WeaponItem weapon = (hand == AttackHand.Left ? left : right) ?? playerInventory.unarmedWeapon;
            if (_attackInputHeld && (_attackInputWeapon != weapon || _attackInputHand != hand))
            {
                ResetAttackInput(input_RB);
                playerAttacker.ClearBufferedAttack();
            }
            BlockingHand block = CombatInputRules.ResolveBlock(rightKind, leftKind, input_LB);
            if (blockPressed && block != BlockingHand.None)
            {
                // A new guard press wins over charge/release in the same frame.
                // Require attack to be released before it can charge again, even
                // if guard is released first. Already committed swings stay locked.
                ResetAttackInput(input_RB);
                playerAttacker.ClearBufferedAttack();
            }
            if (!input_RB) _discardAttackUntilRelease = false;
            bool attackHeld = input_RB && !_discardAttackUntilRelease;
            bool attackReleased = _attackInputHeld && !input_RB;
            bool parryRequested = attackHeld && !_attackInputHeld && !blockPressed && block != BlockingHand.None;
            // Full-body attacks/parries need standing clearance; don't queue them
            // under a low ceiling or replay a suppressed charge on release.
            if ((attackHeld || attackReleased || parryRequested) && !playerLocomotion.TryStandForAction())
            {
                ResetAttackInput(input_RB);
                input_CriticalAttack = false;
                return;
            }
            // Keep the guarding hand selected until the parry has claimed it.
            if (parryRequested) playerAttacker.SetBlockingHand(block);
            else playerAttacker.SetBlockingHand(attackHeld || attackReleased ? BlockingHand.None : block);

            // Crouching uses the same dodge as guarding. Guard intent still works
            // while an action temporarily lowers the guard or queues a landing roll.
            if (input_Jump && (playerLocomotion.IsCrouching || block != BlockingHand.None))
            {
                input_Jump = false;
                GuardDodgeRequested = block != BlockingHand.None;
                flag_Roll = true;
                flag_Sprint = false;
                playerLocomotion.ClearBufferedJump();
                ResetAttackInput(input_RB);
                playerAttacker.ClearBufferedAttack();
                return;
            }

            if (parryRequested)
            {
                // Attack-on-guard is a one-shot parry, not a charge or an attack
                // queued for release. Busy/airborne attempts are consumed too.
                ResetAttackInput(true);
                playerAttacker.ClearBufferedAttack();
                input_CriticalAttack = false;
                playerAttacker.TryParryFromGuard();
                return;
            }

            if (dual)
            {
                // Consume on press. Holding or releasing cannot add a second swing.
                if (attackHeld)
                {
                    ResetAttackInput(true);
                    playerAttacker.QueueDualAttack();
                }
                playerAttacker.HandleBufferedAttack();
                return;
            }

            if (block != BlockingHand.None && !attackHeld && !attackReleased)
            {
                playerAttacker.ClearBufferedAttack();
                playerAnimatorHandler.ClearAttackCharge();
                return;
            }

            playerAttacker.HandleBufferedAttack();
            if (attackHeld && weapon != null)
            {
                if (!_attackInputHeld)
                {
                    _attackInputHand = hand;
                    _attackInputWeapon = weapon;
                }
                _attackInputHeld = true;
                if (weapon.isMeleeWeapon || weapon.isShield)
                    timer_RB_Input += Mathf.Max(0f, _delta);
                else if (hand == AttackHand.Left)
                    playerAttacker.HandleLBAction();
                else
                    playerAttacker.HandleRBAction(); // Preserve held caster activation.
            }
            else if (attackReleased)
            {
                // Ownership is latched on press: swapping hands/items cancels rather
                // than releasing a charged attack from a different weapon.
                if (_attackInputWeapon == weapon && _attackInputHand == hand && timer_RB_Input > 0f)
                {
                    if (hand == AttackHand.Left) playerAttacker.HandleLBAction(timer_RB_Input);
                    else playerAttacker.HandleRBAction(timer_RB_Input);
                }
                _attackInputHeld = false;
                _attackInputWeapon = null;
                timer_RB_Input = 0f;
            }
            // Existing anticipation clip is right-handed; do not display it on the
            // wrong arm when the attack owner is the off hand.
            playerAnimatorHandler.SetAttackChargeIntent(hand == AttackHand.Right ? weapon : null,
                attackHeld && hand == AttackHand.Right, timer_RB_Input);
        }

        private void HandleQuickSlotInput()
        {
            if (input_Dpad_Right || input_Dpad_Left)
            {
                ResetAttackInput(input_RB);
                playerAttacker.ClearBufferedAttack();
            }
            if (input_Dpad_Right)
            {
                playerInventory.ChangeRightWeapon();
            }

            if (input_Dpad_Left)
            {
                playerInventory.ChangeLeftWeapon();
            }
        }

        private void HandleLeftPanelInput()
        {
            uiManager.HandleInterfaceInput(input_LeftPanel);
            input_LeftPanel = false;
            flag_LeftPanel = uiManager.IsInterfaceOpen;
        }

        private void HandleCriticalAttackInput()
        {
            bool requested = input_CriticalAttack;
            input_CriticalAttack = false;
            AttackHand hand = CombatInputRules.ResolveAttackHand(playerInventory.GetHandEquipment(playerInventory.rightWeapon),
                playerInventory.GetHandEquipment(playerInventory.leftWeapon));
            if (requested && !input_LB && hand == AttackHand.Right && playerInventory.rightWeapon != null &&
                !playerInventory.rightWeapon.isShield && !playerStats.isDead && !playerAnimatorHandler.animator.GetBool("isInteracting") &&
                !uiManager.leftPanel.activeSelf && !uiManager.selectWindow.activeSelf)
            {
                playerAttacker.AttemptBackStabOrParry();
                if (playerAnimatorHandler.animator.GetBool("isInteracting")) ResetAttackInput(input_RB);
            }
        }
    }
}
