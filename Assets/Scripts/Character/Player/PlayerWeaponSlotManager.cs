using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerWeaponSlotManager : MonoBehaviour
    {
        private PlayerStats playerStats;
        private InputManager inputManager;
        private PlayerInventory playerInventory;
        private PlayerManager playerManager;

        public WeaponItem attackingWeapon;

        public WeaponHolderSlot leftHandSlot;
        public WeaponHolderSlot rightHandSlot;

        #region Create sheath WeaponSlot variables
        public WeaponHolderSlot sheathHeavy01;
        public WeaponHolderSlot sheathHeavy02;
        public WeaponHolderSlot sheathLightRight01;
        public WeaponHolderSlot sheathLightRight02;
        public WeaponHolderSlot sheathLightLeft01;
        public WeaponHolderSlot sheathLightLeft02;
        [Tooltip("Upper shield slot: any single shield, or the main-hand shield when both hands have shields")]
        public WeaponHolderSlot sheathShield01;
        [Tooltip("Lower shield slot: the off-hand shield only when a main-hand shield is also equipped")]
        public WeaponHolderSlot sheathShield02;
        public WeaponHolderSlot sheathBow01;
        public WeaponHolderSlot sheathBow02;
        //public WeaponHolderSlot backSlot;
        #endregion

        public DamageCollider leftHandDamageCollider;
        public DamageCollider rightHandDamageCollider;

        [Header("Sheathing")]
        [Tooltip("Read-only. Weapons are sheathed during free movement and drawn during camera-relative (strafe) movement")]
        [SerializeField] private bool _isSheathed;
        private WeaponHolderSlot _rightSheathSlot;
        private WeaponHolderSlot _leftSheathSlot;
        [Tooltip("Normalized reach time when the weapon transfers between hand and body")]
        [Range(0.1f, 0.9f)] [SerializeField] private float _equipmentTransferTime = 0.5f;
        [Tooltip("Blend in/out duration for cosmetic arm animations (seconds)")]
        [Min(0.01f)] [SerializeField] private float _equipmentBlendTime = 0.08f;

        private sealed class ArmPresentation
        {
            public readonly ArmEquipmentTransition Transition = new ArmEquipmentTransition();
            public int Layer = -1;
            public int StateHash;
            public int StartFrame;
            public bool FadingOut;
        }

        private readonly ArmPresentation _rightArm = new ArmPresentation();
        private readonly ArmPresentation _leftArm = new ArmPresentation();
        private bool _presentationInitialized;
        private bool _upperIdleDirty;
        [Header("Arm Posture")]
        [Tooltip("Seconds to blend between relaxed travel, combat-ready idle and moving arms")]
        [Min(0.01f)] [SerializeField] private float _armPostureBlendTime = 0.15f;
        private int _relaxedLocomotionLayer = -1;
        private int _readyArmsLayer = -1;
        private int _twoHandedLocomotionLayer = -1;
        private int _readyPoseHash;
        private int _upperBodyLayer = -1;

        public bool IsSheathed => _isSheathed;
        public bool OneHandReady => !_isSheathed && HasOneHandEquipment;
        internal bool HasOneHandEquipment => playerInventory != null &&
            (playerInventory.rightWeapon == null || !playerInventory.rightWeapon.isTwoHand) &&
            (HasVisibleModel(playerInventory.rightWeapon) || HasVisibleModel(playerInventory.leftWeapon));

        private Animator animator;
        private PlayerAttacker playerAttacker;
        private PlayerAnimatorHandler playerAnimatorHandler;

        private QuickSlotsUI quickslotsUI;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            playerAttacker = GetComponent<PlayerAttacker>();
            playerAnimatorHandler = GetComponent<PlayerAnimatorHandler>();
            quickslotsUI = FindObjectOfType<QuickSlotsUI>();
            playerStats = GetComponentInParent<PlayerStats>();
            inputManager = GetComponentInParent<InputManager>();
            playerInventory = GetComponentInParent<PlayerInventory>();
            playerManager = GetComponentInParent<PlayerManager>();
            _rightArm.Layer = animator.GetLayerIndex("Equipment Right");
            _leftArm.Layer = animator.GetLayerIndex("Equipment Left");
            _relaxedLocomotionLayer = animator.GetLayerIndex("Relaxed Locomotion");
            _readyArmsLayer = animator.GetLayerIndex("Ready Arms");
            _twoHandedLocomotionLayer = animator.GetLayerIndex("Two-Handed Locomotion");
            _upperBodyLayer = animator.GetLayerIndex("Upper Body");
            if (_relaxedLocomotionLayer >= 0 && _readyArmsLayer >= 0)
            {
                // Static item idles must not erase the base clip's armed running arms.
                SetLayerWeightIfExists("Right Arm", 0f);
                SetLayerWeightIfExists("Left Arm", 0f);
            }

            WeaponHolderSlot[] weaponHolderSlots = GetComponentsInChildren<WeaponHolderSlot>();

            foreach (WeaponHolderSlot weaponSlot in weaponHolderSlots)
            {
                if (weaponSlot.isLeftHandSlot)
                    leftHandSlot = weaponSlot;

                else if (weaponSlot.isRightHandSlot)
                    rightHandSlot = weaponSlot;

                else if (weaponSlot.isSheathHeavy01)
                    sheathHeavy01 = weaponSlot;

                else if (weaponSlot.isSheathHeavy02)
                    sheathHeavy02 = weaponSlot;

                else if (weaponSlot.isSheathLightRight01)
                    sheathLightRight01 = weaponSlot;

                else if (weaponSlot.isSheathLightRight02)
                    sheathLightRight02 = weaponSlot;

                else if (weaponSlot.isSheathLightLeft01)
                    sheathLightLeft01 = weaponSlot;

                else if (weaponSlot.isSheathLightLeft02)
                    sheathLightLeft02 = weaponSlot;

                else if (weaponSlot.isSheathShield01)
                    sheathShield01 = weaponSlot;

                else if (weaponSlot.isSheathShield02)
                    sheathShield02 = weaponSlot;

                else if (weaponSlot.isSheathBow01)
                    sheathBow01 = weaponSlot;

                else if (weaponSlot.isSheathBow02)
                    sheathBow02 = weaponSlot;
            }
        }

        public void LoadWeaponOnSlot(WeaponItem weaponItem, bool isLeft)
        {
            CloseAllDamageColliders();
            WeaponHolderSlot hand = isLeft ? leftHandSlot : rightHandSlot;
            hand.currentWeapon = weaponItem;
            hand.LoadWeaponModel(weaponItem);
            if (isLeft) LoadLeftWeaponDamageCollider();
            else LoadRightWeaponDamageCollider();
            quickslotsUI.UpdateWeaponQuickslotsUI(isLeft, weaponItem);

            // Changing equipment invalidates any in-flight model transfer. Retain both
            // hand models so switching away from a two-handed weapon can restore the left.
            ResetPresentation(_isSheathed);
        }

        #region Sheathing
        public void SetSheathed(bool sheathed)
        {
            if (playerStats.isDead || !animator.enabled)
            {
                StopEquipmentLayer(_rightArm);
                StopEquipmentLayer(_leftArm);
                return;
            }

            _isSheathed = sheathed;
            // Initial spawn is already equipped/holstered, not an unsolicited reach animation.
            if (!_presentationInitialized)
            {
                ResetPresentation(sheathed);
                _presentationInitialized = true;
                UpdateArmPosture(true);
                return;
            }

            bool fullBodyAction = animator.GetBool("isInteracting") || playerManager.isAirborne;
            bool twoHanded = playerInventory.rightWeapon != null && playerInventory.rightWeapon.isTwoHand;
            bool blockBoth = playerManager.isBlockingTwoHand || (twoHanded && playerManager.isBlocking);
            // Charging owns the hands too: don't pose a drawn-back weapon while its
            // model is still waiting for a cosmetic unsheathing reach to complete.
            bool chargeOwnsArms = playerAnimatorHandler != null && playerAnimatorHandler.IsChargingHeavyAttack;
            TickArm(_rightArm, false, fullBodyAction || blockBoth || IsGuardPoseActive(false) || chargeOwnsArms);
            TickArm(_leftArm, true, fullBodyAction || blockBoth || IsGuardPoseActive(true) || chargeOwnsArms);
            RestoreUpperIdleWhenFree();
            UpdateArmPosture(false);
        }

        private void SetLayerWeightIfExists(string layerName, float weight)
        {
            int layer = animator.GetLayerIndex(layerName);
            if (layer >= 0) animator.SetLayerWeight(layer, weight);
        }

        private bool IsGuardPoseActive(bool isLeft)
        {
            if (isLeft ? playerManager.isBlockingLeftHand || animator.GetBool("isBlockingLeftHand")
                       : playerManager.isBlockingRightHand || animator.GetBool("isBlockingRightHand")) return true;
            if (playerAnimatorHandler != null && playerAnimatorHandler.IsGuardPoseActive(isLeft)) return true;
            if (_upperBodyLayer < 0) return false;
            string prefix = isLeft ? "Upper Body.Block_Shield_Left_" : "Upper Body.Block_Shield_Right_";
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(_upperBodyLayer);
            if (IsGuardState(current, prefix)) return true;
            return animator.IsInTransition(_upperBodyLayer) && IsGuardState(animator.GetNextAnimatorStateInfo(_upperBodyLayer), prefix);
        }

        private static bool IsGuardState(AnimatorStateInfo state, string prefix)
        {
            return state.IsName(prefix + "Start") || state.IsName(prefix + "Loop") || state.IsName(prefix + "End");
        }

        private void UpdateArmPosture(bool immediate)
        {
            if (_relaxedLocomotionLayer < 0 || _readyArmsLayer < 0) return;
            SetLayerWeightIfExists("Right Arm", 0f);
            SetLayerWeightIfExists("Left Arm", 0f);
            WeaponItem right = playerInventory.rightWeapon;
            bool twoHanded = right != null && right.isTwoHand;
            bool armed = HasVisibleModel(right) || (!twoHanded && HasVisibleModel(playerInventory.leftWeapon));
            // Do not change the pose beneath a reaching arm halfway through putting
            // equipment away. This also keeps a shield steady while its guard exits.
            bool attachmentsSheathed = (!HasVisibleModel(right) || _rightArm.Transition.IsSheathed) &&
                (twoHanded || !HasVisibleModel(playerInventory.leftWeapon) || _leftArm.Transition.IsSheathed);
            bool sheathComplete = _isSheathed && attachmentsSheathed && !_rightArm.Transition.IsPlaying && !_leftArm.Transition.IsPlaying &&
                !_rightArm.FadingOut && !_leftArm.FadingOut && !IsGuardPoseActive(false) && !IsGuardPoseActive(true);
            // Travel vs strafe follows movement mode, not weapon ownership. Unarmed
            // attacks enter strafe mode too: a forward-only override causes moonwalking.
            bool relaxed = sheathComplete;
            // Retain the sprint band at 2. Each travel gait is a complete authored clip,
            // not sprint arms sampled over a differently timed running torso and legs.
            float gait = Mathf.Clamp(new Vector2(animator.GetFloat("Horizontal"), animator.GetFloat("Vertical")).magnitude, 0f, 2f);
            animator.SetFloat("TravelGait", gait);

            int readyHash = Animator.StringToHash(twoHanded ? "Ready Arms.Ready_TwoHand" : "Ready Arms.Ready_OneHand");
            bool styleTravel = playerInventory.HasSpear || playerInventory.IsDualWielding;
            if (styleTravel) readyHash = Animator.StringToHash(playerInventory.HasSpear ? "Ready Arms.SP_Travel" : "Ready Arms.DW_Travel");
            if (_readyPoseHash != readyHash)
            {
                animator.CrossFadeInFixedTime(readyHash, _armPostureBlendTime, _readyArmsLayer);
                _readyPoseHash = readyHash;
            }

            float blend = immediate ? 1f : 1f - Mathf.Exp(-Time.deltaTime / _armPostureBlendTime);
            float readyWeight = relaxed || !armed ? 0f : 1f - Mathf.SmoothStep(0f, 1f, gait / 0.5f);
            if (styleTravel && !relaxed) readyWeight = 1f;
            animator.SetLayerWeight(_relaxedLocomotionLayer, Mathf.Lerp(animator.GetLayerWeight(_relaxedLocomotionLayer), relaxed ? 1f : 0f, blend));
            animator.SetLayerWeight(_readyArmsLayer, Mathf.Lerp(animator.GetLayerWeight(_readyArmsLayer), readyWeight, blend));
            // Drawn two-handed weapons walk, run and sprint with both hands on the grip.
            // The layer is synced to the base gait, so blending it never resets footfalls.
            if (_twoHandedLocomotionLayer >= 0)
            {
                float twoHandWeight = twoHanded && !playerInventory.HasSpear && HasVisibleModel(right) && !relaxed ? 1f : 0f;
                animator.SetLayerWeight(_twoHandedLocomotionLayer,
                    Mathf.Lerp(animator.GetLayerWeight(_twoHandedLocomotionLayer), twoHandWeight, blend));
            }
            // Ready Arms is visual readiness only; it never sets isBlocking or opens hitboxes.
        }

        private void ResetPresentation(bool sheathed)
        {
            StopEquipmentLayer(_rightArm);
            StopEquipmentLayer(_leftArm);
            _rightArm.Transition.Reset(sheathed);
            _leftArm.Transition.Reset(sheathed);
            // Shield slots are shared by priority, not fixed to a hand. Release BOTH
            // old owners before placing either new one: otherwise a relocated off-hand
            // shield can clear the main-hand shield just installed in its former slot.
            ClearSheathCopy(ref _rightSheathSlot);
            ClearSheathCopy(ref _leftSheathSlot);
            ApplyAttachment(false);
            ApplyAttachment(true);
            UpdateArmIdle(false);
            UpdateArmIdle(true);
            _upperIdleDirty = true;
            RestoreUpperIdleWhenFree();
        }

        private void TickArm(ArmPresentation arm, bool isLeft, bool actionOwnsArm)
        {
            bool wasSheathed = arm.Transition.IsSheathed;
            bool twoHanded = playerInventory.rightWeapon != null && playerInventory.rightWeapon.isTwoHand;
            WeaponItem weapon = isLeft && !twoHanded ? playerInventory.leftWeapon : playerInventory.rightWeapon;
            // The left arm supports a two-handed weapon's reach but has no visible second weapon.
            bool hasEquipment = HasVisibleModel(weapon);
            bool hasSlot = weapon != null && GetSheathSlot(weapon, isLeft && !twoHanded) != null;
            EquipmentTransitionRequest request = arm.Transition.Request(_isSheathed, actionOwnsArm);

            if (!hasEquipment || !hasSlot)
            {
                arm.Transition.Reset(_isSheathed);
                StopEquipmentLayer(arm);
            }
            else if (actionOwnsArm)
            {
                // Request already transferred the item. Fade only the interrupted
                // reach beneath Override instead of snapping the hand to idle.
                if (request == EquipmentTransitionRequest.Cancel) arm.FadingOut = true;
            }
            else if (request == EquipmentTransitionRequest.Cancel)
            {
                // Cosmetic reversals blend out; gameplay interruptions still win immediately.
                arm.FadingOut = true;
            }
            else if (request == EquipmentTransitionRequest.Start)
            {
                arm.FadingOut = false;
                string state = twoHanded ? "Equip_TwoHand" :
                    weapon.isHeavy || weapon.isShield || weapon.isBow ? "Equip_Back" : "Equip_Hip";
                if (playerInventory.HasSpear || playerInventory.IsDualWielding)
                    state = (playerInventory.HasSpear ? "SP_" : "DW_") + (_isSheathed ? "Sheathe" : "Draw");
                arm.StateHash = Animator.StringToHash((isLeft ? "Equipment Left." : "Equipment Right.") + state);
                arm.StartFrame = Time.frameCount;
                if (arm.Layer < 0 || !animator.HasState(arm.Layer, arm.StateHash))
                {
                    // Missing custom-controller support must never block gameplay or lose a weapon.
                    arm.Transition.Reset(_isSheathed);
                    StopEquipmentLayer(arm);
                }
                else
                {
                    // Keep the outgoing pose when reversing direction after contact.
                    animator.CrossFadeInFixedTime(arm.StateHash, _equipmentBlendTime, arm.Layer, 0f);
                }
            }

            if (arm.Transition.IsPlaying && Time.frameCount > arm.StartFrame)
            {
                AnimatorStateInfo state = animator.IsInTransition(arm.Layer)
                    ? animator.GetNextAnimatorStateInfo(arm.Layer) : animator.GetCurrentAnimatorStateInfo(arm.Layer);
                if (state.fullPathHash == arm.StateHash)
                {
                    float progress = Mathf.Clamp01(state.normalizedTime);
                    arm.Transition.Advance(progress, _equipmentTransferTime);
                    float fade = Mathf.Clamp(_equipmentBlendTime / Mathf.Max(0.01f, state.length), 0.01f, 0.45f);
                    float weight = Mathf.SmoothStep(0f, 1f, progress / fade) *
                        Mathf.SmoothStep(0f, 1f, (1f - progress) / fade);
                    if (arm.Transition.IsPlaying)
                        animator.SetLayerWeight(arm.Layer, Mathf.MoveTowards(animator.GetLayerWeight(arm.Layer), weight,
                            Time.deltaTime / Mathf.Max(0.01f, _equipmentBlendTime)));
                    else
                        arm.FadingOut = true;
                }
                else if (Time.frameCount > arm.StartFrame + 2)
                {
                    arm.Transition.Reset(_isSheathed);
                    StopEquipmentLayer(arm);
                }
            }

            if (arm.FadingOut && arm.Layer >= 0)
            {
                float weight = Mathf.MoveTowards(animator.GetLayerWeight(arm.Layer), 0f,
                    Time.deltaTime / Mathf.Max(0.01f, _equipmentBlendTime));
                animator.SetLayerWeight(arm.Layer, weight);
                if (weight <= 0f) arm.FadingOut = false;
            }

            if (wasSheathed != arm.Transition.IsSheathed)
            {
                ApplyAttachment(isLeft);
                UpdateArmIdle(isLeft);
                _upperIdleDirty = true;
            }
        }

        private void StopEquipmentLayer(ArmPresentation arm)
        {
            arm.FadingOut = false;
            arm.Transition.Reset(arm.Transition.IsSheathed);
            if (arm.Layer >= 0) animator.SetLayerWeight(arm.Layer, 0f);
        }

        private void ApplyAttachment(bool isLeft)
        {
            if (isLeft) ClearSheathCopy(ref _leftSheathSlot);
            else ClearSheathCopy(ref _rightSheathSlot);
            bool hiddenByTwoHanded = isLeft && playerInventory.rightWeapon != null && playerInventory.rightWeapon.isTwoHand;
            WeaponHolderSlot hand = isLeft ? leftHandSlot : rightHandSlot;
            if (hiddenByTwoHanded)
            {
                if (hand != null && hand.currentWeaponModel != null) hand.currentWeaponModel.SetActive(false);
                return;
            }
            WeaponItem weapon = isLeft ? playerInventory.leftWeapon : playerInventory.rightWeapon;
            bool sheathed = (isLeft ? _leftArm : _rightArm).Transition.IsSheathed;
            WeaponHolderSlot slot = PlaceWeapon(hand, weapon, isLeft, sheathed);
            if (isLeft) _leftSheathSlot = slot;
            else _rightSheathSlot = slot;
        }

        private void OnDisable()
        {
            StopEquipmentLayer(_rightArm);
            StopEquipmentLayer(_leftArm);
            CloseAllDamageColliders();
            ClearSheathCopy(ref _rightSheathSlot);
            ClearSheathCopy(ref _leftSheathSlot);
            _presentationInitialized = false;
        }

        private WeaponHolderSlot PlaceWeapon(WeaponHolderSlot handSlot, WeaponItem weapon, bool isLeft, bool sheathed)
        {
            WeaponHolderSlot sheathSlot = sheathed && HasVisibleModel(weapon) ? GetSheathSlot(weapon, isLeft) : null;

            if (sheathed)
            {
                if (isLeft) leftHandDamageCollider?.DisableDamageCollider();
                else rightHandDamageCollider?.DisableDamageCollider();
            }

            // No matching body slot: keep the weapon in hand rather than making it vanish
            if (handSlot != null && handSlot.currentWeaponModel != null)
                handSlot.currentWeaponModel.SetActive(sheathSlot == null);

            if (sheathSlot == null)
                return null;

            sheathSlot.LoadWeaponModel(weapon);
            sheathSlot.currentWeapon = weapon;

            if (sheathSlot.currentWeaponModel != null)
            {
                foreach (Collider _collider in sheathSlot.currentWeaponModel.GetComponentsInChildren<Collider>(true))
                    _collider.enabled = false;
            }

            return sheathSlot;
        }

        private bool HasVisibleModel(WeaponItem weapon)
        {
            return weapon != null && !weapon.isUnarmed && weapon != playerInventory.unarmedWeapon && weapon.modelPrefab != null;
        }

        // Shields fill upper then lower, with main-hand priority. Other equipment
        // retains its existing hand-specific body slots.
        private WeaponHolderSlot GetSheathSlot(WeaponItem weapon, bool isLeft)
        {
            if (weapon.isBow)
                return isLeft ? sheathBow01 : sheathBow02;

            if (weapon.isShield)
            {
                bool mainHandHasShield = HasVisibleModel(playerInventory.rightWeapon) && playerInventory.rightWeapon.isShield;
                return isLeft && mainHandHasShield ? sheathShield02 : sheathShield01;
            }

            if (weapon.isHeavy || weapon.isTwoHand)
                return isLeft ? sheathHeavy01 : sheathHeavy02;

            return isLeft ? sheathLightLeft01 : sheathLightRight01;
        }

        private static void ClearSheathCopy(ref WeaponHolderSlot slot)
        {
            if (slot == null)
                return;

            slot.UnloadWeaponAndDestroy();
            slot.currentWeaponModel = null;
            slot.currentWeapon = null;
            slot = null;
        }

        private void UpdateArmIdle(bool isLeft)
        {
            WeaponItem weapon = isLeft ? playerInventory.leftWeapon : playerInventory.rightWeapon;
            string empty = isLeft ? "Left_Arm_Empty" : "Right_Arm_Empty";
            string idle = weapon == null ? empty : isLeft ? weapon.Idle_Arm_Left_01 : weapon.Idle_Arm_Right_01;
            bool sheathed = (isLeft ? _leftArm : _rightArm).Transition.IsSheathed;
            CrossFadeIfExists(sheathed || string.IsNullOrEmpty(idle) ? empty : idle);
        }

        private void RestoreUpperIdleWhenFree()
        {
            // Upper Body also owns the shield start/loop/end. NEVER clear it on drawing
            // the other arm, or the shield's newly-started guard gets overwritten.
            if (!_upperIdleDirty || playerManager.isBlocking || IsGuardPoseActive(false) || IsGuardPoseActive(true) ||
                animator.GetBool("isInteracting")) return;
            WeaponItem right = playerInventory.rightWeapon;
            bool drawnTwoHanded = _readyArmsLayer < 0 && right != null && right.isTwoHand && !_rightArm.Transition.IsSheathed;
            CrossFadeIfExists(drawnTwoHanded ? right.Idle_TH : "Both Arms Empty");
            _upperIdleDirty = false;
        }

        private void CrossFadeIfExists(string stateName)
        {
            if (string.IsNullOrEmpty(stateName))
                return;

            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                int hash = Animator.StringToHash(animator.GetLayerName(layer) + "." + stateName);

                if (animator.HasState(layer, hash))
                {
                    animator.CrossFadeInFixedTime(hash, 0.2f, layer);
                    return;
                }
            }
        }
        #endregion

        #region Handle Weapon's Damage Collider
        public void LoadLeftWeaponDamageCollider()
        {
            leftHandDamageCollider = leftHandSlot.currentWeaponModel == null ? null : leftHandSlot.currentWeaponModel.GetComponentInChildren<DamageCollider>();
            if (leftHandDamageCollider != null && playerInventory.leftWeapon != null)
                leftHandDamageCollider.CurrentWeaponDamage = playerInventory.leftWeapon.baseDamage;
        }

        public void LoadRightWeaponDamageCollider()
        {
            rightHandDamageCollider = rightHandSlot.currentWeaponModel == null ? null : rightHandSlot.currentWeaponModel.GetComponentInChildren<DamageCollider>();
            if (rightHandDamageCollider != null && playerInventory.rightWeapon != null)
                rightHandDamageCollider.CurrentWeaponDamage = playerInventory.rightWeapon.baseDamage;
        }

        public void OpenDamageCollider(AnimationEvent evt)
        {
            if (!playerAttacker.OwnsAttackEvent(evt)) return;
            if (animator.GetBool("isUsingRightHand"))
                rightHandDamageCollider?.EnableDamageCollider();

            else if (animator.GetBool("isUsingLeftHand"))
                leftHandDamageCollider?.EnableDamageCollider();

            playerAttacker.OnHitWindowOpened();
        }

        public void CloseDamageCollider(AnimationEvent evt)
        {
            if (!playerAttacker.OwnsAttackEvent(evt)) return;
            CloseAllDamageColliders();

            playerAttacker.OnHitWindowClosed();
        }

        public void CloseAllDamageColliders()
        {
            if (rightHandDamageCollider != null)
                rightHandDamageCollider.DisableDamageCollider();

            if (leftHandDamageCollider != null)
                leftHandDamageCollider.DisableDamageCollider();
        }
        #endregion

        #region Legacy animation event compatibility
        // Imported/older clips still contain these events. The retired resource has
        // no gameplay effect; keep receivers to avoid missing-event errors.
        public void DrainStaminaLightAttack(AnimationEvent evt)
        {
        }

        public void DrainStaminaHeavyAttack(AnimationEvent evt)
        {
        }
        #endregion

    }
}
