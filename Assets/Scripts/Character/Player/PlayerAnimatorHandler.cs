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
            inputManager = GetComponentInParent<InputManager>();
            playerLocomotion = GetComponentInParent<PlayerLocomotion>();
            ragdollController = GetComponentInParent<RagdollController>();

            vertical = Animator.StringToHash("Vertical");
            horizontal = Animator.StringToHash("Horizontal");
            _airTimeHash = Animator.StringToHash("AirTime");
            _verticalVelocityHash = Animator.StringToHash("VerticalVelocity");
            _airMirrorHash = Animator.StringToHash("AirMirror");
            _isLandingSoonHash = Animator.StringToHash("isLandingSoon");
            _jumpSpeedHash = Animator.StringToHash("JumpSpeed");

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
            #region Vertical
            float _v = 0;

            if(verticalMovement > 0 && verticalMovement < 0.55f)
                _v = 0.5f;

            else if (verticalMovement > 0.55f)
                _v = 1;

            else if (verticalMovement < 0 && verticalMovement > -0.55f)
                _v = -0.5f;

            else if (verticalMovement < -0.55f)
                _v = -1;

            else
                _v = 0;
            #endregion

            #region Horizontal
            float _h = 0;

            if (horizontalMovement > 0 && horizontalMovement < 0.55f)
                _h = 0.5f;

            else if (horizontalMovement > 0.55f)
                _h = 1;

            else if (horizontalMovement < 0 && horizontalMovement > -0.55f)
                _h = -0.5f;

            else if (horizontalMovement < -0.55f)
                _h = -1;

            else
                _h = 0;
            #endregion

            if(isSprinting)
            {
                _v = 2;
                _h = horizontalMovement;
            }

            animator.SetFloat(vertical, _v, 0.1f, Time.deltaTime);
            animator.SetFloat(horizontal, _h, 0.1f, Time.deltaTime);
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
            animator.SetBool(_airMirrorHash, mirrorAirPose);
            animator.SetFloat(_jumpSpeedHash, playbackSpeed);
            PlayTargetAnimation(stateName, true, false, 0.1f);
        }

        public void SetAirMirror(bool mirror)
        {
            animator.SetBool(_airMirrorHash, mirror);
        }

        // Drives the Airborne state: scrubs the Jump clip by vertical velocity (tuck while rising, open at the apex,
        // legs reaching down while dropping) and switches to the flailing Fall loop only on long drops
        public void UpdateAirborneAnimation(float verticalVelocity, bool landingSoon)
        {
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

        public void EnableCombo()
        {
            animator.SetBool("canDoCombo", true);
        }

        public void DisableCombo()
        {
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
            if (playerManager.isInteracting == false)
                return;

            // While airborne, physics (gravity + HandleFalling) owns the rigidbody
            if (playerManager.isAirborne)
                return;

            float _delta = Time.deltaTime;

            playerLocomotion.rigidbody.linearDamping = 0;

            Vector3 _deltaPosition = animator.deltaPosition;
            _deltaPosition.y = 0;

            // Root motion, plus any momentum a stumbling landing couldn't absorb so the player skids forward
            Vector3 _velocity = _deltaPosition / _delta + playerLocomotion.landingCarryVelocity;
            playerLocomotion.rigidbody.linearVelocity = _velocity;
        }
    }
}