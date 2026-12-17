using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerAttacker : MonoBehaviour
    {
        private PlayerAnimatorHandler playerAnimatorHandler;
        private PlayerManager playerManager;
        private PlayerStats playerStats;
        private PlayerInventory playerInventory;
        private InputManager inputManager;
        private PlayerWeaponSlotManager playerWeaponSlotManager;
        private PlayerLocomotion playerLocomotion;

        public string lastAttack;

        private bool flag_HeavyAttack_Right;
        private bool flag_HeavyAttack_Left;

        private LayerMask backStabLayer = 1 << 13;
        private LayerMask parryLayer = 1 << 14;

        [Header("Attack Responsiveness")]
        [Tooltip("Fraction of each attack clip skipped at the start, cutting dead wind-up (Path of Exile style). " +
                 "Must stay below the clip's first animation event - the current sword clips open their hitbox at ~23%")]
        [Range(0, 0.2f)] [SerializeField] private float _attackStartTrim = 0.15f;
        [Tooltip("Cross-fade into an attack. Lower = snappier, higher = smoother")]
        [SerializeField] private float _attackBlendIn = 0.07f;
        [Tooltip("Blend the dual finisher into the opposite-hand opener. Internal links use the regular entry.")]
        [SerializeField, Min(0f)] private float _dualRestartBlend = .20f;
        [Tooltip("Playback speed before the hitbox opens. Faster wind-up = more responsive, less telegraphed")]
        [SerializeField] private float _windupSpeed = 1.5f;
        [Tooltip("Playback speed while the hitbox is open. Kept at 1 so hits keep their weight")]
        [SerializeField] private float _activeSpeed = 1f;
        [Tooltip("Playback speed after the hitbox closes (follow-through)")]
        [SerializeField] private float _recoverySpeed = 1.5f;
        [Tooltip("Seconds into the recovery before stick movement can cancel it. Roll/jump can cancel as soon as the swing ends")]
        [Min(0)] [SerializeField] private float _moveCancelDelay = 0.08f;
        [Tooltip("Seconds into heavy recovery before input can cancel it; an authored exit may finish sooner")]
        [Min(0)] [SerializeField] private float _heavyMoveCancelDelay = 0.14f;
        [Tooltip("Maximum idle recovery after the hitbox closes; the rest of the clip tail blends away")]
        [Min(0)] [SerializeField] private float _recoveryDuration = 0.22f;
        [Min(0)] [SerializeField] private float _heavyRecoveryDuration = 0.3f;
        [Min(0.01f)] [SerializeField] private float _attackBlendOut = 0.1f;
        [Tooltip("Seconds an attack press is remembered while another action plays, so it fires as soon as possible")]
        [SerializeField] private float _attackBufferTime = 0.3f;

        private enum AttackPhase { None, Windup, Active, Recovery }
        private AttackPhase _phase;
        private bool _isHeavyAttack;
        private Animator _animator;
        private int _overrideLayerIndex;
        private int _attackStateHash;
        private int _attackStartFrame;
        private float _recoveryStartedAt;
        private float _bufferedAttackAt = float.NegativeInfinity;
        private bool _bufferedAttackIsLeft;
        private bool _bufferedAttackIsHeavy;
        private WeaponItem _bufferedWeapon;
        private WeaponItem _dualRight, _dualLeft;
        private bool _nextDualLeft;
        private bool _dualSwing;
        private bool _dualRestart;
        [Tooltip("Enable player-only motion overrides. Disable to use the base Humanoid clips.")]
        [SerializeField] private bool _usePlayerMotions = true;
        [Tooltip("Use the Blender presentation and backstep overrides. Combo motions come from PlayerCombos.")]
        [SerializeField] private bool _useArcMotion = true;
        private PlayerComboLibrary _combos;
        private PlayerComboLibrary.Route _route;
        private int _comboStep;
        private readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
        private readonly Dictionary<AnimationClip, float> _firstEvents = new Dictionary<AnimationClip, float>();
        public bool AttackControlsMovement => IsAttacking;
        // During a light opener, Empty still contributes the outgoing stride. Keep
        // its pose until covered, but do not let its root delta move the player.
        // Attack-to-attack transitions have no locomotion contribution.
        public bool PreserveEntryPose => _phase == AttackPhase.Windup && !_isHeavyAttack &&
            _comboWeapon && !_comboWeapon.isTwoHand && !_comboWeapon.isUnarmed && !_comboWeapon.isShield &&
            (Time.frameCount == _attackStartFrame || _animator.IsInTransition(_overrideLayerIndex)) &&
            _animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex).IsName("Override.Empty");

        public bool IsLocomotionHandoff => PreserveEntryPose || (Time.frameCount == _attackStartFrame &&
            _animator.IsInTransition(_overrideLayerIndex) &&
            _animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex).IsName("Override.Empty"));
        public bool IsDualRestartBlend => _dualRestart && _phase == AttackPhase.Windup &&
            _animator.IsInTransition(_overrideLayerIndex);
        private WeaponItem _comboWeapon;
        private bool _comboIsLeft;
        private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");

        // Cover the request frame before the Animator evaluates the cross-fade.
        // Afterwards the destination state owns movement, including interruptions.
        public bool IsAttacking => _phase != AttackPhase.None && isActiveAndEnabled &&
            _animator.enabled && !playerStats.isDead && _animator.GetBool("isInteracting") &&
            (Time.frameCount == _attackStartFrame || IsAttackStateCurrent());

        // Roll/jump may cut the attack short once the swing has finished
        public bool CanDodgeCancel => _phase == AttackPhase.Recovery && IsAttackStateCurrent();

        // Stick movement may cut the attack short a little later, so the follow-through still reads
        private float MoveCancelDelay => Mathf.Max(0f, _isHeavyAttack ? _heavyMoveCancelDelay : _moveCancelDelay);
        // A buffered follow-up takes precedence over the held stick between hit close
        // and the link marker. Explicit dodge cancellation remains available.
        public bool CanMoveCancel => CanDodgeCancel && !(_dualSwing && HasBufferedAttack) &&
            Time.time - _recoveryStartedAt >= MoveCancelDelay;
        public float RecoveryBlendOut => Mathf.Max(0.01f, _attackBlendOut);

        public bool HasBufferedAttack => Time.time - _bufferedAttackAt <= _attackBufferTime;

        private bool CanChain(WeaponItem weapon, bool isLeft, bool held = false)
        {
            return !_dualSwing && !_isHeavyAttack && CanDodgeCancel && _animator.GetBool("canDoCombo") &&
                weapon == _comboWeapon && isLeft == _comboIsLeft && (!held || isLeft || _route.ChainHeld) &&
                _route.Next(_comboStep) >= 0;
        }

        public void ClearBufferedAttack()
        {
            _bufferedAttackAt = float.NegativeInfinity;
        }

        private void Awake()
        {
            playerAnimatorHandler = GetComponent<PlayerAnimatorHandler>();
            playerManager = GetComponentInParent<PlayerManager>();
            playerStats = GetComponentInParent<PlayerStats>();
            playerInventory = GetComponentInParent<PlayerInventory>();
            inputManager = GetComponentInParent<InputManager>();
            playerWeaponSlotManager = GetComponent<PlayerWeaponSlotManager>();
            playerLocomotion = GetComponentInParent<PlayerLocomotion>();
            _animator = GetComponent<Animator>();
            if (_usePlayerMotions)
            {
                var map = _useArcMotion ? Resources.Load<AnimatorOverrideController>("ArcMotion") : null;
                if (!map || map.runtimeAnimatorController != _animator.runtimeAnimatorController)
                    map = Resources.Load<AnimatorOverrideController>("DualSwingMotion");
                if (map && map.runtimeAnimatorController == _animator.runtimeAnimatorController)
                {
                    _animator.runtimeAnimatorController = map;
                }
            }
            _overrideLayerIndex = _animator.GetLayerIndex("Override");
            _combos = Resources.Load<PlayerComboLibrary>("PlayerCombos");
            CacheAttackClips();
        }

        // Resolve by original key, not by array position or replacement name.
        public void CacheAttackClips()
        {
            _clips.Clear();
            _firstEvents.Clear();
            var controller = _animator.runtimeAnimatorController;
            if (controller is AnimatorOverrideController overrides)
            {
                var entries = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrides.overridesCount);
                overrides.GetOverrides(entries);
                foreach (var entry in entries)
                    if (entry.Key) _clips[entry.Key.name] = entry.Value ? entry.Value : entry.Key;
            }
            else if (controller)
            {
                foreach (var clip in controller.animationClips)
                    if (clip) _clips[clip.name] = clip;
            }
        }

        public void TickAttackState()
        {
            RefreshDualPair();
            TrackAttack();
        }

        private void RefreshDualPair()
        {
            bool dual = playerInventory.IsDualWielding;
            WeaponItem right = dual ? playerInventory.rightWeapon : null;
            WeaponItem left = dual ? playerInventory.leftWeapon : null;
            if (_dualRight == right && _dualLeft == left) return;
            _dualRight = right;
            _dualLeft = left;
            _nextDualLeft = false;
            _comboStep = 0;
            ClearBufferedAttack();
        }

        public void QueueDualAttack()
        {
            RefreshDualPair();
            if (_dualRight != null && !playerStats.isDead && !playerManager.isAirborne)
                BufferAttack(_nextDualLeft, false);
        }

        #region Attack Pacing
        // Starts an attack trimmed and sped up, and turns the player toward the crosshair
        private void PlayAttack(string stateName, WeaponItem weapon, bool isLeft,
            PlayerComboLibrary.Route route, int step, bool isHeavy = false)
        {
            if (string.IsNullOrEmpty(stateName) || !weapon || !_animator.isActiveAndEnabled || !isActiveAndEnabled ||
                playerStats.isDead || playerManager.isAirborne)
                return;
            int layer = _overrideLayerIndex;
            int stateHash = Animator.StringToHash("Override." + stateName);
            if (layer < 0 || !_animator.HasState(layer, stateHash))
                return;
            if (!playerLocomotion.TryStandForAction())
            {
                ClearBufferedAttack();
                return;
            }

            float chargedStart = playerAnimatorHandler.PrepareChargeRelease(weapon, stateName, _attackBlendIn);
            bool dualRestart = _dualSwing && step == 0 && CanDodgeCancel && playerInventory.IsDualWielding;
            EndAttack();
            _bufferedAttackAt = float.NegativeInfinity;
            _dualSwing = playerInventory.IsDualWielding;
            _dualRestart = dualRestart;
            playerLocomotion.EnterStrafeMode();
            playerLocomotion.StopForAttack();
            // This blend duration is seconds, independent of the outgoing clip length.
            _animator.SetBool("isInteracting", true);
            SetBlockingHand(BlockingHand.None);
            _animator.SetBool("canRotate", true);
            _animator.SetBool("canDoCombo", false);
            _animator.SetBool("isUsingLeftHand", isLeft);
            _animator.SetBool("isUsingRightHand", !isLeft);
            playerManager.isInteracting = true;
            playerManager.canDoCombo = false;
            playerManager.isUsingLeftHand = isLeft;
            playerManager.isUsingRightHand = !isLeft;
            playerWeaponSlotManager.attackingWeapon = weapon;
            _comboWeapon = weapon;
            _comboIsLeft = isLeft;
            // Trim only dead wind-up, leaving every event after the pose has blended in.
            float trimSeconds = 0f;
            float windupSpeed = Mathf.Max(.1f, _windupSpeed);
            float entry = _attackBlendIn;
            if (dualRestart) entry = Mathf.Max(entry, _dualRestartBlend);
            if (_clips.TryGetValue(stateName, out var clip) && clip)
            {
                if (!_firstEvents.TryGetValue(clip, out float firstEvent))
                {
                    firstEvent = clip.length;
                    foreach (AnimationEvent evt in clip.events)
                        firstEvent = Mathf.Min(firstEvent, evt.time);
                    _firstEvents.Add(clip, firstEvent);
                }
                trimSeconds = AttackAnimationRules.TrimStartSeconds(_attackStartTrim, clip.length,
                    firstEvent, clip.frameRate, entry, windupSpeed);
                trimSeconds = AttackAnimationRules.ClampStartSeconds(Mathf.Max(trimSeconds, chargedStart),
                    firstEvent, clip.frameRate, entry, windupSpeed);
            }
            _animator.SetFloat(AttackSpeed, windupSpeed);
            // Unity interprets fixedTimeOffset on the SPEED-SCALED state clock.
            // Convert source-clip seconds back to state seconds or 1.5x wind-up
            // multiplies the trim too, skipping early hit events on short attacks.
            _animator.CrossFadeInFixedTime(stateHash, entry, layer, trimSeconds / windupSpeed);
            lastAttack = stateName;
            _route = route;
            _comboStep = step;
            if (_dualSwing)
            {
                _nextDualLeft = !isLeft;
            }

            _phase = AttackPhase.Windup;
            _isHeavyAttack = isHeavy;
            _attackStateHash = stateHash;
            _attackStartFrame = Time.frameCount;
        }

        private bool IsAttackStateCurrent()
        {
            int layer = _overrideLayerIndex;
            if (layer < 0 || !_animator.enabled || playerStats.isDead) return false;
            // When blending OUT, the destination owns gameplay immediately.
            AnimatorStateInfo state = _animator.IsInTransition(layer)
                ? _animator.GetNextAnimatorStateInfo(layer)
                : _animator.GetCurrentAnimatorStateInfo(layer);
            return state.fullPathHash == _attackStateHash && _animator.GetBool("isInteracting");
        }

        public bool OwnsAttackEvent(AnimationEvent evt)
        {
            return _phase != AttackPhase.None && IsAttackStateCurrent() &&
                evt.animatorStateInfo.fullPathHash == _attackStateHash;
        }

        // Called by the OpenDamageCollider animation event
        public void OnHitWindowOpened()
        {
            if (_phase == AttackPhase.None)
                return;

            _phase = AttackPhase.Active;
            _animator.SetFloat(AttackSpeed, Mathf.Max(0.1f, _activeSpeed));
        }

        // Called by the CloseDamageCollider animation event
        public void OnHitWindowClosed()
        {
            if (_phase == AttackPhase.None)
                return;

            _phase = AttackPhase.Recovery;
            _recoveryStartedAt = Time.time;
            _animator.SetFloat(AttackSpeed, Mathf.Max(0.1f, _recoverySpeed));
        }

        public void EndAttack()
        {
            if (_phase == AttackPhase.None) return;

            _phase = AttackPhase.None;
            _dualSwing = false;
            _dualRestart = false;
            _animator.SetFloat(AttackSpeed, 1f);
            _animator.SetBool("canDoCombo", false);
            _animator.SetBool("isUsingRightHand", false);
            _animator.SetBool("isUsingLeftHand", false);
            playerManager.canDoCombo = false;
            playerManager.isUsingRightHand = playerManager.isUsingLeftHand = false;

            // An attack interrupted mid-swing (e.g. by a hit) never reaches its CloseDamageCollider event
            playerWeaponSlotManager.CloseAllDamageColliders();
        }

        // Restores normal speed once the attack finishes or something else replaces it
        private void TrackAttack()
        {
            if (_phase == AttackPhase.None)
                return;

            // The animator picks up the CrossFade on its next update
            if (Time.frameCount <= _attackStartFrame + 1)
                return;

            if (!IsAttackStateCurrent())
            {
                EndAttack();
                return;
            }

            // Keep the hit window intact, then discard the idle recovery tail.
            // A buffered combo gets first refusal via HandleBufferedAttack.
            float recovery = Mathf.Max(MoveCancelDelay,
                _isHeavyAttack ? _heavyRecoveryDuration : _recoveryDuration);
            if (CanDodgeCancel && !HasBufferedAttack && Time.time - _recoveryStartedAt >= recovery)
            {
                playerAnimatorHandler.PlayTargetAnimation("Empty", false, true, RecoveryBlendOut);
            }
        }

        private void OnDisable()
        {
            _bufferedAttackAt = float.NegativeInfinity;
            EndAttack();
        }

        private WeaponItem EquippedAttackWeapon(bool isLeft)
        {
            return (isLeft ? playerInventory.leftWeapon : playerInventory.rightWeapon) ?? playerInventory.unarmedWeapon;
        }

        private void BufferAttack(bool isLeft, bool isHeavy)
        {
            _bufferedAttackAt = Time.time;
            _bufferedAttackIsLeft = isLeft;
            _bufferedAttackIsHeavy = isHeavy;
            _bufferedWeapon = EquippedAttackWeapon(isLeft);
        }

        // Fires an attack pressed during another action as soon as it can come out (combo window or free)
        public void HandleBufferedAttack()
        {
            RefreshDualPair();
            if (!HasBufferedAttack) return;
            if (_dualRight != null)
            {
                // Only cross hands once the previous hit window is closed. Other
                // actions retain their normal lock and the buffer still expires.
                if (playerStats.isDead || playerManager.isAirborne) { ClearBufferedAttack(); return; }
                if (_animator.GetBool("isInteracting") && !(_dualSwing && CanDodgeCancel && _animator.GetBool("canDoCombo"))) return;
                ClearBufferedAttack();
                HandleLightAttack(_bufferedWeapon, _bufferedAttackIsLeft);
                return;
            }
            WeaponItem equipped = EquippedAttackWeapon(_bufferedAttackIsLeft);
            bool selectedLeft = CombatInputRules.ResolveAttackHand(playerInventory.GetHandEquipment(playerInventory.rightWeapon),
                playerInventory.GetHandEquipment(playerInventory.leftWeapon)) == AttackHand.Left;
            if (playerStats.isDead || equipped == null || equipped != _bufferedWeapon || selectedLeft != _bufferedAttackIsLeft)
            {
                _bufferedAttackAt = float.NegativeInfinity;
                return;
            }
            if (playerManager.isAirborne)
                return;

            if (_animator.GetBool("isInteracting") && !CanChain(equipped, _bufferedAttackIsLeft, _bufferedAttackIsHeavy))
                return;

            _bufferedAttackAt = float.NegativeInfinity;

            if (_bufferedAttackIsLeft)
                PerformLBMeleeAction(_bufferedAttackIsHeavy);

            else
                PerformRBMeleeAction(_bufferedAttackIsHeavy);
        }
        #endregion

        public void HandleWeaponCombo(WeaponItem weapon, bool isLeftAttack = false)
        {
            if (!inputManager.flag_Combo || playerInventory.IsDualWielding || !CanChain(weapon, isLeftAttack)) return;
            int next = _route.Next(_comboStep);
            PlayAttack(_route.State(next), weapon, isLeftAttack, _route, next);
        }

        public void HandleLightAttack(WeaponItem weapon, bool isLeftAttack = false)
        {
            if (!weapon) return;
            if (playerInventory.IsDualWielding)
            {
                RefreshDualPair();
                if (isLeftAttack != _nextDualLeft || weapon != EquippedAttackWeapon(isLeftAttack)) return;
                // A row is one beat, not two swings. Hand parity outlives the combo.
                int step = _dualSwing && CanDodgeCancel && _animator.GetBool("canDoCombo")
                    ? (_comboStep + 1) % PlayerComboLibrary.DualPairCount(_combos) : 0;
                string state = PlayerComboLibrary.DualState(_combos, step, isLeftAttack);
                PlayAttack(state, weapon, isLeftAttack, default, step);
                return;
            }

            var route = new PlayerComboLibrary.Route(_combos, weapon, isLeftAttack);
            PlayAttack(route.State(0), weapon, isLeftAttack, route, 0);
        }

        private void PlayAttack(string stateName, WeaponItem weapon, bool isLeft, bool isHeavy) =>
            PlayAttack(stateName, weapon, isLeft, default, 0, isHeavy);

        public void HandleHeavyAttack(WeaponItem weapon)
        {
            if (!weapon || playerInventory.IsDualWielding) return;

            if (weapon.isTwoHand)
            {
                PlayAttack(weapon.TH_Heavy_Attack_01, weapon, false, true);
            }

            else
            {
                PlayAttack(weapon.OH_Heavy_Attack_01, weapon, false, true);
            }
        }

        #region Input Actions
        public void HandleRBAction(float _holdDuration = 0)
        {
            WeaponItem weapon = EquippedAttackWeapon(false);
            if (weapon == null) return;
            if (weapon.isMeleeWeapon || weapon.isShield)
            {
                // perform a light attack if the timer ends between 0 and the decimal
                if (_holdDuration > 0 && _holdDuration < weapon.heavyAttackHoldTime)
                {
                    flag_HeavyAttack_Right = false;
                    PerformRBMeleeAction(flag_HeavyAttack_Right);
                    inputManager.timer_RB_Input = 0;
                }

                // perform a heavy attack if the timer is greater than the decimal
                else if (_holdDuration >= weapon.heavyAttackHoldTime)
                {
                    flag_HeavyAttack_Right = !weapon.isShield;
                    PerformRBMeleeAction(flag_HeavyAttack_Right);
                    flag_HeavyAttack_Right = false;
                    inputManager.timer_RB_Input = 0;
                }
            }

            if (weapon.isSpellCaster || weapon.isFaithCaster || weapon.isPyroCaster)
            {
                PerformRBMagicAction(weapon);
            }
        }

        public void HandleLBAction(float _holdDuration = 0)
        {
            WeaponItem weapon = EquippedAttackWeapon(true);
            if (weapon == null) return;
            if (weapon.isMeleeWeapon || weapon.isShield)
            {
                // perform a light attack if the timer ends between 0 and the decimal
                if (_holdDuration > 0 && _holdDuration < weapon.heavyAttackHoldTime)
                {
                    flag_HeavyAttack_Left = false;
                    PerformLBMeleeAction(flag_HeavyAttack_Left);
                    inputManager.timer_LB_Input = 0;
                }

                // perform a heavy attack if the timer is greater than the decimal
                else if (_holdDuration >= weapon.heavyAttackHoldTime)
                {
                    flag_HeavyAttack_Left = true;
                    PerformLBMeleeAction(flag_HeavyAttack_Left);
                    flag_HeavyAttack_Left = false;
                    inputManager.timer_LB_Input = 0;
                }
            }

            if (weapon.isSpellCaster || weapon.isFaithCaster || weapon.isPyroCaster)
            {
                PerformRBMagicAction(weapon);
            }
        }

        public void HandleWeaponSpecialLeft(WeaponItem weapon)
        {
            if (playerInventory.leftWeapon.isShield)
            {
                // Perform shield weapon special
                PerformWeaponSpecialLeft(playerInventory.leftWeapon.isTwoHand);
            }
        }

        public void HandleWeaponSpecialRight(WeaponItem weapon)
        {
            if (playerInventory.rightWeapon.isShield)
            {
                // Perform shield weapon special
                PerformWeaponSpecialRight();
            }
        }
        #endregion

        #region Attack Actions
        private void PerformRBMeleeAction(bool _isHeavyAttack)
        {
            if (playerStats.isDead || playerManager.isAirborne) return;
            WeaponItem weapon = EquippedAttackWeapon(false);
            if (weapon == null) return;
            if (CanChain(weapon, false, _isHeavyAttack))
            {
                inputManager.flag_Combo = true;
                HandleWeaponCombo(weapon, false);
                inputManager.flag_Combo = false;
            }

            else
            {
                // Busy (mid-swing, rolling, landing...) - remember the press instead of dropping it
                if (_animator.GetBool("isInteracting"))
                {
                    BufferAttack(false, _isHeavyAttack);
                    return;
                }

                if (_isHeavyAttack && !string.IsNullOrEmpty(weapon.isTwoHand ? weapon.TH_Heavy_Attack_01 : weapon.OH_Heavy_Attack_01))
                    HandleHeavyAttack(weapon);

                else
                    HandleLightAttack(weapon);
            }
        }

        private void PerformRBMagicAction(WeaponItem _weapon)
        {
            // Don't allow to spam
            if (playerStats.isDead || _animator.GetBool("isInteracting"))
                return;

            // Check weapon type
            if (_weapon.isFaithCaster)
            {
                // Check if player has active spell and if it is a right weapon type
                if (playerInventory.currentSpell != null && playerInventory.currentSpell.isFaithSpell)
                {
                    // Check if the player has enough mana for the spell cost
                    if (playerStats.mana_Current >= playerInventory.currentSpell.manaCost)
                    {
                        // Cast the spell
                        playerLocomotion.EnterStrafeMode();
                        playerInventory.currentSpell.AttemptoCastSpell(playerAnimatorHandler, playerStats);
                    }

                    else
                    {
                        playerAnimatorHandler.PlayTargetAnimation("Shrug", true);
                    }
                }
            }
        }

        private void PerformLBMeleeAction(bool _isHeavyAttack)
        {
            if (playerStats.isDead || playerManager.isAirborne) return;
            WeaponItem weapon = EquippedAttackWeapon(true);
            if (weapon == null) return;
            if (CanChain(weapon, true))
            {
                inputManager.flag_Combo = true;
                HandleWeaponCombo(weapon, true);
                inputManager.flag_Combo = false;
            }

            else
            {
                // Busy (mid-swing, rolling, landing...) - remember the press instead of dropping it
                if (_animator.GetBool("isInteracting"))
                {
                    BufferAttack(true, _isHeavyAttack);
                    return;
                }

                // No left-hand heavy clip exists yet; a held input must not silently do nothing.
                HandleLightAttack(weapon, true);
            }
        }

        private void PerformWeaponSpecialLeft(bool isTwoHand)
        {
            if (playerStats.isDead || _animator.GetBool("isInteracting"))
                return;

            if (isTwoHand)
            {
                // if we are two handing, perform weapon art for right weapon
            }

            else
            {
                // else perform weapon art for left handed weapon
                playerAnimatorHandler.PlayTargetAnimation(playerInventory.leftWeapon.weapon_art, true);
            }
        }

        private void PerformWeaponSpecialRight(/*no need to check for 2H here*/)
        {
            if (playerStats.isDead || _animator.GetBool("isInteracting"))
                return;

            // no need to check for 2H here

            // else perform weapon art for left handed weapon
            playerAnimatorHandler.PlayTargetAnimation(playerInventory.rightWeapon.weapon_art, true);
        }

        private void SuccessfullyCastSpell(AnimationEvent evt)
        {
            if (!playerAnimatorHandler.OwnsOverrideEvent(evt) || playerInventory.currentSpell == null) return;
            playerInventory.currentSpell.SuccessfullyCastSpell(playerAnimatorHandler, playerStats);
        }
        #endregion

        #region Defence Actions
        public bool TryParryFromGuard()
        {
            if (playerStats.isDead || playerManager.isAirborne ||
                !playerManager.isBlocking || _animator.GetBool("isInteracting")) return false;

            // Use the equipped hand, not the item's historical main/off-hand label.
            // Both-hand guards use the main hand; a sole off-hand guard uses the left.
            bool left = playerManager.isBlockingLeftHand && !playerManager.isBlockingRightHand && !playerManager.isBlockingTwoHand;
            string state = left ? "Parry_Parry_Left" : "Parry_Parry_Right";
            if (playerInventory.HasSpear) state = "SP_Parry";
            if (_overrideLayerIndex < 0 || !_animator.HasState(_overrideLayerIndex, Animator.StringToHash("Override." + state)))
                return false;
            if (!playerLocomotion.TryStandForAction()) return false;

            ClearBufferedAttack();
            playerWeaponSlotManager.CloseAllDamageColliders();
            playerLocomotion.EnterStrafeMode();
            playerLocomotion.StopForAttack();
            playerAnimatorHandler.PlayTargetAnimation(state, true, false, 0.08f);
            return true;
        }

        public void SetBlockingHand(BlockingHand hand)
        {
            if (playerStats.isDead || playerManager.isAirborne || _animator.GetBool("isInteracting"))
                hand = BlockingHand.None;

            bool right = hand == BlockingHand.Right || hand == BlockingHand.Both;
            bool left = hand == BlockingHand.Left || hand == BlockingHand.Both;
            bool twoHanded = hand == BlockingHand.TwoHanded;
            playerManager.isBlockingRightHand = right;
            playerManager.isBlockingLeftHand = left;
            playerManager.isBlockingTwoHand = twoHanded;
            playerManager.isBlocking = right || left || twoHanded;
            _animator.SetBool("isBlockingRightHand", right);
            _animator.SetBool("isBlockingLeftHand", left);
            _animator.SetBool("isBlockingTwoHand", twoHanded);
            playerAnimatorHandler.SetGuardPose(hand,
                playerInventory.rightWeapon != null && playerInventory.rightWeapon.isShield,
                playerInventory.leftWeapon != null && playerInventory.leftWeapon.isShield);
        }
        #endregion

        public void AttemptBackStabOrParry()
        {
            if (playerStats.isDead || playerManager.isAirborne || _animator.GetBool("isInteracting")) return;
            if (!playerLocomotion.TryStandForAction()) return;

            RaycastHit hit;

            if (Physics.Raycast(inputManager.criticalAttackRayCastStartPoint.position, transform.TransformDirection(Vector3.forward), out hit, 0.5f, backStabLayer))
            {
                EnemyManager enemyManager = hit.transform.gameObject.GetComponentInParent<EnemyManager>();
                DamageCollider rightWeapon = playerWeaponSlotManager.rightHandDamageCollider;

                if (enemyManager != null)
                {
                    // check for team id (avoid friendly fire)

                    // pull the character into a transform behind the enemy so the animation looks better
                    playerManager.transform.position = enemyManager.backStabCollider.critialDamageStandPosition.position;

                    // rotate towards the transform
                    #region Rotate towards the target transform
                    Vector3 rotationDirection = playerManager.transform.root.eulerAngles;
                    rotationDirection = hit.transform.position - playerManager.transform.position;
                    rotationDirection.y = 0;
                    rotationDirection.Normalize();
                    Quaternion tr = Quaternion.LookRotation(rotationDirection);
                    Quaternion targetRotation = Quaternion.Slerp(playerManager.transform.rotation, tr, 500 * Time.deltaTime);
                    playerManager.transform.rotation = targetRotation;
                    #endregion

                    // Handle Critical Damage
                    int criticalDamage = playerInventory.rightWeapon.criticalDamageMultiplier * rightWeapon.CurrentWeaponDamage;
                    enemyManager.pendingCriticalDamage = criticalDamage;

                    // play the animation
                    playerAnimatorHandler.PlayTargetAnimation("Backstab_Stab", true);

                    // make the enemy play an animation
                    enemyManager.GetComponentInChildren<EnemyAnimatorHandler>().PlayTargetAnimation("Backstab_Stabbed", true);

                    // do damage
                }
            }

            else if (Physics.Raycast(inputManager.criticalAttackRayCastStartPoint.position, transform.TransformDirection(Vector3.forward), out hit, 0.7f, parryLayer))
            {
                EnemyManager enemyManager = hit.transform.gameObject.GetComponentInParent<EnemyManager>();
                DamageCollider rightWeapon = playerWeaponSlotManager.rightHandDamageCollider;

                if (enemyManager != null && enemyManager.canBeRiposted)
                {
                    // check for team id (avoid friendly fire)

                    // pull the character into a transform in front of the enemy so the animation looks better
                    playerManager.transform.position = enemyManager.parryCollider.critialDamageStandPosition.position;

                    // rotate towards the transform
                    #region Rotate towards the target transform
                    Vector3 rotationDirection = playerManager.transform.root.eulerAngles;
                    rotationDirection = hit.transform.position - playerManager.transform.position;
                    rotationDirection.y = 0;
                    rotationDirection.Normalize();
                    Quaternion tr = Quaternion.LookRotation(rotationDirection);
                    Quaternion targetRotation = Quaternion.Slerp(playerManager.transform.rotation, tr, 500 * Time.deltaTime);
                    playerManager.transform.rotation = targetRotation;
                    #endregion

                    // Handle Critical Damage
                    int criticalDamage = playerInventory.rightWeapon.criticalDamageMultiplier * rightWeapon.CurrentWeaponDamage;
                    enemyManager.pendingCriticalDamage = criticalDamage;

                    // play the animation
                    playerAnimatorHandler.PlayTargetAnimation("Parry_Stab", true);

                    // make the enemy play an animation
                    enemyManager.GetComponentInChildren<EnemyAnimatorHandler>().PlayTargetAnimation("Parry_Stabbed", true);

                    // do damage
                }
            }
        }
    }
}
