using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{ 
    public class PlayerLocomotion : MonoBehaviour
    {
        [Header("References")]
        public new Rigidbody rigidbody;
        private PlayerManager playerManager;
        private PlayerStats playerStats;
        private Transform cameraObject;
        private Camera _camera;
        private InputManager inputManager;
        [HideInInspector] public Transform myTransform;
        [HideInInspector] public PlayerAnimatorHandler playerAnimatorHandler;
        private PlayerAttacker playerAttacker;

        // This should be moved to the References section and the references section should be renamed "general"
        [Header("General")]
        public GameObject normalCamera;

        [Header("Ground and Air Detection Stats")]
        public float InAirTimer;
        [SerializeField] private float _groundDetectionRayStartPoint = 0.5f;
        [SerializeField] private float _minimumDistanceNeededToBeginFall = 1f;
        [SerializeField] private float _groundDirectionRayDistance = 0.2f;
        private LayerMask _ignoreForGroundCheck;

        [Header("Movement Stats")]
        public Vector3 moveDirection;
        [SerializeField] private float _movementSpeed = 5;
        [SerializeField] private float _walkSpeed = 1;
        [SerializeField] private float _sprintSpeed = 7;
        [SerializeField] private float _rotationSpeed = 10;
        [SerializeField] private float _fallSpeed = 20;
        [SerializeField] private float _jumpHeight = 1;

        [Header("Crouch")]
        [Min(0.1f)] [SerializeField] private float _crouchSpeed = 1.5f;
        [Tooltip("Keeps the capsule above the tallest head pose in the crouch blend tree")]
        [Range(0.4f, 0.9f)] [SerializeField] private float _crouchHeightFraction = 0.72f;
        public bool IsCrouching { get; private set; }
        private CapsuleCollider[] _crouchCapsules;
        private float[] _standingHeights;
        private Vector3[] _standingCenters;
        private readonly Collider[] _headroomHits = new Collider[32];

        [Header("Strafe Mode")]
        [Tooltip("Seconds after an attack or spell that the player keeps facing the camera direction and strafes, before returning to free movement")]
        [SerializeField] private float _strafeDuration = 3f;
        [Tooltip("How far (metres) the crosshair looks for something to aim at when turning the player")]
        [SerializeField] private float _crosshairAimDistance = 100f;
        private float _strafeUntil = float.NegativeInfinity;
        private bool _combatInputHeld;

        public bool CombatStance => _combatInputHeld || Time.time < _strafeUntil;
        // Crouching shares camera-relative movement without requiring combat stance.
        public bool isStrafing => IsCrouching || CombatStance;

        // Holding aims smoothly; unlike starting an attack it must not snap the facing
        // every frame or override a committed roll/attack's rotation permission.
        public void SetCombatInputHeld(bool held)
        {
            if (held || _combatInputHeld)
                _strafeUntil = Time.time + Mathf.Max(0, _strafeDuration);
            _combatInputHeld = held;
        }

        public void ClearCombatInputHold()
        {
            _combatInputHeld = false;
            _strafeUntil = float.NegativeInfinity;
        }

        [Header("Airborne")]
        [Tooltip("Seconds after stepping off a ledge before the Fall animation kicks in, so small drops keep the run cycle")]
        [SerializeField] private float _fallAnimationDelay = 0.15f;
        [Tooltip("How quickly input can steer the player while airborne (m/s per second)")]
        [SerializeField] private float _airControl = 6f;
        [Tooltip("How quickly the player can turn to face the stick/camera while airborne. Facing never changes momentum")]
        [SerializeField] private float _airRotationSpeed = 10f;
        [Tooltip("Maximum downward speed (m/s)")]
        [SerializeField] private float _maxFallSpeed = 25f;
        [Tooltip("How close (metres) the feet must be to the ground to count as touching down")]
        [SerializeField] private float _touchdownTolerance = 0.05f;
        [Tooltip("Seconds before touchdown that the legs start reaching for the ground")]
        [SerializeField] private float _landAnticipationTime = 0.25f;
        private float _airborneSpeedCap;
        private bool _inAirAnimation;

        [System.Serializable]
        public class JumpVariant
        {
            [Tooltip("State name in the Override layer of the animator")]
            public string stateName;
            [Tooltip("Takes off from the right foot, so it's picked when the right foot is planted")]
            public bool rightFootTakeoff;
        }

        [Header("Jump Variants")]
        [Tooltip("Each jump picks a variant whose takeoff foot matches the planted foot, avoiding the last one used")]
        [SerializeField] private List<JumpVariant> _jumpVariants = new List<JumpVariant>
        {
            new JumpVariant { stateName = "Jump", rightFootTakeoff = false },
            new JumpVariant { stateName = "Jump_M", rightFootTakeoff = true },
        };
        [Tooltip("Random playback speed range per jump, so repeated jumps don't look identical")]
        [SerializeField] private Vector2 _jumpPlaybackSpeedRange = new Vector2(0.92f, 1.08f);
        private string _lastJumpState;

        [Header("Landing")]
        [Tooltip("Falls shorter than this (metres) skip the Land animation entirely")]
        [SerializeField] private float _minLandHeight = 2f;
        [Tooltip("Fall height (metres) at which the landing is fully heavy")]
        [SerializeField] private float _heavyLandHeight = 8f;
        [Tooltip("Fraction of the Land animation played before blending out, for a landing just over Min Land Height")]
        [Range(0, 1)] [SerializeField] private float _landPortionLight = 0.2f;
        [Tooltip("Fraction of the Land animation played before blending out, for a fully heavy landing")]
        [Range(0, 1)] [SerializeField] private float _landPortionHeavy = 0.85f;
        [Tooltip("Blend time from the landing back into locomotion")]
        [SerializeField] private float _landBlendOut = 0.3f;
        private bool _isLanding;
        private float _landElapsed;
        private float _landExitPortion;
        private float _airPeakY;
        private int _overrideLayerIndex;

        [Header("Landing Stumble")]
        [Tooltip("Horizontal speed a landing from Min Land Height can absorb before the player loses balance")]
        [SerializeField] private float _stumbleSpeedLightFall = 7.5f;
        [Tooltip("Horizontal speed a fully heavy landing can absorb before the player loses balance")]
        [SerializeField] private float _stumbleSpeedHeavyFall = 3.5f;
        [Tooltip("Speed above the absorbable limit at which the stumble is at full strength")]
        [SerializeField] private float _stumbleSpeedRange = 4f;
        [Tooltip("Degrees the upper body pitches toward the direction of travel at full stumble")]
        [SerializeField] private float _stumbleMaxLean = 35f;
        [Tooltip("Degrees of side-to-side wobble at full stumble")]
        [SerializeField] private float _stumbleMaxSway = 12f;
        [SerializeField] private float _stumbleSwayFrequency = 2.5f;
        [Tooltip("Seconds to regain balance at full stumble")]
        [SerializeField] private float _stumbleMaxDuration = 1.1f;
        [Tooltip("How quickly momentum carried through a landing (stumble skid or landing roll) bleeds off")]
        [SerializeField] private float _stumbleSkidDamping = 3f;
        [HideInInspector] public Vector3 landingCarryVelocity;
        private float _stumbleAmount;
        private float _stumbleTime;
        private float _stumbleDuration;
        private Vector3 _stumbleDirection;

        [Header("Landing Roll")]
        [Tooltip("Seconds before touchdown that a roll press is buffered into a landing roll")]
        [SerializeField] private float _landingRollWindow = 0.3f;
        [Tooltip("Seconds after a hard touchdown that roll or jump can turn the landing recovery into a roll")]
        [SerializeField] private float _landingRollLateGrace = 0.15f;
        [Tooltip("Fraction of landing momentum along the chosen roll direction retained on top of the roll's own motion")]
        [Range(0, 1)] [SerializeField] private float _landingRollMomentumKeep = 0.4f;
        private float _landingRollRequestTime = float.NegativeInfinity;
        private Vector3 _landingImpactVelocity;
        private Vector3 _landingRollDirection;
        private bool _landingRollHasInput;

        [System.Serializable]
        public class ActionCancelWindow
        {
            [Tooltip("State name in the Override layer of the animator")]
            public string stateName;
            [Tooltip("Normalized time after which movement, roll or jump input cuts the recovery short")]
            [Range(0, 1)] public float cancelFrom;
        }

        [Header("Responsiveness")]
        [Tooltip("Seconds a roll or jump press is remembered while another action is playing, so it comes out as soon as that action allows")]
        [SerializeField] private float _inputBufferTime = 0.25f;
        [Tooltip("Recovery tails of these actions can be cut short by player input")]
        [SerializeField] private List<ActionCancelWindow> _cancelWindows = new List<ActionCancelWindow>
        {
            new ActionCancelWindow { stateName = "Roll", cancelFrom = 0.7f },
            new ActionCancelWindow { stateName = "Backstep", cancelFrom = 0.65f },
        };
        [Tooltip("Blend time when input cuts an action's recovery short")]
        [SerializeField] private float _cancelBlendTime = 0.15f;
        private float _rollBufferedAt = float.NegativeInfinity;
        private float _jumpBufferedAt = float.NegativeInfinity;
        private Vector3 _bufferedJumpDirection;
        private float _bufferedJumpSpeed;
        private bool _bufferedJumpHasInput;
        private bool _bufferedSprintJump;
        [Tooltip("Ignore tiny stick drift when choosing a roll direction")]
        [Range(0.01f, 0.5f)] [SerializeField] private float _rollDirectionDeadZone = 0.1f;
        [Tooltip("Fraction of the roll protected from melee hits, starting immediately.")]
        // Medium roll: 13 protected frames followed by 8 recovery frames.
        [Range(0f, 1f)] [SerializeField] private float _rollMeleeInvulnerability = 13f / 21f;
        private Vector3 _bufferedRollDirection;
        private bool _bufferedBackstep;
        private bool _activeBackstep;
        private Vector3 _activeRollDirection;
        private int _rollStartFrame = -1;

        [Header("Character Collision")]
        public CapsuleCollider characterCollider;
        public CapsuleCollider characterCollisionBlockerCollider;

        private void Awake()
        {
            playerManager = GetComponent<PlayerManager>();
            playerStats = GetComponent<PlayerStats>();
            rigidbody = GetComponent<Rigidbody>();
            inputManager = GetComponent<InputManager>();
            playerAnimatorHandler = GetComponentInChildren<PlayerAnimatorHandler>();
            playerAttacker = GetComponentInChildren<PlayerAttacker>();
            _crouchCapsules = new[] { characterCollider, characterCollisionBlockerCollider };
            _standingHeights = new float[_crouchCapsules.Length];
            _standingCenters = new Vector3[_crouchCapsules.Length];
            for (int i = 0; i < _crouchCapsules.Length; i++)
            {
                if (_crouchCapsules[i] == null) continue;
                _standingHeights[i] = _crouchCapsules[i].height;
                _standingCenters[i] = _crouchCapsules[i].center;
            }
        }

        public float GroundHeight { get; private set; }

        public void UpdateCrouch(bool held)
        {
            bool wanted = held && !playerStats.isDead && playerManager.isGrounded && !playerManager.isAirborne &&
                !playerAnimatorHandler.animator.GetBool("isInteracting");
            if (!wanted && IsCrouching && !CanStand()) return;
            SetCrouching(wanted);
        }

        private void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
            if (crouching) playerManager.isSprinting = false;
            for (int i = 0; i < _crouchCapsules.Length; i++)
            {
                var capsule = _crouchCapsules[i];
                if (capsule == null) continue;
                capsule.height = crouching ? Mathf.Max(capsule.radius * 2f, _standingHeights[i] * _crouchHeightFraction) : _standingHeights[i];
                capsule.center = _standingCenters[i] - Vector3.up * ((_standingHeights[i] - capsule.height) * 0.5f);
            }
        }

        public bool CanStand()
        {
            if (!IsCrouching) return true;
            for (int i = 0; i < _crouchCapsules.Length; i++)
            {
                var capsule = _crouchCapsules[i];
                if (capsule == null || !capsule.enabled) continue;
                Vector3 scale = capsule.transform.lossyScale;
                float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                Vector3 currentTop = capsule.transform.TransformPoint(capsule.center + Vector3.up * (capsule.height * 0.5f - capsule.radius));
                Vector3 standingTop = capsule.transform.TransformPoint(_standingCenters[i] + Vector3.up * (_standingHeights[i] * 0.5f - capsule.radius));
                int count = Physics.OverlapCapsuleNonAlloc(currentTop, standingTop, radius * 0.98f, _headroomHits,
                    Physics.DefaultRaycastLayers & ~LooseObject.Mask, QueryTriggerInteraction.Ignore);
                if (count == _headroomHits.Length) return false;
                for (int h = 0; h < count; h++)
                    if (!_headroomHits[h].transform.IsChildOf(transform) &&
                        !Physics.GetIgnoreLayerCollision(capsule.gameObject.layer, _headroomHits[h].gameObject.layer) &&
                        !Physics.GetIgnoreCollision(capsule, _headroomHits[h])) return false;
            }
            return true;
        }

        public bool TryStandForAction()
        {
            if (!CanStand()) return false;
            if (IsCrouching) SetCrouching(false);
            return true;
        }

        // Start is called before the first frame update
        void Start()
        {
            cameraObject = Camera.main.transform;
            _camera = Camera.main;
            myTransform = transform;

            playerAnimatorHandler.Initialise();
            _overrideLayerIndex = playerAnimatorHandler.animator.GetLayerIndex("Override");

            playerManager.isGrounded = true;
            // Loose objects (items, bodies) never count as ground, walls or headroom.
            _ignoreForGroundCheck = ~(1 << 8 | 1 << 11 | LooseObject.Mask);
            Physics.IgnoreCollision(characterCollider, characterCollisionBlockerCollider, true);
            // ...and never push the player: contacts with them are ignored on the player's
            // side, and PushLooseObjects moves them instead.
            foreach (var capsule in _crouchCapsules)
                if (capsule != null) capsule.excludeLayers |= LooseObject.Mask;
        }

        #region Movement
        Vector3 _normalVector;
        Vector3 _targetPosition;

        public void HandleRotation(float _delta)
        {
            if (playerStats.isDead)
                return;

            // In flight, facing is purely cosmetic: turn freely toward the stick (or the
            // camera when strafing), even though jump/fall states block rotation on the
            // ground. Air control never reads the transform, so this can't steer momentum.
            if (playerManager.isAirborne)
            {
                Vector3 _airDir = isStrafing && !WantsSprint ? GetCameraForward() : GetMovementInput();
                _airDir.y = 0;
                if (_airDir.sqrMagnitude < 0.0001f)
                    return;
                Quaternion _airTarget = Quaternion.LookRotation(_airDir.normalized);
                myTransform.rotation = Quaternion.Slerp(myTransform.rotation, _airTarget,
                    1f - Mathf.Exp(-_airRotationSpeed * _delta));
                return;
            }

            // A grounded roll commits its own facing. Airborne facing above remains
            // cosmetic and is still free to turn without redirecting travel.
            if (OwnsRollMotion()) return;

            // Read the current animator permission, not the cached flag from before this
            // frame's action started. Melee attacks keep the strafe-facing motor active.
            // Other interacting actions retain their explicit canRotate lock.
            if (playerAnimatorHandler.animator.GetBool("isInteracting") &&
                 !playerAnimatorHandler.animator.GetBool("canRotate") && !playerAttacker.IsAttacking)
                return;

            Vector3 _targetDir;

            // Strafing: keep facing where the camera looks. Sprinting breaks out and runs toward the stick.
            if (isStrafing && !WantsSprint)
                _targetDir = GetCameraForward();

            // Free movement: face the direction of travel
            else
                _targetDir = GetMovementInput();

            _targetDir.y = 0;
            _targetDir.Normalize();

            if (_targetDir == Vector3.zero)
                _targetDir = myTransform.forward;

            Quaternion _tr = Quaternion.LookRotation(_targetDir);
            myTransform.rotation = Quaternion.Slerp(myTransform.rotation, _tr, 1f - Mathf.Exp(-_rotationSpeed * _delta));
        }

        private Vector3 GetCameraForward()
        {
            Vector3 forward = Vector3.ProjectOnPlane(cameraObject.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.0001f) return forward.normalized;
            // At a vertical camera angle, its right axis still preserves camera yaw.
            Vector3 right = Vector3.ProjectOnPlane(cameraObject.right, Vector3.up);
            return right.sqrMagnitude > 0.0001f ? Vector3.Cross(right.normalized, Vector3.up) : myTransform.forward;
        }

        private Vector3 GetMovementInput()
        {
            Vector3 forward = GetCameraForward();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return Vector3.ClampMagnitude(forward * inputManager.vertical + right * inputManager.horizontal, 1f);
        }

        private bool WantsSprint => !IsCrouching && !_combatInputHeld && !playerAttacker.AttackControlsMovement && !playerManager.isBlocking &&
            inputManager.flag_Sprint && inputManager.moveAmount > 0.5f;

        private float GetGroundSpeed()
        {
            float amount = inputManager.moveAmount;
            float speed = IsCrouching ? _crouchSpeed * amount
                : WantsSprint ? _sprintSpeed
                : amount <= 0.5f ? _walkSpeed * (amount / 0.5f)
                : Mathf.Lerp(_walkSpeed, _movementSpeed, (amount - 0.5f) / 0.5f);
            return speed;
        }

        public void EnterStrafeMode(bool faceCrosshair = true)
        {
            _strafeUntil = Time.time + _strafeDuration;
            if (faceCrosshair) FaceCrosshair();
        }

        private void FaceCrosshair()
        {
            Ray _ray = _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));

            // Start the ray at the player, so walls/props between the camera and the player aren't aimed at
            float _skip = Mathf.Max(0, Vector3.Dot(myTransform.position - _ray.origin, _ray.direction));
            _ray.origin += _ray.direction * _skip;

            Vector3 _aimPoint = Physics.Raycast(_ray, out RaycastHit _hit, _crosshairAimDistance, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore)
                ? _hit.point
                : _ray.GetPoint(_crosshairAimDistance);

            Vector3 _direction = _aimPoint - myTransform.position;
            _direction.y = 0;

            // Aim point right on top of the player - just use the camera's heading
            if (_direction.sqrMagnitude < 1f)
            {
                _direction = cameraObject.forward;
                _direction.y = 0;
            }

            if (_direction.sqrMagnitude > 0.0001f)
                myTransform.rotation = Quaternion.LookRotation(_direction);
        }

        // Animator runs per rendered frame. Consume each step just once, even when
        // there are multiple animation frames or physics ticks between updates.
        private Vector3 _pendingAttackMotion;

        public void QueueAttackMotion(Vector3 planarDelta)
        {
            if (playerAttacker.IsLocomotionHandoff) return;
            // The finisher steps back on release. Don't drag a new opener backward
            // while its pose takes over, or remove the normal unchained recovery.
            if (playerAttacker.IsDualRestartBlend && Vector3.Dot(planarDelta, myTransform.forward) < 0f)
                planarDelta = Vector3.ProjectOnPlane(planarDelta, myTransform.forward);
            _pendingAttackMotion += planarDelta;
        }

        public void StopForAttack()
        {
            // A sideways sprint can leave the interpolated physics heading one tick
            // behind the attack pose. Commit both before consuming root motion.
            FaceActionDirection(myTransform.forward);
            _pendingAttackMotion = Vector3.zero;
            moveDirection = Vector3.zero;
            landingCarryVelocity = Vector3.zero;
            playerManager.isSprinting = false;
            // Gravity must not accumulate through a grounded attack. The collision
            // capsule floats above the feet, so retaining downward velocity lets
            // the visible body sink before the capsule finally contacts the floor.
            // Keep vertical velocity only when genuinely airborne/unsupported.
            Vector3 velocity = rigidbody.linearVelocity;
            float verticalVelocity = playerManager.isGrounded && !playerManager.isAirborne ? 0f : velocity.y;
            rigidbody.linearVelocity = new Vector3(0f, verticalVelocity, 0f);
        }

        public void HandleMovement(float delta)
        {
            if (playerStats.isDead)
                return;
            // Read the animator directly: playerManager.isInteracting is only refreshed in Update,
            // so it lags behind an action (roll/jump) started earlier this frame.
            // In the air, HandleFalling owns the rigidbody.
            if (playerManager.isAirborne)
            {
                playerManager.isSprinting = false;
                return;
            }
            if (playerAttacker.AttackControlsMovement)
            {
                rigidbody.linearVelocity = _pendingAttackMotion / delta;
                _pendingAttackMotion = Vector3.zero;
                return;
            }
            if (playerAnimatorHandler.animator.GetBool("isInteracting"))
            {
                playerManager.isSprinting = false;
                return;
            }

            // Flatten the camera basis BEFORE normalizing: looking down must not slow
            // forward movement or skew a 45-degree diagonal toward sideways movement.
            moveDirection = GetMovementInput().normalized * GetGroundSpeed();
            playerManager.isSprinting = WantsSprint;

            Vector3 _projectedVelocity = Vector3.ProjectOnPlane(moveDirection, _normalVector);
            rigidbody.linearVelocity = _projectedVelocity;

        }

        public void UpdateLocomotionAnimation()
        {
            // Only committed full-body attacks supply their own footwork.
            bool planted = playerAttacker.AttackControlsMovement;
            Vector3 local = planted ? Vector3.zero : myTransform.InverseTransformDirection(GetMovementInput());
            // Crouch speed even while the layer fades in or out, so the gait never races.
            float crouchSpeed = _crouchSpeed * inputManager.moveAmount;
            playerAnimatorHandler.UpdateCrouchPresentation(IsCrouching, local, planted ? 0f : crouchSpeed, Time.deltaTime);
            if (planted)
            {
                playerAnimatorHandler.StopLocomotionAnimation();
                return;
            }

            float speed = GetGroundSpeed();
            float gait = speed <= _walkSpeed ? 0.5f * speed / Mathf.Max(0.01f, _walkSpeed)
                : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(_walkSpeed, _movementSpeed, speed));
            local = local.normalized * gait;
            playerAnimatorHandler.UpdateAnimatorValues(local.z, local.x, WantsSprint);
        }

        private bool IsBuffered(float pressedAt)
        {
            return Time.time - pressedAt <= _inputBufferTime;
        }

        // Lets input cut the recovery tail of an attack, roll or backstep short, so the player isn't locked out
        // of control while the animation finishes settling
        public void HandleActionCancel()
        {
            if (playerStats.isDead || playerManager.isAirborne || _isLanding)
                return;

            Animator _animator = playerAnimatorHandler.animator;

            if (!_animator.GetBool("isInteracting") || _animator.IsInTransition(_overrideLayerIndex))
                return;

            bool _wantsToDodge = IsBuffered(_rollBufferedAt) || IsBuffered(_jumpBufferedAt);
            bool _wantsToMove = inputManager.moveAmount > 0;

            // Attacks commit through the wind-up and swing. Once the swing ends a roll/jump can cut the
            // follow-through, and movement can a moment later. Attack presses chain through the combo window instead.
            if (playerAttacker.CanDodgeCancel)
            {
                if (_wantsToDodge || (_wantsToMove && playerAttacker.CanMoveCancel))
                    CancelCurrentAction();

                return;
            }

            if (!_wantsToDodge && !_wantsToMove && !playerAttacker.HasBufferedAttack)
                return;

            AnimatorStateInfo _state = _animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex);

            if (_state.IsTag("BlockReaction"))
            {
                // Short one-hand clips already fade to Empty 0.1s before the end.
                // Leave at least 0.05s of usable input before that transition.
                float cancelFrom = Mathf.Min(0.75f, 1f - 0.15f / _state.length);
                if (_state.normalizedTime >= cancelFrom)
                {
                    if (IsBuffered(_rollBufferedAt))
                        StartRoll(_bufferedRollDirection, Vector3.zero, 0.1f);
                    else if (_wantsToMove)
                        CancelCurrentAction();
                }
                return;
            }

            foreach (ActionCancelWindow _window in _cancelWindows)
            {
                if (!_state.IsName(_window.stateName) || _state.normalizedTime < _window.cancelFrom)
                    continue;

                CancelCurrentAction();
                return;
            }
        }

        private void CancelCurrentAction()
        {
            float blend = playerAttacker.IsAttacking ? playerAttacker.RecoveryBlendOut : _cancelBlendTime;
            playerAttacker.EndAttack();
            landingCarryVelocity = Vector3.zero;
            playerAnimatorHandler.animator.SetBool("isInvulnerable", false);
            playerAnimatorHandler.PlayTargetAnimation("Empty", false, true, blend);
            playerManager.isInteracting = false;
        }

        public void ClearBufferedJump()
        {
            _jumpBufferedAt = float.NegativeInfinity;
            _bufferedJumpDirection = Vector3.zero;
            _bufferedJumpSpeed = 0f;
            _bufferedJumpHasInput = _bufferedSprintJump = false;
        }

        public void ClearBufferedMovementActions()
        {
            ClearBufferedJump();
            _jumpBufferedAt = _rollBufferedAt = _landingRollRequestTime = float.NegativeInfinity;
            _bufferedRollDirection = _landingRollDirection = Vector3.zero;
            _landingRollHasInput = false;
        }

        private Vector3 CaptureRollDirection(out bool hasInput)
        {
            Vector3 direction = GetMovementInput();
            hasInput = direction.sqrMagnitude >= _rollDirectionDeadZone * _rollDirectionDeadZone;
            // Rolls are requested while guarding: neutral input means camera-forward,
            // not whichever way the previous roll temporarily turned the character.
            return hasInput ? direction.normalized : GetCameraForward();
        }

        private void BufferLandingRoll()
        {
            _landingRollRequestTime = Time.time;
            _landingRollDirection = CaptureRollDirection(out _landingRollHasInput);
        }

        public void EndRollMotion()
        {
            _activeBackstep = false;
            // Do not carry a landing roll's skid into a hit reaction or another
            // action. A newly started heavy landing owns its own carry velocity.
            if (_activeRollDirection.sqrMagnitude > 0f && !_isLanding) landingCarryVelocity = Vector3.zero;
            _activeRollDirection = Vector3.zero;
            _rollStartFrame = -1;
        }

        public bool HasRollIFrames => OwnsRollMotion(out float progress) && progress < _rollMeleeInvulnerability;

        private bool OwnsRollMotion() => OwnsRollMotion(out _);

        private bool OwnsRollMotion(out float progress)
        {
            // The Animator may not have evaluated the crossfade on the first physics tick.
            progress = 0f;
            Animator animator = playerAnimatorHandler.animator;
            if (_activeRollDirection.sqrMagnitude < 0.5f || playerStats.isDead ||
                !animator.enabled || !animator.GetBool("isInteracting")) return false;
            if (Time.frameCount == _rollStartFrame) return true;
            AnimatorStateInfo state = animator.IsInTransition(_overrideLayerIndex)
                ? animator.GetNextAnimatorStateInfo(_overrideLayerIndex)
                : animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex);
            progress = state.normalizedTime;
            return _activeBackstep ? state.IsName("Override.Backstep") : state.IsName("Override.Roll");
        }

        private void FaceActionDirection(Vector3 direction)
        {
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion facing = Quaternion.LookRotation(direction);
            // This Rigidbody is interpolated. Updating only its Transform in Update
            // lets physics briefly restore the PREVIOUS heading while root motion
            // already travels in the new direction. Teleport both rotations together.
            rigidbody.rotation = facing;
            myTransform.rotation = facing;
        }

        private void StartRoll(Vector3 direction, Vector3 carryVelocity, float blendTime)
        {
            if (!TryStandForAction()) return;
            _activeBackstep = _bufferedBackstep && IsBuffered(_rollBufferedAt);
            _bufferedBackstep = false;
            ClearBufferedJump();
            _rollBufferedAt = _jumpBufferedAt = _landingRollRequestTime = float.NegativeInfinity;
            _bufferedRollDirection = _landingRollDirection = Vector3.zero;
            _landingRollHasInput = false;
            playerAttacker.ClearBufferedAttack();
            _activeRollDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (_activeRollDirection.sqrMagnitude < 0.5f) _activeRollDirection = GetCameraForward();
            _rollStartFrame = Time.frameCount;
            moveDirection = _activeRollDirection;
            playerManager.isSprinting = false;
            // Discard the previous roll's velocity before the new animation evaluates.
            // A reversal must not get one extra physics step in the old direction.
            rigidbody.linearVelocity = Vector3.up * (playerManager.isGrounded ? 0f : rigidbody.linearVelocity.y);
            if (_activeBackstep)
            {
                // Retreat along the current facing axis without turning the body around.
                _activeRollDirection = -myTransform.forward;
                moveDirection = _activeRollDirection;
                playerAnimatorHandler.PlayTargetAnimation("Backstep", true, false, blendTime);
            }
            else
            {
                FaceActionDirection(_activeRollDirection);
                playerAnimatorHandler.PlayTargetAnimation("Roll", true, false, blendTime);
            }
            landingCarryVelocity = carryVelocity;
        }

        public Vector3 GetActionRootMotionVelocity(Vector3 deltaPosition, float delta)
        {
            if (delta <= 0f) return Vector3.zero;
            Vector3 planar = Vector3.ProjectOnPlane(deltaPosition, Vector3.up);
            // During a chained crossfade the outgoing pose may still contribute a
            // different root direction. Keep its speed, but use the committed heading.
            Vector3 velocity = OwnsRollMotion() ? _activeRollDirection * (planar.magnitude / delta) : planar / delta;
            return velocity + landingCarryVelocity;
        }

        public void HandleRollingAndSprinting(float delta)
        {
            if (playerStats.isDead) return;
            // In the air a roll press is buffered: touching down shortly after turns the landing into a roll
            if (playerManager.isAirborne)
            {
                if (inputManager.flag_Roll)
                    BufferLandingRoll();

                return;
            }

            // Remember the press, so a roll tapped near the end of another action still comes out
            if (inputManager.flag_Roll)
            {
                _rollBufferedAt = Time.time;
                _bufferedRollDirection = CaptureRollDirection(out _);
                // Capture intent on the press, not when recovery releases the buffer.
                // A mostly lateral stick still rolls; ignore small neutral stick drift.
                _bufferedBackstep = inputManager.GuardDodgeRequested &&
                    (inputManager.moveAmount < _rollDirectionDeadZone ||
                     -inputManager.vertical >= Mathf.Abs(inputManager.horizontal));
            }

            if (!IsBuffered(_rollBufferedAt))
                return;

            // Unless the player is currently interacting
            if (playerAnimatorHandler.animator.GetBool("isInteracting"))
                return;

            // Direction belongs to the press, not to whatever the stick/camera is
            // doing a few frames later when the preceding action releases its lock.
            StartRoll(_bufferedRollDirection, Vector3.zero, 0.1f);
        }

        public void HandleFalling(float delta, Vector3 moveDirection)
        {
            playerManager.isGrounded = false;
            RaycastHit _hit;
            Vector3 _origin = myTransform.position;
            _origin.y += _groundDetectionRayStartPoint;

            // Triggers (pickup interaction spheres etc.) are never walls or ground.
            bool _wallAhead = Physics.Raycast(_origin, myTransform.forward, out _hit, 0.4f, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore);

            if(_wallAhead)
                moveDirection = Vector3.zero;

            if(playerManager.isAirborne)
            {
                _airPeakY = Mathf.Max(_airPeakY, myTransform.position.y);

                rigidbody.AddForce(-Vector3.up * _fallSpeed);
                HandleAirControl(delta);

                // Look ahead along the fall so the legs reach for the ground just before contact
                float _verticalSpeed = rigidbody.linearVelocity.y;
                RaycastHit anticipationHit = default;
                bool _landingSoon = _verticalSpeed < 0 && Physics.Raycast(_origin, -Vector3.up,
                    out anticipationHit, _groundDetectionRayStartPoint - _verticalSpeed * _landAnticipationTime, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore);
                float groundProximity = _landingSoon
                    ? 1f - Mathf.Clamp01(Mathf.Max(0f, anticipationHit.distance - _groundDetectionRayStartPoint) /
                        Mathf.Max(0.001f, -_verticalSpeed * _landAnticipationTime))
                    : 0f;
                playerAnimatorHandler.UpdateAirborneAnimation(_verticalSpeed, _landingSoon, groundProximity);

                if (playerAnimatorHandler.IsStandingJump)
                {
                    // Visual estimate only; this ray never changes grounding, velocity or jump height.
                    // No hit within the probe range is treated as a large drop, not a small hop.
                    const float probeDistance = 30f;
                    bool floorFound = Physics.Raycast(_origin, Vector3.down, out RaycastHit floorHit,
                        probeDistance + _groundDetectionRayStartPoint, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore);
                    float gap = floorFound ? Mathf.Max(0f, floorHit.distance - _groundDetectionRayStartPoint) : probeDistance;
                    float gravity = Mathf.Max(0.01f, _fallSpeed / rigidbody.mass + (rigidbody.useGravity ? -Physics.gravity.y : 0f));
                    float futureRise = Mathf.Max(0f, _verticalSpeed);
                    float predictedPeak = Mathf.Max(_airPeakY, myTransform.position.y + futureRise * futureRise / (2f * gravity));
                    float expectedFallHeight = predictedPeak - myTransform.position.y + gap;
                    float expectedFlightTime = InAirTimer + JumpAnimationRules.RemainingFlightTime(_verticalSpeed, gap, gravity);
                    playerAnimatorHandler.UpdateStandingJumpExtent(expectedFallHeight, expectedFlightTime);
                }

                // Stepping off a ledge keeps the run cycle briefly, so small drops don't snap into the fall pose.
                // Also catches the end of a roll that carried the player off an edge.
                if (!_inAirAnimation && InAirTimer > _fallAnimationDelay && !playerAnimatorHandler.animator.GetBool("isInteracting"))
                {
                    playerAnimatorHandler.SetAirMirror(playerAnimatorHandler.IsRightFootPlanted());
                    playerAnimatorHandler.PlayTargetAnimation("Airborne", true, false, 0.25f);
                    _inAirAnimation = true;
                }
            }

            Vector3 _dir = moveDirection;
            _dir.Normalize();
            _origin = _origin + _dir * _groundDirectionRayDistance;

            _targetPosition = myTransform.position;
            Debug.DrawRay(_origin, -Vector3.up * _minimumDistanceNeededToBeginFall, Color.red, 0.1f, false);

            // Don't look for ground while still rising from a jump, or it would snap us straight back down
            bool _isRising = playerManager.isAirborne && rigidbody.linearVelocity.y > 0;
            bool _groundFound = !_isRising && Physics.Raycast(_origin, -Vector3.up, out _hit, _minimumDistanceNeededToBeginFall, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore);
            bool _justLanded = false;

            // While airborne, only touch down once the feet actually reach the ground this tick,
            // so the landing starts on contact instead of half a metre up and then gliding down
            if(_groundFound && playerManager.isAirborne)
            {
                float _feetToGround = _hit.distance - _groundDetectionRayStartPoint;
                float _fallThisTick = Mathf.Max(0, -rigidbody.linearVelocity.y) * delta;
                _groundFound = _feetToGround <= _fallThisTick + _touchdownTolerance;
            }

            if(_groundFound)
            {
                _normalVector = _hit.normal;
                Vector3 _tp = _hit.point;
                GroundHeight = _tp.y;
                playerManager.isGrounded = true;
                _targetPosition.y = _tp.y;

                if(playerManager.isAirborne)
                {
                    float _fallHeight = _airPeakY - _tp.y;

                    // Vertical speed is absorbed on contact; horizontal momentum carries into the landing
                    Vector3 _landingVelocity = rigidbody.linearVelocity;
                    _landingVelocity.y = 0;
                    rigidbody.linearVelocity = _landingVelocity;

                    if(TryLandingRoll(_landingVelocity))
                    {
                        // Rolled out of the landing - no heavy land or stumble
                    }

                    else if(_fallHeight > _minLandHeight)
                    {
                        BeginLanding(_fallHeight, _landingVelocity);
                    }

                    else if(_inAirAnimation)
                    {
                        // Blend straight back into locomotion without locking movement
                        playerAnimatorHandler.FinishJumpAnimation();
                    }

                    _inAirAnimation = false;
                    InAirTimer = 0;
                    playerManager.isAirborne = false;
                    _justLanded = true;
                }
            }

            else if(playerManager.isAirborne == false)
            {
                // Stepped off a ledge: keep our momentum, but don't get launched off the top of a slope
                Vector3 _vel = rigidbody.linearVelocity;
                _vel.y = Mathf.Min(_vel.y, 0);
                rigidbody.linearVelocity = _vel;
                BecomeAirborne();
            }

            // An attack step needs exact support, not a damped correction that
            // loses a little height to gravity every fixed step. Only snap when
            // THIS ground probe succeeded, so walking off an edge still falls.
            bool groundedAttack = _groundFound && playerAttacker.AttackControlsMovement;
            if(_justLanded || groundedAttack)
            {
                myTransform.position = _targetPosition;
            }

            else if(playerManager.isInteracting || inputManager.moveAmount > 0)
            {
                myTransform.position = Vector3.Lerp(myTransform.position, _targetPosition, Time.deltaTime / 0.1f);
            }

            else
            {
                myTransform.position = _targetPosition;
            }
        }
        [Header("Loose Objects")]
        [Tooltip("Fastest the player can shove an item or body aside (m/s)")]
        [Min(0f)] [SerializeField] private float _looseObjectMaxPushSpeed = 6f;
        private readonly Collider[] _looseHits = new Collider[24];

        // Items and bodies move out of the player's way; nothing pushes back, because the
        // player's capsules exclude the Loose Object layer and its ground/wall checks skip it.
        // The query reaches the feet, since the floating capsule doesn't touch things on the floor.
        public void PushLooseObjects(float delta)
        {
            int mask = LooseObject.Mask;
            if (mask == 0 || characterCollider == null || !characterCollider.enabled) return;
            Transform capsuleTransform = characterCollider.transform;
            Vector3 scale = capsuleTransform.lossyScale;
            float radius = characterCollider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            Vector3 basePosition = myTransform.position;
            Vector3 bottom = basePosition + Vector3.up * (radius + 0.02f);
            Vector3 top = capsuleTransform.TransformPoint(characterCollider.center +
                Vector3.up * (characterCollider.height * 0.5f - characterCollider.radius));
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _looseHits, mask, QueryTriggerInteraction.Ignore);
            Vector3 playerVelocity = Vector3.ProjectOnPlane(rigidbody.linearVelocity, Vector3.up);
            float step = Mathf.Max(delta, 0.001f);
            for (int i = 0; i < count; i++)
            {
                Collider other = _looseHits[i];
                Rigidbody body = other.attachedRigidbody;
                if (body == null || body.isKinematic || body.transform.IsChildOf(myTransform)) continue;
                Vector3 axis = new Vector3(basePosition.x, Mathf.Clamp(other.bounds.center.y, bottom.y, top.y), basePosition.z);
                Vector3 away = Vector3.ProjectOnPlane(other.ClosestPoint(axis) - axis, Vector3.up);
                float depth = Mathf.Max(0f, radius - away.magnitude);
                // Centre inside the object: push along the player's travel, else straight out.
                if (away.sqrMagnitude < 0.000001f)
                {
                    away = playerVelocity.sqrMagnitude > 0.0001f ? playerVelocity
                        : Vector3.ProjectOnPlane(body.worldCenterOfMass - basePosition, Vector3.up);
                    depth = radius;
                }
                if (away.sqrMagnitude < 0.000001f) away = myTransform.forward;
                Vector3 direction = away.normalized;
                // Objects squarely in the path get knocked aside instead of being bulldozed
                // ahead of the player for the whole walk.
                if (playerVelocity.sqrMagnitude > 0.0001f)
                {
                    Vector3 travel = playerVelocity.normalized;
                    if (Vector3.Dot(direction, travel) > 0.5f)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, travel);
                        if (Vector3.Dot(body.worldCenterOfMass - basePosition, side) < 0f) side = -side;
                        direction = (direction * 0.5f + side).normalized;
                    }
                }
                float target = Mathf.Min(_looseObjectMaxPushSpeed,
                    Mathf.Max(0f, Vector3.Dot(playerVelocity, direction)) + 0.5f * depth / step);
                float current = Vector3.Dot(body.linearVelocity, direction);
                if (current < target) body.AddForce(direction * (target - current), ForceMode.VelocityChange);
            }
        }

        private void BecomeAirborne()
        {
            Vector3 _horizontal = rigidbody.linearVelocity;
            _horizontal.y = 0;

            _airborneSpeedCap = _horizontal.magnitude;
            _airPeakY = myTransform.position.y;
            _rollBufferedAt = float.NegativeInfinity;
            InAirTimer = 0;
            playerManager.isAirborne = true;
            playerManager.isGrounded = false;
        }

        private void HandleAirControl(float delta)
        {
            Vector3 _velocity = rigidbody.linearVelocity;
            Vector3 _horizontal = new Vector3(_velocity.x, 0, _velocity.z);

            if (inputManager.moveAmount > 0)
            {
                Vector3 _input = GetMovementInput();

                // Probe along the STEERING direction, never the facing: turning in the air
                // must not block or change momentum. Only steering into a wall is refused.
                Vector3 _probeOrigin = myTransform.position + Vector3.up * _groundDetectionRayStartPoint;
                bool _wallAhead = _input.sqrMagnitude > 0.0001f &&
                    Physics.Raycast(_probeOrigin, _input.normalized, 0.4f, _ignoreForGroundCheck, QueryTriggerInteraction.Ignore);

                // Steering can redirect momentum, but not build more than the player left the ground with
                if (!_wallAhead)
                {
                    _horizontal += _input * _airControl * delta;
                    _horizontal = Vector3.ClampMagnitude(_horizontal, Mathf.Max(_airborneSpeedCap, _walkSpeed));
                }
            }

            _velocity.x = _horizontal.x;
            _velocity.z = _horizontal.z;
            _velocity.y = Mathf.Max(_velocity.y, -_maxFallSpeed);
            rigidbody.linearVelocity = _velocity;
        }

        private void BeginLanding(float fallHeight, Vector3 impactVelocity)
        {
            float _heightSeverity = Mathf.InverseLerp(_minLandHeight, _heavyLandHeight, fallHeight);

            // The legs can absorb less horizontal momentum the harder the vertical impact.
            // Whatever speed is left over is what knocks the player off balance.
            float _impactSpeed = impactVelocity.magnitude;
            float _absorbableSpeed = Mathf.Lerp(_stumbleSpeedLightFall, _stumbleSpeedHeavyFall, _heightSeverity);
            float _excessSpeed = Mathf.Max(0, _impactSpeed - _absorbableSpeed);
            float _imbalance = Mathf.Clamp01(_excessSpeed / _stumbleSpeedRange);

            // Higher falls and bigger stumbles both play more of the landing before control returns
            float _severity = Mathf.Max(_heightSeverity, _imbalance);
            _landExitPortion = Mathf.Lerp(_landPortionLight, _landPortionHeavy, _severity);
            _landElapsed = 0;
            _isLanding = true;
            _landingImpactVelocity = impactVelocity;

            _stumbleAmount = _imbalance;
            _stumbleTime = 0;
            _stumbleDuration = _stumbleMaxDuration * Mathf.Lerp(0.5f, 1f, _imbalance);
            _stumbleDirection = _impactSpeed > 0.01f ? impactVelocity / _impactSpeed : myTransform.forward;
            landingCarryVelocity = _stumbleDirection * _excessSpeed;

            playerAnimatorHandler.PlayTargetAnimation("Land", true);

            Debug.Log($"Land: height {fallHeight:F1}m, speed {_impactSpeed:F1}m/s, imbalance {_imbalance:F2}, portion {_landExitPortion:F2}");
        }

        // Converts a landing into a roll if roll was pressed in the buffer window. Returns false if no roll happened.
        private bool TryLandingRoll(Vector3 landingVelocity)
        {
            bool _requested = Time.time - _landingRollRequestTime <= _landingRollWindow;
            _landingRollRequestTime = float.NegativeInfinity;

            if (!_requested)
                return false;

            Vector3 horizontal = Vector3.ProjectOnPlane(landingVelocity, Vector3.up);
            // Explicit input wins. Momentum is a fallback only for neutral landing
            // rolls, and only its component along the chosen direction is carried.
            Vector3 direction = _landingRollHasInput ? _landingRollDirection
                : horizontal.sqrMagnitude >= 0.25f ? horizontal.normalized : _landingRollDirection;
            if (direction.sqrMagnitude < 0.5f) direction = GetCameraForward();
            Vector3 carry = direction * Mathf.Max(0f, Vector3.Dot(horizontal, direction)) * _landingRollMomentumKeep;
            _bufferedBackstep = false;
            StartRoll(direction, carry, 0.1f);
            _isLanding = false;
            _stumbleAmount = 0;

            Debug.Log($"Landing roll: speed {landingVelocity.magnitude:F1}m/s");
            return true;
        }

        public void InterruptLandingRecovery()
        {
            if (!_isLanding) return;
            _isLanding = false;
            _stumbleAmount = 0f;
            landingCarryVelocity = Vector3.zero;
            _landingRollRequestTime = float.NegativeInfinity;
        }

        public void HandleLandingRecovery(float delta)
        {
            // A stale landing latch must never turn a jump during a hit reaction,
            // death or a new fall into a roll. Other actions clear it on entry too.
            if (_isLanding && (playerStats.isDead || playerManager.isAirborne))
            {
                InterruptLandingRecovery();
                return;
            }
            // Momentum carried through a landing bleeds off, and ends with the action that carried it
            if (landingCarryVelocity != Vector3.zero)
            {
                landingCarryVelocity *= Mathf.Exp(-_stumbleSkidDamping * delta);

                if (!playerAnimatorHandler.animator.GetBool("isInteracting"))
                    landingCarryVelocity = Vector3.zero;
            }

            // The stumble runs on its own clock so the wobble eases out naturally, even after control returns
            if (_stumbleAmount > 0)
            {
                _stumbleTime += delta;

                if (_stumbleTime >= _stumbleDuration)
                    _stumbleAmount = 0;
            }

            if (!_isLanding)
                return;

            _landElapsed += delta;

            // Only a fresh press in the existing hard-landing roll window treats
            // jump as roll. Airborne/ordinary jump buffers keep their normal meaning.
            if (_landElapsed <= _landingRollLateGrace && (inputManager.flag_Roll || inputManager.input_Jump))
            {
                if (inputManager.input_Jump)
                {
                    // Consume the recovery input so it cannot queue a second jump.
                    inputManager.input_Jump = false;
                    _jumpBufferedAt = float.NegativeInfinity;
                    ClearBufferedJump();
                }
                BufferLandingRoll();

                if (TryLandingRoll(_landingImpactVelocity))
                {
                    // One recovery action, even when both keys or older buffers exist.
                    inputManager.flag_Roll = false;
                    inputManager.input_Jump = false;
                    _rollBufferedAt = _jumpBufferedAt = float.NegativeInfinity;
                    return;
                }
            }

            Animator _animator = playerAnimatorHandler.animator;
            bool _inTransition = _animator.IsInTransition(_overrideLayerIndex);
            AnimatorStateInfo _current = _animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex);
            AnimatorStateInfo _next = _animator.GetNextAnimatorStateInfo(_overrideLayerIndex);

            // Still cross-fading into the landing
            if (_inTransition && _next.IsName("Land"))
                return;

            if (!_inTransition && _current.IsName("Land"))
            {
                if (_current.normalizedTime < _landExitPortion)
                    return;

                // Played enough of the landing for this fall - blend back into locomotion
                _isLanding = false;
                landingCarryVelocity = Vector3.zero;
                playerAnimatorHandler.PlayTargetAnimation("Empty", false, true, _landBlendOut);
                playerManager.isInteracting = false;
                return;
            }

            // The animator may not have picked up the CrossFade yet
            if (_landElapsed < 0.25f)
                return;

            // Something else (e.g. taking a hit) replaced the landing
            _isLanding = false;
            _stumbleAmount = 0;
            landingCarryVelocity = Vector3.zero;
        }

        // Upper-body lean applied on top of the animation while the player is off balance
        public bool GetStumblePose(out Vector3 leanAxis, out float leanAngle, out Vector3 swayAxis, out float swayAngle)
        {
            leanAxis = Vector3.Cross(Vector3.up, _stumbleDirection);
            swayAxis = _stumbleDirection;
            leanAngle = 0;
            swayAngle = 0;

            if (_stumbleAmount <= 0)
                return false;

            // Snap forward on impact, then ease back upright over the stumble
            const float _attack = 0.12f;
            float _envelope = _stumbleTime < _attack
                ? _stumbleTime / _attack
                : 1f - Mathf.SmoothStep(0f, 1f, (_stumbleTime - _attack) / (_stumbleDuration - _attack));

            leanAngle = _stumbleMaxLean * _stumbleAmount * _envelope;
            swayAngle = _stumbleMaxSway * _stumbleAmount * _envelope * Mathf.Sin(_stumbleTime * 2f * Mathf.PI * _stumbleSwayFrequency);
            return true;
        }
        
        private JumpVariant ChooseJumpVariant(bool rightFootPlanted)
        {
            if (_jumpVariants.Count == 0)
                return new JumpVariant { stateName = "Jump", rightFootTakeoff = false };

            // Take off from whichever foot is on the ground so the legs don't pop
            List<JumpVariant> _candidates = _jumpVariants.FindAll(v => v.rightFootTakeoff == rightFootPlanted);

            if (_candidates.Count == 0)
                _candidates = new List<JumpVariant>(_jumpVariants);

            if (_candidates.Count > 1)
                _candidates.RemoveAll(v => v.stateName == _lastJumpState);

            JumpVariant _choice = _candidates[Random.Range(0, _candidates.Count)];
            _lastJumpState = _choice.stateName;
            return _choice;
        }

        public void HandleJumping()
        {
            if (playerStats.isDead) return;
            // Remember the press, so a jump tapped just before touchdown or near the end of a roll still comes out
            if (inputManager.input_Jump)
            {
                _jumpBufferedAt = Time.time;
                _bufferedJumpDirection = CaptureRollDirection(out _bufferedJumpHasInput);
                float currentSpeed = Vector3.ProjectOnPlane(rigidbody.linearVelocity, Vector3.up).magnitude;
                _bufferedSprintJump = JumpAnimationRules.UseSprintJump(WantsSprint, currentSpeed, _sprintSpeed);
                _bufferedJumpSpeed = GetGroundSpeed();
                // Pressing sprint at rest must not turn an ordinary hop into the
                // approved full-speed sprint jump before sprint speed is reached.
                if (!_bufferedSprintJump) _bufferedJumpSpeed = Mathf.Min(_bufferedJumpSpeed, _movementSpeed);
            }

            if (!IsBuffered(_jumpBufferedAt))
                return;

            // Unless the player is currently interacting or already in the air.
            // Read the animator directly so a roll started earlier this frame blocks the jump.
            if (playerAnimatorHandler.animator.GetBool("isInteracting") || playerManager.isAirborne)
                return;

            // Latch directional input with the request, just like rolling. A neutral
            // jump retains existing momentum; turning the camera alone never redirects it.
            if (!TryStandForAction()) return;
            Vector3 horizontalVelocity = _bufferedJumpHasInput
                ? _bufferedJumpDirection * _bufferedJumpSpeed
                : Vector3.ProjectOnPlane(rigidbody.linearVelocity, Vector3.up);
            bool sprintJump = _bufferedSprintJump &&
                JumpAnimationRules.UseSprintJump(true, horizontalVelocity.magnitude, _sprintSpeed);
            ClearBufferedJump();
            playerAttacker.ClearBufferedAttack();

            moveDirection = horizontalVelocity;

            float _gravity = _fallSpeed / rigidbody.mass + (rigidbody.useGravity ? -Physics.gravity.y : 0);
            float _launchSpeed = Mathf.Sqrt(2 * _gravity * _jumpHeight);

            // Strafing keeps camera-facing rotation through takeoff. Facing the travel
            // vector here would turn a backpedal 180 degrees before air rotation resumes.
            if (!isStrafing || WantsSprint)
                FaceActionDirection(horizontalVelocity);

            // Latch the style at takeoff. Releasing sprint or steering in flight must not
            // swap clips mid-jump. The existing sprint animation/variation is unchanged.
            if (sprintJump)
            {
                JumpVariant _variant = ChooseJumpVariant(playerAnimatorHandler.IsRightFootPlanted());
                float _playbackSpeed = Random.Range(_jumpPlaybackSpeedRange.x, _jumpPlaybackSpeedRange.y);
                playerAnimatorHandler.PlayJump(_variant.stateName, _variant.rightFootTakeoff, _playbackSpeed);
            }
            else
            {
                bool running = JumpAnimationRules.UseRunningJump(horizontalVelocity.magnitude, _walkSpeed);
                playerAnimatorHandler.PlayStandingJump(_launchSpeed, _gravity, running);
            }
            _inAirAnimation = true;

            // Launch: use the captured directional request (or neutral momentum) and add vertical speed
            // under the same gravity applied while airborne (Unity gravity + HandleFalling's down force)
            Vector3 _jumpVelocity = horizontalVelocity;
            _jumpVelocity.y = _launchSpeed;
            rigidbody.linearVelocity = _jumpVelocity;

            BecomeAirborne();

        }
        #endregion
    }
}
