using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerManager : CharacterManager
    {
        private InputManager inputManager;
        private Animator animator;
        private CameraManager cameraManager;
        private PlayerStats playerStats;
        private PlayerAnimatorHandler playerAnimatorHandler;
        private PlayerLocomotion playerLocomotion;
        private PlayerAttacker playerAttacker;
        private PlayerWeaponSlotManager playerWeaponSlotManager;

        [Header("User Interface")]
        public GameObject interactablePopUp;
        public GameObject itemPopUp;
        private float itemPopUpTimerCurrent = 0;
        private float itemPopUpTimerMax = 3;
        private InteractableUI interactableUI;

        [Header("Player Flags")]
        public bool isInteracting;
        public bool isSprinting;
        public bool isAirborne;
        public bool isGrounded;
        public bool canDoCombo;

        public bool isUsingRightHand;
        public bool isUsingLeftHand;
        public bool isInvulnerable;
        public bool HasRollIFrames => playerLocomotion != null && playerLocomotion.HasRollIFrames;

        public bool isBlocking;
        public bool isBlockingLeftHand;
        public bool isBlockingRightHand;
        public bool isBlockingTwoHand;

        [Header("Combat State")]
        [Tooltip("Whether a nearby enemy or recent damage currently keeps the player in combat")]
        public bool isInCombat;
        [Tooltip("Enemies targeting the player within this distance (metres) keep the player in combat")]
        [SerializeField] private float _combatRadius = 25f;
        [Tooltip("Seconds combat lingers after the last threat")]
        [SerializeField] private float _combatLingerTime = 4f;
        private float _lastCombatTime = float.NegativeInfinity;

        protected override void Awake()
        {
            base.Awake(); // Calls the character maanger awake function
            cameraManager = FindObjectOfType<CameraManager>();
            inputManager = GetComponent<InputManager>();
            animator = GetComponentInChildren<Animator>();
            playerStats = GetComponent<PlayerStats>();
            playerLocomotion = GetComponent<PlayerLocomotion>();
            playerAnimatorHandler = GetComponentInChildren<PlayerAnimatorHandler>();
            playerAttacker = GetComponentInChildren<PlayerAttacker>();
            playerWeaponSlotManager = GetComponentInChildren<PlayerWeaponSlotManager>();
            interactableUI = FindObjectOfType<InteractableUI>();
            backStabCollider = GetComponentInChildren<CriticalDamageCollider>();
        }

        // Update is called once per frame
        void Update()
        {
            float delta = Time.deltaTime;
            playerAnimatorHandler.UpdateParryState();
            playerAttacker.TickAttackState();

            isInteracting = animator.GetBool("isInteracting");
            canDoCombo = animator.GetBool("canDoCombo");
            isUsingRightHand = animator.GetBool("isUsingRightHand");
            isUsingLeftHand = animator.GetBool("isUsingLeftHand");
            isInvulnerable = animator.GetBool("isInvulnerable");

            animator.SetBool("isBlockingRightHand", isBlockingRightHand);
            animator.SetBool("isBlockingLeftHand", isBlockingLeftHand);
            animator.SetBool("isBlockingTwoHand", isBlockingTwoHand);
            animator.SetBool("isAirborne", isAirborne);
            animator.SetBool("isDead", playerStats.isDead);

            SetIsBlocking(); // This may need to go somewhere else for readability
            UpdateCombatState();

            inputManager.flag_Roll = false;
            inputManager.flag_Sprint = false;
            inputManager.TickInput(delta);

            playerLocomotion.HandleLandingRecovery(delta);
            playerAnimatorHandler.canRotate = animator.GetBool("canRotate");
            playerLocomotion.HandleRollingAndSprinting(delta);
            playerLocomotion.HandleJumping();
            playerLocomotion.HandleActionCancel();
            playerAnimatorHandler.UpdateStandingJumpPose(delta);
            playerLocomotion.UpdateLocomotionAnimation();
            playerAnimatorHandler.UpdateGuardPresentation(delta);

            // Draw weapons for camera-relative (combat) movement, put them away for free movement.
            // Runs after input: acting hands draw immediately; free arms animate their transfer.
            playerWeaponSlotManager.SetSheathed(!playerLocomotion.isStrafing);
            playerAnimatorHandler.UpdateAttackCharge(delta);

            playerStats.PassiveRegenerateHealth();
            playerStats.PassiveRegenerateMana();

            CheckForInteractableObject();

            HandleDeathState();
        }

        private void FixedUpdate()
        {
            float delta = Time.fixedDeltaTime;

            if (playerStats.isDead)
                return;
            playerLocomotion.HandleMovement(delta);
            playerLocomotion.HandleFalling(delta, playerLocomotion.moveDirection);
            playerLocomotion.HandleRotation(delta);
            playerLocomotion.PushLooseObjects(delta);
        }

        private void LateUpdate()
        {
            // Set inputs and flags to false so they can only be called once per frame
            #region Check for Inputs
            inputManager.flag_Roll = false;
            inputManager.input_RT = false;
            inputManager.input_LT = false;
            inputManager.input_Dpad_Up = false;
            inputManager.input_Dpad_Down = false;
            inputManager.input_Dpad_Left = false;
            inputManager.input_Dpad_Right = false;
            inputManager.input_A = false;
            inputManager.input_Jump = false;
            inputManager.input_LeftPanel = false;
            #endregion

            float delta = Time.deltaTime;

            if (cameraManager != null)
            {
                cameraManager.HandleCameraZoom(delta, inputManager.mouseScrollY);
                cameraManager.FollowTarget(delta);
                cameraManager.HandleCameraRotation(delta, inputManager.mouseX, inputManager.mouseY);
            }

            if (isAirborne)
                playerLocomotion.InAirTimer = playerLocomotion.InAirTimer + Time.deltaTime;
        }

        private bool SetIsBlocking()
        {
            if (isBlockingLeftHand == true || isBlockingRightHand == true || isBlockingTwoHand == true)
                isBlocking = true;

            else
                isBlocking = false;

            return isBlocking;
        }

        // Called when the player deals or takes damage
        public void MarkInCombat()
        {
            _lastCombatTime = Time.time;
        }

        private void UpdateCombatState()
        {
            float _radiusSqr = _combatRadius * _combatRadius;

            foreach (EnemyManager _enemy in EnemyManager.active)
            {
                if (_enemy.IsTargeting(playerStats) &&
                    (_enemy.transform.position - transform.position).sqrMagnitude <= _radiusSqr)
                {
                    _lastCombatTime = Time.time;
                    break;
                }
            }

            isInCombat = Time.time - _lastCombatTime <= _combatLingerTime;
        }

        #region Player Interactions
        public void CheckForInteractableObject()    // this entire thing will probabably be moved to its own class
        {
            if (inputManager.flag_LeftPanel)
            {
                interactablePopUp.SetActive(false);
                return;
            }
            RaycastHit hit;

            if (Physics.SphereCast(transform.position, 0.3f, transform.forward, out hit, 1f))
            {
                if (isInteracting)
                    return;

                if (hit.collider.tag != "Interactable")
                    return;

                Debug.Log("Collided with an interactable object!");
                Interactable interactableObject = hit.collider.GetComponent<Interactable>();

                if (interactableObject == null)
                    return;

                string interactableText = interactableObject.interactableText;
                interactableUI.interactableText.text = interactableText;
                interactablePopUp.SetActive(true);

                if (inputManager.input_A && !isInteracting)
                {
                    hit.collider.GetComponent<Interactable>().Interact(this);
                    interactablePopUp.SetActive(false); // Bug Fix. Interactable text not automatically disabling
                }
            }

            else
            {
                // disable the interatable popup if there is no interactable object in range
                if (interactablePopUp != null)
                {
                    interactablePopUp.SetActive(false);
                }
            }

            //when all of this functionality is put into its own class, must allow for multiple item popups at once
            // check if there is an item popup currently active
            if (itemPopUp != null)
            {
                // if so, start the timer
                itemPopUpTimerCurrent -= Time.deltaTime;

                // if the timer reaches zero, disable the item popup and restart the timer for next time
                if (itemPopUpTimerCurrent <= 0)
                {
                    itemPopUp.SetActive(false);
                    itemPopUpTimerCurrent = itemPopUpTimerMax;
                }
            }
        }

        /*
        public void OpenChestInteraction(Transform _playerStandsHereWhenOpeningChest)
        {
            playerLocomotion.rigidbody.linearVelocity = Vector3.zero; // Stops the player from ice skating while looting
            transform.position = _playerStandsHereWhenOpeningChest.transform.position;
            playerAnimatorHandler.PlayTargetAnimation("Open_Chest", true);
        }
        */
        #endregion

        public override void HandleDeathState()
        {
            base.HandleDeathState();
        }
    }
}