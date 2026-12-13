using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class PlayerAnimatorHandler : CharacterAnimatorHandler
    {
        private PlayerManager playerManager;
        private PlayerStats playerStats;
        private InputManager inputManager;
        private PlayerLocomotion playerLocomotion;
        private RagdollController ragdollController;

        private int vertical;
        private int horizontal;
        private PlayerAttacker playerAttacker;

        [Header("Locomotion Blending")]
        [Min(0)] [SerializeField] private float _locomotionDampTime = 0.08f;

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
        [Tooltip("How much to blend toward a neutral arms-down pose on short jumps; the remaining weight preserves jump motion. " +
                 "The jump clip's own swing timing is kept, only its amplitude is scaled")]
        [Range(0, 1)] [SerializeField] private float _shortJumpArmReduction = 0.55f;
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

        // Spine chain bent by the landing stumble, with each bone's share of the total angle
        private readonly List<Transform> _stumbleBones = new List<Transform>();
        private readonly List<float> _stumbleBoneWeights = new List<float>();

        public void Initialise()
        {
            playerManager = GetComponentInParent<PlayerManager>();
            playerStats = GetComponentInParent<PlayerStats>();
            animator = GetComponent<Animator>();
            // OnAnimatorMove owns displacement. Do not toggle applyRootMotion per action:
            // changing it reinitializes the Animator and can disrupt blends.
            animator.applyRootMotion = true;
            inputManager = GetComponentInParent<InputManager>();
            playerLocomotion = GetComponentInParent<PlayerLocomotion>();
            playerAttacker = GetComponent<PlayerAttacker>();
            ragdollController = GetComponentInParent<RagdollController>();

            vertical = Animator.StringToHash("Vertical");
            horizontal = Animator.StringToHash("Horizontal");
            _airTimeHash = Animator.StringToHash("AirTime");
            _verticalVelocityHash = Animator.StringToHash("VerticalVelocity");
            _airMirrorHash = Animator.StringToHash("AirMirror");
            _isLandingSoonHash = Animator.StringToHash("isLandingSoon");
            _jumpSpeedHash = Animator.StringToHash("JumpSpeed");
            _jumpArmsLayer = animator.GetLayerIndex("Standing Jump Arms");
            _jumpOverrideLayer = animator.GetLayerIndex("Override");

            if (animator.isHuman)
            {
                _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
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
            _standingJump = _standingLanding = false;
            if (animator != null) SetJumpArmWeight(0f);
        }

        // Runs after the Animator has posed the skeleton, so the lean is layered on top of the Land animation
        private void LateUpdate()
        {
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

        public void UpdateAnimatorValues(float verticalMovement, float horizontalMovement, bool isSprinting)
        {
            // Direction and gait magnitude are prepared together by locomotion. Rounding
            // axes independently destroys diagonal angles and mixes walk/run at full input.
            animator.SetFloat(vertical, isSprinting ? 2f : verticalMovement, _locomotionDampTime, Time.deltaTime);
            animator.SetFloat(horizontal, isSprinting ? 0f : horizontalMovement, _locomotionDampTime, Time.deltaTime);
        }

        public override void PlayTargetAnimation(string targetAnim, bool isInteracting, bool canRotate = false,
            float transitionDuration = 0.2f, float normalizedTimeOffset = float.NegativeInfinity)
        {
            _standingLanding = false;
            if (targetAnim != "Jump_Standing")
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

        public void PlayStandingJump(float launchSpeed, float gravity)
        {
            _standingJump = true;
            _standingLaunchSpeed = launchSpeed;
            _standingPose = _standingPoseTarget = 0f;
            animator.SetFloat(StandingAirTime, 0f);
            animator.SetBool(_airMirrorHash, false);
            animator.SetBool(_isLandingSoonHash, false);
            PlayTargetAnimation("Jump_Standing", true, false, 0.08f);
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
            float intensity = JumpAnimationRules.JumpArmIntensity(fallHeight, expectedFlightTime);
            _jumpArmTarget = Mathf.Clamp01(_shortJumpArmReduction) * (1f - intensity);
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
                state.IsName("Override.Fall_Standing");
        }

        public void FinishJumpAnimation()
        {
            bool standing = _standingJump;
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
                _standingPose = JumpAnimationRules.LandingPose(_standingContactPose, _standingLandingElapsed, _standingLandingBlend);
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
                _standingPoseTarget = JumpAnimationRules.StandingPose(_standingLaunchSpeed, verticalVelocity, groundProximity);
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

        public void EnableIsParrying()
        {
            playerManager.isParrying = true;
        }

        public void DisableIsParrying()
        {
            playerManager.isParrying = false;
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

            // Melee translation belongs to the ground motor, not the clip's lunge.
            if (playerAttacker != null && playerAttacker.IsAttacking)
                return;

            float _delta = Time.deltaTime;
            if (_delta <= 0)
                return;

            playerLocomotion.rigidbody.linearDamping = 0;

            Vector3 _deltaPosition = animator.deltaPosition;
            _deltaPosition.y = 0;

            // Root motion, plus any momentum a stumbling landing couldn't absorb so the player skids forward
            Vector3 _velocity = _deltaPosition / _delta + playerLocomotion.landingCarryVelocity;
            playerLocomotion.rigidbody.linearVelocity = _velocity;
        }
    }
}
