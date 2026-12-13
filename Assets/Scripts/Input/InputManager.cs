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
        public bool input_LB;
        public bool input_CriticalAttack;
        public bool input_Sheath;
        public bool input_Jump;
        public bool input_LeftPanel;
        public bool input_Dpad_Up;
        public bool input_Dpad_Down;
        public bool input_Dpad_Left;
        public bool input_Dpad_Right;

        // Flag Variables
        [Header("Flags")]
        public bool flag_Roll;
        public bool flag_Sheath;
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
                inputActions.PlayerActions.RB.performed += i => input_RB = true;    // may use cancelled here in the future for heavy attacks
                inputActions.PlayerActions.RB.canceled += i => input_RB = false;

                inputActions.PlayerActions.LB.performed += i => input_LB = true;
                inputActions.PlayerActions.LB.canceled += i => input_LB = false;

                inputActions.PlayerQuickslots.DPadRight.performed += inputActions => input_Dpad_Right = true;
                inputActions.PlayerQuickslots.DPadLeft.performed += inputActions => input_Dpad_Left = true;

                inputActions.PlayerActions.Interact.performed += i => input_A = true;
                inputActions.PlayerActions.Jump.performed += i => input_Jump = true;
                inputActions.PlayerActions.Roll.performed += i => input_B = true;
                inputActions.PlayerActions.Roll.canceled += i => input_B = false;    // Using cancelled here becase sprint uses the same keybind (but holding).
                inputActions.PlayerActions.UICharacter.performed += i => input_LeftPanel = true;
                inputActions.PlayerActions.Sheath.performed += i => input_Sheath = true;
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
            _rightTriggerHeld = _leftTriggerHeld = _criticalAttackHeld = false;
            input_RT = input_LT = input_CriticalAttack = false;
            timer_RB_Input = timer_LB_Input = timer_Roll_Input = 0;
            if (playerLocomotion != null) playerLocomotion.ClearCombatInputHold();
            if (playerAttacker != null) playerAttacker.SetBlockingHand(BlockingHand.None);
        }

        public void TickInput(float _delta)
        {
            HandlePlayerMoveInput(_delta);
            HandleCameraMoveInput(_delta);
            HandleCameraZoomInput(_delta);
            HandleRollInput(_delta);
            HandleQuickSlotInput();
            HandleLeftPanelInput();
            HandleSheathInput();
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

        private void HandleRollInput(float _delta)
        {
            if (input_B)
            {
                timer_Roll_Input += _delta;

                // Out of combat sprinting is free, so an empty bar doesn't stop it
                bool _sprintIsFree = !playerManager.isInCombat;

                if (playerStats.stamina_Current <= 0 && !_sprintIsFree)
                {
                    input_B = false;
                    flag_Sprint = false;
                }

                if (moveAmount > 0.5f && (playerStats.stamina_Current > 0 || _sprintIsFree))
                {
                    flag_Sprint = true;
                }
            }

            else
            {
                flag_Sprint = false;

                if (timer_Roll_Input > 0 && timer_Roll_Input < 0.5f)
                {
                    flag_Sprint = false;
                    flag_Roll = true;
                }

                timer_Roll_Input = 0;
            }
        }

        private void HandleWeaponInput(float _delta)
        {
            if (playerStats.isDead || uiManager.leftPanel.activeSelf || uiManager.selectWindow.activeSelf)
            {
                playerAttacker.ClearBufferedAttack();
                playerAttacker.SetBlockingHand(BlockingHand.None);
                playerLocomotion.ClearCombatInputHold();
                timer_RB_Input = timer_LB_Input = 0;
                return;
            }

            // Held state is separate from the RT/LT press flags cleared in LateUpdate.
            // This covers charging melee, drawing/aiming bows, casters and shield holds.
            playerLocomotion.SetCombatInputHeld(input_RB || input_LB ||
                _rightTriggerHeld || _leftTriggerHeld || _criticalAttackHeld);

            WeaponItem right = playerInventory.rightWeapon;
            WeaponItem left = playerInventory.leftWeapon;
            BlockingHand block = CombatInputRules.ResolveBlock(
                playerInventory.GetHandEquipment(right), playerInventory.GetHandEquipment(left), input_RB, input_LB);
            playerAttacker.SetBlockingHand(block);

            if (block != BlockingHand.None)
            {
                // The empty-hand control is consumed by guarding, not charged into a punch.
                // Block intent also discards pending attacks while an existing action finishes.
                timer_RB_Input = timer_LB_Input = 0;
                playerAttacker.ClearBufferedAttack();
                if (input_RB && input_LB && playerManager.isBlockingLeftHand && left != null && left.isShield)
                    playerAttacker.HandleWeaponSpecialLeft(left);
                else if (input_RB && input_LB && playerManager.isBlockingRightHand && right != null && right.isShield)
                    playerAttacker.HandleWeaponSpecialRight(right);
                return;
            }

            playerAttacker.HandleBufferedAttack();
            if (right != null)
            {
                if (right.isMeleeWeapon)
                {
                    if (input_RB) timer_RB_Input += _delta;
                    else if (timer_RB_Input > 0)
                    {
                        playerAttacker.HandleRBAction(timer_RB_Input);
                        timer_RB_Input = 0;
                    }
                }
                else if (input_RB) playerAttacker.HandleRBAction();
            }
            else timer_RB_Input = 0;

            if (left != null)
            {
                if (left.isMeleeWeapon)
                {
                    if (input_LB) timer_LB_Input += _delta;
                    else if (timer_LB_Input > 0)
                    {
                        playerAttacker.HandleLBAction(timer_LB_Input);
                        timer_LB_Input = 0;
                    }
                }
                else if (input_LB) playerAttacker.HandleLBAction();
            }
            else timer_LB_Input = 0;
        }

        private void HandleQuickSlotInput()
        {
            if (input_Dpad_Right || input_Dpad_Left)
            {
                timer_RB_Input = timer_LB_Input = 0;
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
            if (input_LeftPanel)
            {
                flag_LeftPanel = !flag_LeftPanel;

                if (flag_LeftPanel)
                {
                    uiManager.UpdateWeaponInventorySlots();
                    uiManager.OpenLeftPanelWindow();
                    uiManager.hudWindow.SetActive(false);
                }

                else
                {
                    uiManager.CloseSelectWindow();
                    uiManager.CloseLeftPanelWindows();
                    uiManager.hudWindow.SetActive(true);
                }
            }
        }

        // tbd - something wrong with weaponslotmanager.xxx here
        private void HandleSheathInput()
        {
            if (input_Sheath)
            {
                input_Sheath = false;

                flag_Sheath = !flag_Sheath;

                if (flag_Sheath)
                {
                    // Sheath Weapons
                    weaponSlotManager.LoadWeaponOnSlot(playerInventory.rightWeapon, false);
                    weaponSlotManager.LoadWeaponOnSlot(playerInventory.leftWeapon, true);
                }

                else
                {
                    // Unsheath Weapons
                    weaponSlotManager.LoadWeaponOnSlot(playerInventory.rightWeapon, false);
                    weaponSlotManager.LoadWeaponOnSlot(playerInventory.leftWeapon, true);
                }
            }
        }

        private void HandleCriticalAttackInput()
        {
            bool requested = input_CriticalAttack;
            input_CriticalAttack = false;
            if (requested && !playerStats.isDead && !playerAnimatorHandler.animator.GetBool("isInteracting") &&
                !uiManager.leftPanel.activeSelf && !uiManager.selectWindow.activeSelf)
            {
                playerAttacker.AttemptBackStabOrParry();
            }
        }
    }
}
