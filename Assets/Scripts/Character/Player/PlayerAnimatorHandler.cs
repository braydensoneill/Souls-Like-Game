using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerAnimatorHandler : CharacterAnimatorHandler
    {
        private PlayerManager playerManager;
        private PlayerStats playerStats;
        private PlayerInventory playerInventory;
        private InputManager inputManager;
        private PlayerLocomotion playerLocomotion;
        private RagdollController ragdollController;

        private int vertical;
        private int horizontal;
        private PlayerAttacker playerAttacker;

        [Header("Locomotion Blending")]
        [Min(0)] [SerializeField] private float _locomotionDampTime = 0.08f;
        [Min(0.01f)] [SerializeField] private float _crouchBlendTime = 0.18f;
        private int _crouchLayer = -1;
        private int _crouchUpperLayer = -1;
        private static readonly int CrouchStride = Animator.StringToHash("CrouchStride");
        private static readonly int CrouchAmount = Animator.StringToHash("CrouchAmount");
        private const float CrouchStopGrace = 0.05f;
        private float _crouchStopRemaining;
        private static readonly int CrouchHorizontal = Animator.StringToHash("CrouchHorizontal");
        private static readonly int CrouchVertical = Animator.StringToHash("CrouchVertical");
        private static readonly int CrouchPlaybackSpeed = Animator.StringToHash("CrouchPlaybackSpeed");

        [Header("Crouch Gait")]
        [Tooltip("Planted-foot speed of the forward/backward crouch walk at normal playback (m/s)")]
        [Min(0.1f)] [SerializeField] private float _crouchWalkAnimSpeed = 1.24f;
        [Tooltip("Planted-foot speed of the crouch strafes at normal playback (m/s)")]
        [Min(0.1f)] [SerializeField] private float _crouchStrafeAnimSpeed = 1.0f;
        [Tooltip("Extra degrees past a diagonal before switching gait, so diagonals don't flicker")]
        [Range(0, 30)] [SerializeField] private float _crouchGaitHysteresis = 10f;
        [Tooltip("Time for the legs to turn toward a new travel direction")]
        [Min(0.01f)] [SerializeField] private float _crouchTwistBlendTime = 0.12f;
        private int _crouchGait = CrouchGaitRules.None;
        private Vector2 _presentedGait;
        private float _crouchTwist;
        private Transform _hipsBone, _spineBone;
        private Transform _leftUpperArm, _leftForearm, _leftHand;
        private int _relaxedLayer = -1;
        private static readonly int TravelGait = Animator.StringToHash("TravelGait");
        private const float SheathedElbowBend = 9f;

        [Header("Heavy Charge Presentation")]
        [Min(0.01f)] [SerializeField] private float _chargeBlendTime = 0.07f;
        private int _chargeLayer = -1;
        private float _chargeClipLength;
        private WeaponItem _chargeWeapon;
        private bool _chargeHeld;
        private float _chargeHeldSeconds;
        private float _chargeSourceTime;
        private float _chargeReleaseUntil;
        private static readonly int ChargePoseTime = Animator.StringToHash("ChargePoseTime");
        private static readonly int ChargeGaitWeight = Animator.StringToHash("ChargeGaitWeight");

        [Header("Guard Presentation")]
        [Min(0.01f)] [SerializeField] private float _guardBlendTime = 0.1f;
        [Range(-90f, 90f)] [SerializeField] private float _guardWeaponAngle = 45f;
        // The mirrored clip uses a different hand mount. Align the blade face to each support palm.
        // Y rolls the face; X/Z tilt the length toward the opposite palm.
        [SerializeField] private Vector3 _supportedGuardRotation = new Vector3(-13f, 86f, 4.5f);
        [SerializeField] private Vector3 _mirroredSupportedGuardRotation = new Vector3(-5f, 65f, 3f);
        private int _guardRightLayer = -1, _guardLeftLayer = -1, _guardTwoHandLayer = -1;
        private int _guardRightHash, _guardLeftHash;
        private BlockingHand _guardHand;
        private BlockingHand _shieldHand;
        public bool IsShieldGuard => _shieldHand != BlockingHand.None;
        private bool _mirroredGuard;
        private float _supportedGripWeight;
        private int _gripReactionFrame = -2;

        [Header("Shield Guard Placement")]
        [Tooltip("Shield centre height above the body centre. Follows crouching and gait bob. " +
            "The default puts the rim at eye level so the player looks over it")]
        [SerializeField] private float _shieldGuardHeight = 0.22f;
        [Tooltip("How far in front of the body centre the shield is held")]
        [SerializeField] private float _shieldGuardReach = 0.40f;
        [Tooltip("Sideways offset toward the shield hand for a single shield")]
        [SerializeField] private float _shieldGuardSideOffset = 0.06f;
        [Tooltip("Sideways offset per shield when guarding with two shields, so they sit side by side")]
        [SerializeField] private float _dualShieldSideOffset = 0.25f;
        [Tooltip("Degrees the top of the shield leans back toward the player")]
        [Range(0, 30)] [SerializeField] private float _shieldGuardBackTilt = 6f;
        private static readonly int LeftShieldGuard = Animator.StringToHash("Guard Left.Shield");
        private static readonly int RightShieldGuard = Animator.StringToHash("Guard Right.Shield");
        private PlayerWeaponSlotManager _weaponSlots;

        [Header("Airborne Pose")]
        [Tooltip("Normalized time in the Jump clip shown while rising fast")]
        [Range(0, 1)] [SerializeField] private float _airPoseRising = 0.15f;
        [Tooltip("Normalized time in the Jump clip shown at the top of the arc")]
        [Range(0, 1)] [SerializeField] private float _airPoseApex = 0.36f;
        [Tooltip("Normalized time in the Jump clip shown while dropping / reaching for the ground")]
        [Range(0, 1)] [SerializeField] private float _airPoseFalling = 0.70f;
        [Tooltip("Upward speed (m/s) at which the rising pose is fully reached")]
        [SerializeField] private float _airPoseRiseSpeed = 7f;
        [Tooltip("Downward speed (m/s) at which the falling pose is fully reached")]
        [SerializeField] private float _airPoseFallSpeed = 8f;
        private bool _standingJump;
        private bool _runningJump;
        private bool _runningLanding;
        private float _standingLaunchSpeed;
        private float _standingPose;
        private float _standingPoseTarget;
        private bool _standingLanding;
        private float _standingLandingElapsed;
        private float _standingContactPose;
        [Header("Standing Jump Blending")]
        [Tooltip("Cosmetic landing follow-through; movement and actions remain available")]
        [Range(0.08f, 0.25f)] [SerializeField] private float _standingLandingBlend = 0.16f;
        private static readonly int StandingAirTime = Animator.StringToHash("StandingAirTime");
        [Header("Adaptive Jump Arms")]
        [Tooltip("Neutral-pose weight on short jumps. The default keeps 35% of the jump's authored arm swing " +
             "for a restrained lift and settle; higher values suppress more motion")]
        [Range(0, 1)] [SerializeField] private float _shortJumpArmReduction = 0.65f;
        [Tooltip("Time to smoothly react to a change in expected fall height/airtime")]
        [Min(0.01f)] [SerializeField] private float _jumpArmBlendTime = 0.06f;
        private int _jumpArmsLayer = -1;
        private int _jumpOverrideLayer = -1;
        private float _jumpArmTarget;
        private float _landingArmWeight;
        public bool IsStandingJump => _standingJump;
        private int _airTimeHash;
        private int _verticalVelocityHash;
        private int _airMirrorHash;
        private int _isLandingSoonHash;
        private int _jumpSpeedHash;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _leftToes, _rightToes;
        private Transform _leftToeTip, _rightToeTip;

        private bool _spearGuard, _spearCharge;
        private float _supportWeight;
        // Spine chain for the landing stumble.
        private readonly List<Transform> _stumbleBones = new List<Transform>();
        private readonly List<float> _stumbleBoneWeights = new List<float>();

        public void Initialise()
        {
            playerManager = GetComponentInParent<PlayerManager>();
            playerStats = GetComponentInParent<PlayerStats>();
            playerInventory = GetComponentInParent<PlayerInventory>();
            animator = GetComponent<Animator>();
            // OnAnimatorMove owns displacement. Do not toggle applyRootMotion per action:
            // changing it reinitializes the Animator and can disrupt blends.
            animator.applyRootMotion = true;
            inputManager = GetComponentInParent<InputManager>();
            playerLocomotion = GetComponentInParent<PlayerLocomotion>();
            playerAttacker = GetComponent<PlayerAttacker>();
            ragdollController = GetComponentInParent<RagdollController>();
            _weaponSlots = playerManager.GetComponentInChildren<PlayerWeaponSlotManager>();

            vertical = Animator.StringToHash("Vertical");
            horizontal = Animator.StringToHash("Horizontal");
            _airTimeHash = Animator.StringToHash("AirTime");
            _verticalVelocityHash = Animator.StringToHash("VerticalVelocity");
            _airMirrorHash = Animator.StringToHash("AirMirror");
            _isLandingSoonHash = Animator.StringToHash("isLandingSoon");
            _jumpSpeedHash = Animator.StringToHash("JumpSpeed");
            _jumpArmsLayer = animator.GetLayerIndex("Standing Jump Arms");
            _jumpOverrideLayer = animator.GetLayerIndex("Override");
            _chargeLayer = animator.GetLayerIndex("Heavy Charge");
            _crouchLayer = animator.GetLayerIndex("Crouch Locomotion");
            _relaxedLayer = animator.GetLayerIndex("Relaxed Locomotion");
            _crouchUpperLayer = animator.GetLayerIndex("Crouch Upper Body");
            _guardRightLayer = animator.GetLayerIndex("Guard Right");
            _guardLeftLayer = animator.GetLayerIndex("Guard Left");
            _guardTwoHandLayer = animator.GetLayerIndex("Guard Two-Handed");
            int legacyGuard = animator.GetLayerIndex("Upper Body");
            if (legacyGuard >= 0 && _guardRightLayer >= 0 && _guardLeftLayer >= 0)
                animator.SetLayerWeight(legacyGuard, 0f);
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip.name == ChargeAnimationRules.PreviewClipName) _chargeClipLength = clip.length;

            if (animator.isHuman)
            {
                _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                _leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                _rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
                _leftToeTip = _leftToes && _leftToes.childCount > 0 ? _leftToes.GetChild(0) : null;
                _rightToeTip = _rightToes && _rightToes.childCount > 0 ? _rightToes.GetChild(0) : null;
                _hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
                _spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                _leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            }

            if (animator.isHuman)
            {
                AddStumbleBone(HumanBodyBones.Spine, 0.4f);
                AddStumbleBone(HumanBodyBones.Chest, 0.35f);
                AddStumbleBone(HumanBodyBones.UpperChest, 0.25f);

                // Renormalise in case the rig is missing an optional bone (e.g. UpperChest)
                float _total = 0;
                foreach (float _w in _stumbleBoneWeights)
                    _total += _w;

                for (int i = 0; i < _stumbleBoneWeights.Count; i++)
                    _stumbleBoneWeights[i] /= _total;
            }
        }

        private void AddStumbleBone(HumanBodyBones bone, float weight)
        {
            Transform _bone = animator.GetBoneTransform(bone);

            if (_bone == null)
                return;

            _stumbleBones.Add(_bone);
            _stumbleBoneWeights.Add(weight);
        }

        private void OnDisable()
        {
            _supportWeight = 0f;
            if (playerManager != null) playerManager.isParrying = false;
            _standingJump = _standingLanding = false;
            if (animator != null) SetJumpArmWeight(0f);
            ClearAttackCharge();
            ClearGuardPresentation();
            if (animator != null && _crouchLayer >= 0) animator.SetLayerWeight(_crouchLayer, 0f);
            if (animator != null && _crouchUpperLayer >= 0) animator.SetLayerWeight(_crouchUpperLayer, 0f);
        }

        // Runs after the Animator has posed the skeleton, so the lean is layered on top of the Land animation
        private void LateUpdate()
        {
            if (animator != null && animator.enabled && animator.isHuman && playerManager != null)
            {
                ApplyCrouchTwist();
                GroundCrouchPose();
                ApplySheathedElbowBend();
                if (playerInventory.HasSpear) AlignSupportHand();
                else _supportWeight = 0f;
                if (playerInventory.IsDualWielding)
                {
                    PlaceCrossGuard(true);
                    PlaceCrossGuard(false);
                }
                else
                {
                    PlaceGuardShield(true);
                    PlaceGuardShield(false);
                }
            }

            if (_stumbleBones.Count == 0 || !animator.enabled)
                return;

            if (!playerLocomotion.GetStumblePose(out Vector3 _leanAxis, out float _lean, out Vector3 _swayAxis, out float _sway))
                return;

            for (int i = 0; i < _stumbleBones.Count; i++)
            {
                float _w = _stumbleBoneWeights[i];
                _stumbleBones[i].rotation =
                    Quaternion.AngleAxis(_lean * _w, _leanAxis) *
                    Quaternion.AngleAxis(_sway * _w, _swayAxis) *
                    _stumbleBones[i].rotation;
            }
        }

        // Retargeting changes arm length. Aim the prop toward the support hand
        // and close the remaining gap without moving the animated shoulders.
        private void AlignSupportHand()
        {
            float previousWeight = _supportWeight;
            _supportWeight = 0f;
            if (!_leftHand || !_weaponSlots || !_weaponSlots.leftHandSlot || playerStats.isDead || playerManager.isAirborne) return;
            var prop = _weaponSlots.rightHandDamageCollider;
            if (!prop || !prop.gameObject.activeInHierarchy) return;
            Transform palm = _weaponSlots.leftHandSlot.GetMount(false);
            Vector3 offset = palm.position - _leftHand.position;
            Vector3 axis = palm.position - prop.transform.position;
            if (axis.sqrMagnitude < .01f) return;
            // A distance-only release opens the grip at the peak of a flinch.
            // Release only for equipment reaches and unrelated full-body states.
            bool action = animator.GetBool("isInteracting");
            var state = animator.IsInTransition(_jumpOverrideLayer) ? animator.GetNextAnimatorStateInfo(_jumpOverrideLayer)
                : animator.GetCurrentAnimatorStateInfo(_jumpOverrideLayer);
            if (action && !playerAttacker.IsAttacking && !state.IsName("Override.SP_Flinch") && !state.IsName("Override.SP_Parry")) return;
            float targetWeight = action ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, .86f, axis.magnitude));
            _supportWeight = Mathf.MoveTowards(previousWeight, targetWeight, Time.deltaTime / .12f);
            float weight = Mathf.SmoothStep(0f, 1f, _supportWeight);
            if (weight <= .001f) return;
            Transform main = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Quaternion align = Quaternion.FromToRotation(prop.transform.up, axis);
            main.rotation = Quaternion.Slerp(Quaternion.identity, align, weight * .85f) * main.rotation;
            float spacing = Mathf.Clamp(axis.magnitude, .28f, .46f);
            Vector3 target = prop.transform.position + prop.transform.up * spacing - offset;
            BlendGuardArm(_leftUpperArm, _leftForearm, _leftHand, target,
                -playerManager.transform.right - Vector3.up, _leftHand.rotation, weight);
        }

        // The blended Humanoid pose can raise both feet even when each clip is grounded.
        // Shift the skeleton as a unit, leaving the swing leg and physics body alone.
        private void GroundCrouchPose()
        {
            if (_crouchLayer < 0 || !_hipsBone || !_leftFoot || !_rightFoot || !playerLocomotion ||
                !playerManager.isGrounded || playerManager.isAirborne || playerStats.isDead ||
                animator.GetBool("isInteracting")) return;
            float weight = animator.GetLayerWeight(_crouchLayer);
            if (weight <= .001f) return;

            float support = Mathf.Min(_leftFoot.position.y - animator.leftFeetBottomHeight,
                                      _rightFoot.position.y - animator.rightFeetBottomHeight);
            if (_leftToes) support = Mathf.Min(support, _leftToes.position.y);
            if (_rightToes) support = Mathf.Min(support, _rightToes.position.y);
            // At push-off the end of the toe can be several centimetres below its pivot.
            if (_leftToeTip) support = Mathf.Min(support, _leftToeTip.position.y);
            if (_rightToeTip) support = Mathf.Min(support, _rightToeTip.position.y);

            // The motor probes ahead. Don't follow a different stair before the body reaches it.
            float root = playerManager.transform.position.y;
            float floor = root + Mathf.Clamp(playerLocomotion.GroundHeight - root, -.025f, .025f);
            float correction = Mathf.Clamp(floor - support, -.18f, .055f);
            _hipsBone.position += Vector3.up * (correction * weight);
        }

        private void ApplySheathedElbowBend()
        {
            if (_relaxedLayer < 0 || !_leftUpperArm || !_leftForearm || !_leftHand ||
                playerStats.isDead || playerManager.isAirborne || playerManager.isBlocking || animator.GetBool("isInteracting")) return;

            // Follow the shared idle clip's contribution, fading out by the walk threshold.
            float weight = animator.GetLayerWeight(_relaxedLayer) * (1f - Mathf.Clamp01(animator.GetFloat(TravelGait) / .5f));
            if (_crouchLayer >= 0) weight *= 1f - animator.GetLayerWeight(_crouchLayer);
            if (weight < .001f) return;

            // Bend in the animated elbow plane so the shoulder and idle breathing stay intact.
            Vector3 axis = Vector3.Cross(_leftForearm.position - _leftUpperArm.position, _leftHand.position - _leftForearm.position);
            if (axis.sqrMagnitude > 1e-8f)
                _leftForearm.rotation = Quaternion.AngleAxis(SheathedElbowBend * weight, axis.normalized) * _leftForearm.rotation;
        }

        // Both Weapon holds animate the raise/lower. Aim their local +Y shafts
        // diagonally inward, separated in depth so they meet without overlapping.
        private void PlaceCrossGuard(bool isLeft)
        {
            int layer = isLeft ? _guardLeftLayer : _guardRightLayer;
            if (layer < 0 || _weaponSlots == null) return;
            float weight = animator.GetLayerWeight(layer);
            if (weight <= 0.001f) return;
            var weapon = isLeft ? _weaponSlots.leftHandDamageCollider : _weaponSlots.rightHandDamageCollider;
            if (weapon == null || !weapon.gameObject.activeInHierarchy) return;
            Transform upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform root = playerManager.transform;
            float side = isLeft ? -1f : 1f;
            Vector3 outward = root.right * side;
            Vector3 target = animator.bodyPosition + animator.humanScale *
                (root.up * 0.34f + outward * 0.20f + root.forward * (0.42f + side * 0.035f));
            Vector3 direction = root.up - outward * 0.85f + root.forward * 0.12f;
            Quaternion rotation = Quaternion.FromToRotation(weapon.transform.up, direction) * hand.rotation;
            BlendGuardArm(upper, lower, hand, target, outward - root.up, rotation, weight);
        }

        // The guard clip is arm-only, so walk/run/crouch lean and twist of the chest would
        // otherwise carry the shield low and sideways. After the Animator, solve the arm so
        // the shield is centred in front of the body, upright and facing forward, blended
        // by the guard layer weight (so raising/lowering still eases in and out).
        private void PlaceGuardShield(bool isLeft)
        {
            int layer = isLeft ? _guardLeftLayer : _guardRightLayer;
            if (layer < 0 || _weaponSlots == null) return;
            float weight = animator.GetLayerWeight(layer);
            if (weight <= 0.001f) return;
            AnimatorStateInfo state = animator.IsInTransition(layer)
                ? animator.GetNextAnimatorStateInfo(layer) : animator.GetCurrentAnimatorStateInfo(layer);
            if (state.fullPathHash != (isLeft ? LeftShieldGuard : RightShieldGuard)) return;
            WeaponItem item = isLeft ? playerInventory.leftWeapon : playerInventory.rightWeapon;
            WeaponHolderSlot slot = isLeft ? _weaponSlots.leftHandSlot : _weaponSlots.rightHandSlot;
            if (item == null || !item.isShield || slot == null || slot.currentWeaponModel == null ||
                !slot.currentWeaponModel.activeInHierarchy) return;

            Transform upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) return;
            Transform shield = ShieldFace(slot.currentWeaponModel);

            Transform root = playerManager.transform;
            Vector3 up = Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(root.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, forward);
            float side = isLeft ? -1f : 1f;
            bool dual = _guardHand == BlockingHand.Both && playerInventory.leftWeapon != null && playerInventory.leftWeapon.isShield &&
                playerInventory.rightWeapon != null && playerInventory.rightWeapon.isShield;
            Vector3 center = animator.bodyPosition + up * _shieldGuardHeight + forward * _shieldGuardReach +
                right * (side * (dual ? _dualShieldSideOffset : _shieldGuardSideOffset));
            // Shield faces carry their boss along +Z with planks along +Y.
            Quaternion shieldRotation = Quaternion.AngleAxis(-_shieldGuardBackTilt, right) * Quaternion.LookRotation(forward, up);

            Quaternion handRotation = shieldRotation * Quaternion.Inverse(shield.rotation) * hand.rotation;
            Vector3 gripOffset = Quaternion.Inverse(hand.rotation) * (shield.position - hand.position);
            // Elbow drops down and out to the shield side.
            BlendGuardArm(upper, lower, hand, center - handRotation * gripOffset,
                right * side * 0.8f - up - forward * 0.2f, handRotation, weight);
        }

        private static void BlendGuardArm(Transform upper, Transform lower, Transform hand, Vector3 target,
            Vector3 pole, Quaternion handRotation, float weight)
        {
            Quaternion upperFrom = upper.rotation, lowerFrom = lower.rotation, handFrom = hand.rotation;
            SolveArm(upper, lower, hand, target, pole);
            hand.rotation = handRotation;
            if (weight >= 0.999f) return;

            Quaternion upperTo = upper.rotation, lowerTo = lower.rotation;
            upper.rotation = Quaternion.Slerp(upperFrom, upperTo, weight);
            lower.rotation = Quaternion.Slerp(lowerFrom, lowerTo, weight);
            hand.rotation = Quaternion.Slerp(handFrom, handRotation, weight);
        }

        // The prefab root is a grip pivot rotated into the hand; the face is the
        // transform that holds the shield meshes (e.g. WeaponPivot/Wooden_Shield).
        public static Transform ShieldFace(GameObject model)
        {
            MeshFilter mesh = model.GetComponentInChildren<MeshFilter>(true);
            return mesh != null && mesh.transform.parent != null ? mesh.transform.parent : model.transform;
        }

        private static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
        {
            Vector3 shoulder = upper.position;
            float a = Vector3.Distance(shoulder, lower.position);
            float b = Vector3.Distance(lower.position, hand.position);
            Vector3 toTarget = target - shoulder;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 direction = toTarget.normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            Vector3 elbow = shoulder + direction * along + bend * height;
            upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + direction * d - lower.position) * lower.rotation;
        }

        public void StopLocomotionAnimation()
        {
            // No new movement input. Let the outgoing pose fade under the opener
            // before clearing the base tree, so a running leg never pops to idle.
            if (!playerAttacker.PreserveEntryPose)
            {
                animator.SetFloat(vertical, 0f);
                animator.SetFloat(horizontal, 0f);
            }
            animator.SetFloat(CrouchVertical, 0f);
            animator.SetFloat(CrouchHorizontal, 0f);
            animator.SetFloat(CrouchAmount, 0f);
            _crouchStopRemaining = 0f;
            _crouchGait = CrouchGaitRules.None;
            _presentedGait = Vector2.zero;
            if (_crouchUpperLayer >= 0) animator.SetFloat(CrouchStride, 0f);
        }

        public void UpdateAnimatorValues(float verticalMovement, float horizontalMovement, bool isSprinting)
        {
            // Direction and gait magnitude are prepared together by locomotion. Rounding
            // axes independently destroys diagonal angles and mixes walk/run at full input.
            animator.SetFloat(vertical, isSprinting ? 2f : verticalMovement, _locomotionDampTime, Time.deltaTime);
            animator.SetFloat(horizontal, isSprinting ? 0f : horizontalMovement, _locomotionDampTime, Time.deltaTime);
        }

        public void SetGuardPose(BlockingHand hand, bool rightShield, bool leftShield)
        {
            // Only presentation changes: retain the real blocking/parrying hand in gameplay.
            bool supportedGrip = GuardPoseRules.UseSupportedGrip(hand, playerInventory.rightWeapon, playerInventory.leftWeapon);
            var pose = supportedGrip ? BlockingHand.TwoHanded : hand;
            bool mirrored = supportedGrip && hand == BlockingHand.Left;
            // Input refreshes every frame. Restart the hold only when changing grip.
            if (pose == BlockingHand.TwoHanded && _guardTwoHandLayer >= 0 &&
                (_guardHand != pose || _mirroredGuard != mirrored || _spearGuard != playerInventory.HasSpear))
            {
                _spearGuard = playerInventory.HasSpear;
                animator.Play(_spearGuard ? "Guard Two-Handed.SP_Guard" : mirrored ? "Guard Two-Handed.Hold_Left" : "Guard Two-Handed.Hold", _guardTwoHandLayer, 0f);
            }
            _guardHand = pose;
            // Remember the supporting grip through the guard's fade-out.
            if (pose == BlockingHand.TwoHanded) _mirroredGuard = mirrored;
            _shieldHand = rightShield && (hand == BlockingHand.Right || hand == BlockingHand.Both) ? BlockingHand.Right
                : leftShield && (hand == BlockingHand.Left || hand == BlockingHand.Both) ? BlockingHand.Left
                : BlockingHand.None;
            if (hand != BlockingHand.None) ClearAttackCharge();
            if (hand == BlockingHand.Right || hand == BlockingHand.Both)
                SelectGuardState(_guardRightLayer, playerInventory.IsDualWielding ? "Guard Right.DW_Guard" : rightShield ? "Guard Right.Shield" : "Guard Right.Weapon", ref _guardRightHash);
            if (hand == BlockingHand.Left || hand == BlockingHand.Both)
                SelectGuardState(_guardLeftLayer, playerInventory.IsDualWielding ? "Guard Left.DW_Guard" : leftShield ? "Guard Left.Shield" : "Guard Left.Weapon", ref _guardLeftHash);
        }

        public bool CanBlockHit => playerManager.isBlocking && _guardHand != BlockingHand.None &&
            !playerManager.isAirborne && animator.enabled && !animator.GetBool("isInteracting");

        public void PlayBlockReaction()
        {
            if (_guardHand == BlockingHand.None) return;
            string state;
            if (playerInventory.IsDualWielding) state = "DW_Flinch";
            else if (playerInventory.HasSpear) state = "SP_Flinch";
            else if (_guardHand == BlockingHand.TwoHanded)
            {
                state = _mirroredGuard ? "BlockReact_Left" : "BlockReact";
                // The full-body reaction takes over the arms, not the grip mount.
                _supportedGripWeight = 1f;
                _gripReactionFrame = Time.frameCount;
            }
            else
            {
                // The shield states use the one-handed reaction clip. Prefer the
                // shield side in a mixed guard, otherwise use the blocking hand.
                BlockingHand side = _shieldHand != BlockingHand.None ? _shieldHand : _guardHand;
                state = side == BlockingHand.Left ? "ShieldReactLeft" : "ShieldReactRight";
            }

            // Use the unmasked Override layer and the normal action root-motion path.
            PlayTargetAnimation(state, true, false, 0.05f);
        }

        private void SelectGuardState(int layer, string state, ref int previous)
        {
            if (animator == null || layer < 0) return;
            if (state == null) { previous = 0; return; }
            int hash = Animator.StringToHash(state);
            if (hash == previous) return;
            // An invisible layer can select its pose immediately. Blending both the
            // state AND the layer compounds the fade and produces a half-raised guard.
            if (animator.GetLayerWeight(layer) < 0.01f) animator.Play(hash, layer, 0f);
            else animator.CrossFadeInFixedTime(hash, _guardBlendTime, layer);
            previous = hash;
        }

        public bool IsGuardPoseActive(bool isLeft)
        {
            int layer = isLeft ? _guardLeftLayer : _guardRightLayer;
            return animator != null && ((layer >= 0 && animator.GetLayerWeight(layer) > 0.01f) ||
                (_guardTwoHandLayer >= 0 && animator.GetLayerWeight(_guardTwoHandLayer) > 0.01f));
        }

        private void ClearGuardPresentation()
        {
            _guardHand = BlockingHand.None;
            _shieldHand = BlockingHand.None;
            _supportedGripWeight = 0f;
            _gripReactionFrame = -2;
            SetGuardAngles(0f, 0f);
            if (animator == null) return;
            if (_guardRightLayer >= 0) animator.SetLayerWeight(_guardRightLayer, 0f);
            if (_guardLeftLayer >= 0) animator.SetLayerWeight(_guardLeftLayer, 0f);
            if (_guardTwoHandLayer >= 0) animator.SetLayerWeight(_guardTwoHandLayer, 0f);
        }

        public void UpdateGuardPresentation(float delta)
        {
            if (playerStats.isDead || playerManager.isAirborne || !animator.enabled)
            {
                ClearGuardPresentation();
                return;
            }
            // Gameplay drops guard immediately. Let the outgoing visual layer fade
            // beneath the action so the hands do not flash to idle on frame one.
            if (animator.GetBool("isInteracting")) _guardHand = _shieldHand = BlockingHand.None;
            float blend = Mathf.Max(0f, delta) / Mathf.Max(0.01f, _guardBlendTime);
            BlendGuard(_guardRightLayer, _guardHand == BlockingHand.Right || _guardHand == BlockingHand.Both, blend);
            BlendGuard(_guardLeftLayer, _guardHand == BlockingHand.Left || _guardHand == BlockingHand.Both, blend);
            BlendGuard(_guardTwoHandLayer, _guardHand == BlockingHand.TwoHanded, blend);
            // Keep the same mount angle through impact and the return to a held
            // guard. Releasing guard fades the angle only after the reaction.
            _supportedGripWeight = IsSupportedFlinch() ? 1f : Mathf.MoveTowards(_supportedGripWeight,
                _guardHand == BlockingHand.TwoHanded ? 1f : 0f, blend);
            float right = _guardRightLayer >= 0 ? animator.GetLayerWeight(_guardRightLayer) : 0f;
            float left = _guardLeftLayer >= 0 ? animator.GetLayerWeight(_guardLeftLayer) : 0f;
            SetGuardAngles(right, left, _supportedGripWeight);
        }

        private bool IsSupportedFlinch()
        {
            if (_jumpOverrideLayer < 0 || _supportedGripWeight <= 0f) return false;
            // CrossFadeInFixedTime is not visible to state queries until the next
            // Animator evaluation, which can be after this frame's guard update.
            if (Time.frameCount <= _gripReactionFrame + 1) return true;
            string reaction = _mirroredGuard ? "Override.BlockReact_Left" : "Override.BlockReact";
            if (animator.IsInTransition(_jumpOverrideLayer))
            {
                var next = animator.GetNextAnimatorStateInfo(_jumpOverrideLayer);
                if (!next.IsName("Override.Empty")) return next.IsName(reaction);
            }
            return animator.GetCurrentAnimatorStateInfo(_jumpOverrideLayer).IsName(reaction);
        }

        private void SetGuardAngles(float right, float left, float supported = 0f)
        {
            if (_weaponSlots == null) return;
            if (playerInventory.HasSpear || playerInventory.IsDualWielding) right = left = supported = 0f;
            Vector3 rightAngles = Vector3.up * (right * _guardWeaponAngle);
            Vector3 leftAngles = Vector3.down * (left * _guardWeaponAngle);
            if (_mirroredGuard) leftAngles += supported * _mirroredSupportedGuardRotation;
            else rightAngles += supported * _supportedGuardRotation;
            if (_weaponSlots.rightHandSlot != null) _weaponSlots.rightHandSlot.SetGuardRotation(rightAngles);
            if (_weaponSlots.leftHandSlot != null) _weaponSlots.leftHandSlot.SetGuardRotation(leftAngles);
        }

        private void BlendGuard(int layer, bool active, float blend)
        {
            if (layer >= 0) animator.SetLayerWeight(layer, Mathf.MoveTowards(animator.GetLayerWeight(layer), active ? 1f : 0f, blend));
        }

        public void UpdateCrouchPresentation(bool crouching, Vector3 localMovement, float moveSpeed, float delta)
        {
            if (_crouchLayer < 0) return;
            // Borrow crouch idle under the guard without changing the collider or movement speed.
            bool stationaryGuard = _guardHand != BlockingHand.None && localMovement.sqrMagnitude == 0f;
            bool idleReady = localMovement.sqrMagnitude == 0f && _weaponSlots != null && _weaponSlots.OneHandReady;
            float targetWeight = crouching || stationaryGuard ? 1f : idleReady ? .5f : 0f;
            // The style flinches start at the ready stance, not the deep legacy guard.
            if (stationaryGuard && !crouching && (playerInventory.IsDualWielding || playerInventory.HasSpear))
                targetWeight = .5f;
            if (playerStats.isDead || playerManager.isAirborne || animator.GetBool("isInteracting")) targetWeight = 0f;
            // Settle on one cardinal clip. Only the handoff crosses between poses;
            // LateUpdate turns the legs the rest of the way toward travel.
            float amount = Mathf.Clamp01(new Vector2(localMovement.x, localMovement.z).magnitude);
            float twistTarget = 0f;
            if (amount > 0.1f)
            {
                float heading = Mathf.Atan2(localMovement.x, localMovement.z) * Mathf.Rad2Deg;
                _crouchGait = CrouchGaitRules.Choose(heading, _crouchGait, _crouchGaitHysteresis);
                twistTarget = CrouchGaitRules.Twist(heading, _crouchGait);
            }
            // Opposing keys can cancel for a frame. Hold only the visual stride,
            // never the physics input, until the player has actually stopped.
            if (amount > 0.01f && (crouching || _guardHand != BlockingHand.None)) _crouchStopRemaining = CrouchStopGrace;
            else _crouchStopRemaining = Mathf.Max(0f, _crouchStopRemaining - delta);
            bool holdStride = (crouching || stationaryGuard) && amount <= 0.01f && _crouchStopRemaining > 0f;
            if (holdStride && stationaryGuard && !crouching) targetWeight = 0f;
            if (!holdStride) animator.SetFloat(CrouchAmount, amount, _locomotionDampTime, delta);
            float stride = animator.GetFloat(CrouchAmount);
            if (amount <= 0.01f && stride <= 0.01f) _crouchGait = CrouchGaitRules.None;
            int gait = _crouchGait == CrouchGaitRules.None ? CrouchGaitRules.Forward : _crouchGait;
            float targetAngle = CrouchGaitRules.GaitAngle(gait) * Mathf.Deg2Rad;
            var target = new Vector2(Mathf.Sin(targetAngle), Mathf.Cos(targetAngle));
            // Move along the chord, not around the circle: reversing should not
            // insert a sideways step. Start immediately when no stride is visible.
            if (stride <= .01f || animator.GetLayerWeight(_crouchLayer) <= .001f)
                _presentedGait = target;
            else
                _presentedGait = Vector2.MoveTowards(_presentedGait, target,
                    Mathf.Sqrt(2f) * Mathf.Max(0f, delta) / Mathf.Max(.01f, _crouchTwistBlendTime));
            float gaitRadians = Mathf.Atan2(_presentedGait.x, _presentedGait.y);
            // Preserve stride around corners; only a reversal passes near zero.
            stride *= Mathf.Clamp01(_presentedGait.magnitude * Mathf.Sqrt(2f));
            animator.SetFloat(CrouchHorizontal, Mathf.Sin(gaitRadians) * stride);
            animator.SetFloat(CrouchVertical, Mathf.Cos(gaitRadians) * stride);
            float authored = gait % 2 == 0 ? _crouchWalkAnimSpeed : _crouchStrafeAnimSpeed;
            animator.SetFloat(CrouchPlaybackSpeed, CrouchGaitRules.PlaybackSpeed(moveSpeed, amount, authored));
            _crouchTwist = Mathf.Lerp(_crouchTwist, twistTarget, 1f - Mathf.Exp(-Mathf.Max(0f, delta) / _crouchTwistBlendTime));
            float weight = Mathf.MoveTowards(animator.GetLayerWeight(_crouchLayer), targetWeight,
                Mathf.Max(0f, delta) / Mathf.Max(0.01f, _crouchBlendTime));
            animator.SetLayerWeight(_crouchLayer, weight);
            if (_crouchUpperLayer >= 0)
            {
                // Blend forward/backward directly; only speed can select idle.
                if (amount > 0.01f)
                {
                    float direction = Mathf.Sign(CrouchGaitRules.UpperStride(localMovement.z, amount));
                    animator.SetFloat(CrouchStride, direction, _locomotionDampTime, delta);
                }
                animator.SetLayerWeight(_crouchUpperLayer, weight);
            }
        }

        // Turns the legs toward the travel direction and counter-turns the spine, so the
        // upper body (and any guard) keeps facing where the player aims.
        private void ApplyCrouchTwist()
        {
            if (_crouchLayer < 0 || _hipsBone == null || _spineBone == null) return;
            float angle = _crouchTwist * animator.GetLayerWeight(_crouchLayer);
            if (Mathf.Abs(angle) < 0.01f) return;
            Quaternion twist = Quaternion.AngleAxis(angle, playerManager.transform.up);
            _hipsBone.rotation = twist * _hipsBone.rotation;
            _spineBone.rotation = Quaternion.Inverse(twist) * _spineBone.rotation;
        }

        public void SetAttackChargeIntent(WeaponItem weapon, bool held, float heldSeconds)
        {
            if (_chargeWeapon != weapon) ClearAttackCharge();
            _chargeWeapon = weapon;
            _chargeHeld = held;
            _chargeHeldSeconds = Mathf.Max(0f, heldSeconds);
        }

        public void ClearAttackCharge()
        {
            _chargeWeapon = null;
            _chargeHeld = false;
            _chargeHeldSeconds = _chargeSourceTime = _chargeReleaseUntil = 0f;
            if (animator != null && _chargeLayer >= 0) SetChargeWeight(0f);
        }

        private void SetChargeWeight(float weight)
        {
            // The authored left run faces right. Fade to a mirrored lateral gait
            // with the charge pose, leaving travel and the directional blend intact.
            animator.SetLayerWeight(_chargeLayer, weight);
            animator.SetFloat(ChargeGaitWeight, weight);
        }

        private bool CanPresentCharge => _chargeLayer >= 0 && _chargeClipLength > 0f &&
            _chargeWeapon != null && _chargeWeapon == playerInventory.rightWeapon &&
            _chargeWeapon.heavyAttackHoldTime > 0f && (_chargeWeapon.isSpear ||
            (_chargeWeapon.isMeleeWeapon && !_chargeWeapon.isTwoHand && !_chargeWeapon.isShield &&
            _chargeWeapon.OH_Sword_Light_Attack_Right_01 == ChargeAnimationRules.PreviewSourceAttackName &&
            _chargeWeapon.OH_Heavy_Attack_01 == ChargeAnimationRules.HeavyAttackName));

        public bool IsChargingHeavyAttack => _chargeHeld && CanPresentCharge && animator.enabled &&
            !playerStats.isDead && !playerManager.isAirborne &&
            !playerManager.isBlocking && !animator.GetBool("isInteracting") &&
            ChargeAnimationRules.Progress(_chargeHeldSeconds, _chargeWeapon.heavyAttackHoldTime) > 0f;

        public bool IsHeavyChargeReady => IsChargingHeavyAttack && _chargeHeldSeconds >= _chargeWeapon.heavyAttackHoldTime;

        public void UpdateAttackCharge(float delta)
        {
            if (_chargeLayer < 0) return;
            if (playerStats.isDead || !animator.enabled || playerManager.isAirborne || playerManager.isBlocking)
            {
                ClearAttackCharge();
                return;
            }
            // Keep the held pose beneath the attack's entry blend, then discard it
            // once the full-body action has taken over. No return-to-idle hitch.
            if (_chargeReleaseUntil > Time.time && playerAttacker.IsAttacking) return;
            if (animator.GetBool("isInteracting"))
            {
                ClearAttackCharge();
                return;
            }
            float target = 0f;
            if (IsChargingHeavyAttack)
            {
                if (_spearCharge != _chargeWeapon.isSpear)
                {
                    _spearCharge = _chargeWeapon.isSpear;
                    animator.Play(_spearCharge ? "Heavy Charge.SP_Charge" : "Heavy Charge.Anticipation", _chargeLayer, 0f);
                }
                _chargeSourceTime = ChargeAnimationRules.PoseSeconds(_chargeHeldSeconds, _chargeWeapon.heavyAttackHoldTime);
                animator.SetFloat(ChargePoseTime, _spearCharge ? ChargeAnimationRules.Progress(_chargeHeldSeconds, _chargeWeapon.heavyAttackHoldTime) : _chargeSourceTime / _chargeClipLength);
                target = 1f;
            }
            float blend = 1f - Mathf.Exp(-Mathf.Max(0f, delta) / Mathf.Max(0.01f, _chargeBlendTime));
            SetChargeWeight(Mathf.Lerp(animator.GetLayerWeight(_chargeLayer), target, blend));
        }

        public float PrepareChargeRelease(WeaponItem weapon, string attackState, float blendSeconds)
        {
            if (!CanPresentCharge || _chargeWeapon != weapon || !_chargeHeld || animator.GetLayerWeight(_chargeLayer) < 0.05f)
                return 0f;
            _chargeHeld = false;
            _chargeReleaseUntil = Time.time + Mathf.Max(0f, blendSeconds);
            // Pose time belongs to the LIGHT clip. Never reuse that time as an
            // offset into a different heavy/combo clip; blend to its normal entry.
            return attackState == ChargeAnimationRules.PreviewSourceAttackName ? _chargeSourceTime : 0f;
        }

        public override void PlayTargetAnimation(string targetAnim, bool isInteracting, bool canRotate = false,
            float transitionDuration = 0.2f, float normalizedTimeOffset = float.NegativeInfinity)
        {
            if (playerManager != null) playerManager.isParrying = false;
            if (targetAnim != "Roll" && targetAnim != "Backstep" && playerLocomotion != null) playerLocomotion.EndRollMotion();
            if (isInteracting) _guardHand = _shieldHand = BlockingHand.None;
            if (targetAnim != "Land" && playerLocomotion != null)
                playerLocomotion.InterruptLandingRecovery();
            ClearAttackCharge();
            _standingLanding = false;
            if (targetAnim != "Jump_Standing" && targetAnim != "Jump_Running")
            {
                _standingJump = false;
                SetJumpArmWeight(0f);
            }
            // Cancel attack ownership immediately, not after the outgoing state finishes blending.
            if (playerAttacker != null)
                playerAttacker.EndAttack();

            animator.SetBool("canRotate", canRotate);
            animator.SetBool("isInteracting", isInteracting);
            // Committed actions cannot keep a guard active beneath them.
            if (isInteracting && playerAttacker != null)
                playerAttacker.SetBlockingHand(BlockingHand.None);
            int layer = animator.GetLayerIndex("Override");
            int hash = Animator.StringToHash("Override." + targetAnim);
            if (layer >= 0 && animator.HasState(layer, hash))
                animator.CrossFadeInFixedTime(hash, transitionDuration, layer, 0f);
            else
                animator.CrossFade(targetAnim, transitionDuration, -1, normalizedTimeOffset);
            if (playerManager != null)
                playerManager.isInteracting = isInteracting;
            this.canRotate = canRotate;
        }

        // The foot currently lower in the run cycle is the one on the ground, so it's the natural takeoff foot
        public bool IsRightFootPlanted()
        {
            if (_leftFoot == null || _rightFoot == null)
                return Random.value > 0.5f;

            return _rightFoot.position.y < _leftFoot.position.y;
        }

        public void PlayJump(string stateName, bool mirrorAirPose, float playbackSpeed)
        {
            _standingJump = false;
            animator.SetBool(_airMirrorHash, mirrorAirPose);
            animator.SetFloat(_jumpSpeedHash, playbackSpeed);
            PlayTargetAnimation(stateName, true, false, 0.1f);
        }

        public void PlayStandingJump(float launchSpeed, float gravity, bool running = false)
        {
            _standingJump = true;
            _runningJump = running;
            _standingLaunchSpeed = launchSpeed;
            _standingPose = _standingPoseTarget = 0f;
            animator.SetFloat(StandingAirTime, 0f);
            // Match the idle hop exactly; only sprint jumps select a takeoff foot.
            animator.SetBool(_airMirrorHash, false);
            animator.SetBool(_isLandingSoonHash, false);
            PlayTargetAnimation(running ? "Jump_Running" : "Jump_Standing", true, false, 0.12f);
            float g = Mathf.Max(0.01f, gravity);
            UpdateStandingJumpExtent(launchSpeed * launchSpeed / (2f * g), 2f * launchSpeed / g);
            if (_jumpArmsLayer >= 0)
            {
                animator.Play("Standing Jump Arms.Low_Arms", _jumpArmsLayer, 0f);
                SetJumpArmWeight(0f);
            }
        }

        public void UpdateStandingJumpExtent(float fallHeight, float expectedFlightTime)
        {
            // Running, walking and idle use the same hop and restrained arm blend.
            float intensity = JumpAnimationRules.JumpArmIntensity(fallHeight, expectedFlightTime);
            // Longer drops may open the arms slightly, but must not restore the
            // rejected overhead/flapping pose on ordinary non-sprint jumps.
            _jumpArmTarget = Mathf.Clamp01(_shortJumpArmReduction) * Mathf.Lerp(1f, 0.8f, intensity);
        }

        private void SetJumpArmWeight(float weight)
        {
            if (_jumpArmsLayer >= 0) animator.SetLayerWeight(_jumpArmsLayer, weight);
        }

        private bool OwnsStandingJumpArms()
        {
            if (_jumpOverrideLayer < 0) return false;
            var state = animator.IsInTransition(_jumpOverrideLayer)
                ? animator.GetNextAnimatorStateInfo(_jumpOverrideLayer)
                : animator.GetCurrentAnimatorStateInfo(_jumpOverrideLayer);
            return state.IsName("Override.Jump_Standing") || state.IsName("Override.Airborne_Standing") ||
                state.IsName("Override.Fall_Standing") || state.IsName("Override.Jump_Running") ||
                state.IsName("Override.Airborne_Running") || state.IsName("Override.Fall_Running");
        }

        public void FinishJumpAnimation()
        {
            bool standing = _standingJump;
            _runningLanding = _runningJump;
            _landingArmWeight = _jumpArmsLayer >= 0 ? animator.GetLayerWeight(_jumpArmsLayer) : 0f;
            _standingJump = false;
            PlayTargetAnimation("Empty", false, true, standing ? _standingLandingBlend : 0.2f);
            if (!standing) return;

            // Continue through the existing clip's last few contact frames while it
            // blends away. This is visual settling, not a landing movement lock.
            _standingLanding = true;
            _standingLandingElapsed = 0f;
            _standingContactPose = _standingPose;
            SetJumpArmWeight(_landingArmWeight);
        }

        public void UpdateStandingJumpPose(float delta)
        {
            if (playerStats.isDead || !animator.enabled)
            {
                SetJumpArmWeight(0f);
                return;
            }
            if (_standingLanding && animator.GetBool("isInteracting"))
            {
                _standingLanding = false;
                SetJumpArmWeight(0f);
                return;
            }
            if (_standingLanding)
            {
                _standingLandingElapsed += delta;
                _standingPose = JumpAnimationRules.LandingPose(_standingContactPose, _standingLandingElapsed, _standingLandingBlend, _runningLanding);
                animator.SetFloat(StandingAirTime, _standingPose);
                SetJumpArmWeight(_landingArmWeight * (1f - Mathf.SmoothStep(0f, 1f,
                    _standingLandingElapsed / Mathf.Max(0.01f, _standingLandingBlend))));
                if (_standingLandingElapsed >= _standingLandingBlend) _standingLanding = false;
            }
            else if (_standingJump && playerManager.isAirborne)
            {
                _standingPose = JumpAnimationRules.AdvanceStandingPose(_standingPose, _standingPoseTarget, delta);
                animator.SetFloat(StandingAirTime, _standingPose);
                if (_jumpArmsLayer >= 0 && OwnsStandingJumpArms())
                {
                    float blend = 1f - Mathf.Exp(-delta / Mathf.Max(0.01f, _jumpArmBlendTime));
                    SetJumpArmWeight(Mathf.Lerp(animator.GetLayerWeight(_jumpArmsLayer), _jumpArmTarget, blend));
                }
                else SetJumpArmWeight(0f);
            }
            else SetJumpArmWeight(0f);
        }

        public void SetAirMirror(bool mirror)
        {
            // Walking off a ledge retains the existing fall path, not a previous jump style.
            _standingJump = false;
            SetJumpArmWeight(0f);
            animator.SetBool(_airMirrorHash, mirror);
        }

        // Drives the Airborne state: scrubs the Jump clip by vertical velocity (tuck while rising, open at the apex,
        // legs reaching down while dropping) and switches to the flailing Fall loop only on long drops
        public void UpdateAirborneAnimation(float verticalVelocity, bool landingSoon, float groundProximity = 0f)
        {
            if (_standingJump)
            {
                _standingPoseTarget = JumpAnimationRules.StandingPose(_standingLaunchSpeed, verticalVelocity, groundProximity, _runningJump);
                animator.SetFloat(_verticalVelocityHash, verticalVelocity);
                animator.SetBool(_isLandingSoonHash, landingSoon);
                return;
            }

            // Preserve the already-approved sprint jump's mapping and damping.
            float _pose = verticalVelocity >= 0
                ? Mathf.Lerp(_airPoseApex, _airPoseRising, verticalVelocity / _airPoseRiseSpeed)
                : Mathf.Lerp(_airPoseApex, _airPoseFalling, -verticalVelocity / _airPoseFallSpeed);

            // Reach for the ground just before touchdown
            if (landingSoon)
                _pose = _airPoseFalling;

            animator.SetFloat(_airTimeHash, _pose, 0.08f, Time.deltaTime);
            animator.SetFloat(_verticalVelocityHash, verticalVelocity);
            animator.SetBool(_isLandingSoonHash, landingSoon);
        }

        public bool OwnsOverrideEvent(AnimationEvent evt)
        {
            int layer = animator.GetLayerIndex("Override");
            if (layer < 0 || playerStats.isDead || !animator.GetBool("isInteracting")) return false;
            AnimatorStateInfo state = animator.IsInTransition(layer)
                ? animator.GetNextAnimatorStateInfo(layer) : animator.GetCurrentAnimatorStateInfo(layer);
            return state.fullPathHash == evt.animatorStateInfo.fullPathHash;
        }

        public override void CanRotate(AnimationEvent evt)
        {
            if (OwnsOverrideEvent(evt)) base.CanRotate(evt);
        }

        public override void StopRotation(AnimationEvent evt)
        {
            if (OwnsOverrideEvent(evt) && (playerAttacker == null || !playerAttacker.IsAttacking))
                base.StopRotation(evt);
        }

        public void EnableCombo(AnimationEvent evt)
        {
            if (!playerAttacker.OwnsAttackEvent(evt)) return;
            animator.SetBool("canDoCombo", true);
        }

        public void DisableCombo(AnimationEvent evt)
        {
            if (!playerAttacker.OwnsAttackEvent(evt)) return;
            animator.SetBool("canDoCombo", false);
        }

        public void UpdateParryState()
        {
            if (!playerManager.isParrying) return;
            int layer = animator.GetLayerIndex("Override");
            if (playerStats.isDead || playerManager.isAirborne || !animator.enabled || layer < 0 || !animator.GetBool("isInteracting"))
            {
                playerManager.isParrying = false;
                return;
            }
            AnimatorStateInfo state = animator.IsInTransition(layer)
                ? animator.GetNextAnimatorStateInfo(layer) : animator.GetCurrentAnimatorStateInfo(layer);
            if (!state.IsName("Override.Parry_Parry_Left") && !state.IsName("Override.Parry_Parry_Right") && !state.IsName("Override.SP_Parry"))
                playerManager.isParrying = false;
        }

        public void EnableIsParrying(AnimationEvent evt)
        {
            if (!playerManager.isAirborne && OwnsOverrideEvent(evt)) playerManager.isParrying = true;
        }

        public void DisableIsParrying(AnimationEvent evt)
        {
            if (OwnsOverrideEvent(evt)) playerManager.isParrying = false;
        }

        public void EnableIsInvulnerable()
        {
            animator.SetBool("isInvulnerable", true);
        }

        public void DisableIsInvulnderable()
        {
            animator.SetBool("isInvulnerable", false);
        }

        public void EnableCanBeRiposted()
        {
            playerManager.canBeRiposted = true;
        }

        public void DisableCanBeRiposted()
        {
            playerManager.canBeRiposted = false;
        }


        public override void TakeCriticalDamageAnimationEvent()
        {
            // Dont play animation here, let the animator bool decide death animation for backstabs
            playerStats.TakeHealthDamageNoAnimation(playerManager.pendingCriticalDamage);
            playerManager.pendingCriticalDamage = 0;
        }

        private void OnAnimatorMove()
        {
            if (playerManager == null || playerStats.isDead || !animator.GetBool("isInteracting"))
                return;


            // While airborne, physics (gravity + HandleFalling) owns the rigidbody
            if (playerManager.isAirborne)
                return;

            float _delta = Time.deltaTime;
            if (_delta <= 0)
                return;

            playerLocomotion.rigidbody.linearDamping = 0;

            Vector3 _deltaPosition = animator.deltaPosition;
            _deltaPosition.y = 0;

            // deltaPosition is already world-space. Only the player's facing motor turns the body.
            if (playerAttacker != null && playerAttacker.IsAttacking)
            {
                playerLocomotion.QueueAttackMotion(_deltaPosition);
                return;
            }

            // Root motion, plus any momentum a stumbling landing couldn't absorb so the player skids forward
            Vector3 _velocity = playerLocomotion.GetActionRootMotionVelocity(_deltaPosition, _delta);
            playerLocomotion.rigidbody.linearVelocity = _velocity;
        }
    }
}
