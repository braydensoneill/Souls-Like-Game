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
        private CameraManager cameraManager;
        private InputManager inputManager;
        [HideInInspector] public Transform myTransform;
        [HideInInspector] public PlayerAnimatorHandler playerAnimatorHandler;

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

        [Header("Airborne")]
        [Tooltip("Seconds after stepping off a ledge before the Fall animation kicks in, so small drops keep the run cycle")]
        [SerializeField] private float _fallAnimationDelay = 0.15f;
        [Tooltip("How quickly input can steer the player while airborne (m/s per second)")]
        [SerializeField] private float _airControl = 6f;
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
        [Tooltip("Seconds after a hard touchdown that a roll press can still turn the landing into a roll")]
        [SerializeField] private float _landingRollLateGrace = 0.15f;
        [Tooltip("Fraction of the landing speed the roll carries forward on top of its own motion")]
        [Range(0, 1)] [SerializeField] private float _landingRollMomentumKeep = 0.4f;
        private float _landingRollRequestTime = float.NegativeInfinity;
        private Vector3 _landingImpactVelocity;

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

        [Header("Stamina Costs")]
        [SerializeField] private float rollStaminaCost = 20;
        [SerializeField] private float backstepStaminaCost = 15;
        [SerializeField] private float jumpStaminaCost = 15;
        [SerializeField] private float landingRollStaminaCost = 15;
        [SerializeField] private float sprintCost = 50; // per second

        [Header("Character Collision")]
        public CapsuleCollider characterCollider;
        public CapsuleCollider characterCollisionBlockerCollider;

        private void Awake()
        {
            cameraManager = FindObjectOfType<CameraManager>();
            playerManager = GetComponent<PlayerManager>();
            playerStats = GetComponent<PlayerStats>();
            rigidbody = GetComponent<Rigidbody>();
            inputManager = GetComponent<InputManager>();
            playerAnimatorHandler = GetComponentInChildren<PlayerAnimatorHandler>();
        }

        // Start is called before the first frame update
        void Start()
        {
            cameraObject = Camera.main.transform;
            myTransform = transform;

            playerAnimatorHandler.Initialise();
            _overrideLayerIndex = playerAnimatorHandler.animator.GetLayerIndex("Override");

            playerManager.isGrounded = true;
            _ignoreForGroundCheck = ~(1 << 8 | 1 << 11);
            Physics.IgnoreCollision(characterCollider, characterCollisionBlockerCollider, true);
        }

        #region Movement
        Vector3 _normalVector;
        Vector3 _targetPosition;

        public void HandleRotation(float _delta)
        {
            if (playerAnimatorHandler.canRotate)
            {
                // Check if the player is currently locked on to a target
                if (inputManager.flag_LockOn)
                {
                    // Sprinting while locked on
                    if (inputManager.flag_Sprint)
                    {
                        Vector3 targetDirection = Vector3.zero;
                        targetDirection = cameraManager.cameraTransform.forward * inputManager.vertical;
                        targetDirection += cameraManager.cameraTransform.right * inputManager.horizontal;
                        targetDirection.Normalize();
                        targetDirection.y = 0;

                        if (targetDirection == Vector3.zero)
                        {
                            targetDirection = transform.forward;
                        }

                        Quaternion tr = Quaternion.LookRotation(targetDirection);
                        Quaternion targetRotation = Quaternion.Slerp(transform.rotation, tr, _rotationSpeed * Time.deltaTime);

                        transform.rotation = targetRotation;
                    }

                    // Not sprinting or rolling while locked on
                    else
                    {
                        Vector3 rotationDirection = moveDirection;
                        rotationDirection = cameraManager.currentLockOnTarget.transform.position - transform.position;
                        rotationDirection.y = 0;
                        rotationDirection.Normalize();
                        Quaternion tr = Quaternion.LookRotation(rotationDirection);
                        Quaternion targetRotation = Quaternion.Slerp(transform.rotation, tr, _rotationSpeed * Time.deltaTime);
                        transform.rotation = targetRotation;
                    }
                }

                // Check if the player is NOT currently locked on to a target
                else
                {
                    Vector3 _targetDir = Vector3.zero;
                    float _moveOverride = inputManager.moveAmount;

                    _targetDir = cameraObject.forward * inputManager.vertical;
                    _targetDir += cameraObject.right * inputManager.horizontal;

                    _targetDir.Normalize();
                    _targetDir.y = 0;

                    if (_targetDir == Vector3.zero)
                        _targetDir = myTransform.forward;

                    float _rs = _rotationSpeed;

                    Quaternion _tr = Quaternion.LookRotation(_targetDir);
                    Quaternion _targetRotation = Quaternion.Slerp(myTransform.rotation, _tr, _rs * _delta);

                    myTransform.rotation = _targetRotation;
                }
            }
        }

        public void HandleMovement(float delta)
        {
            // Read the animator directly: playerManager.isInteracting is only refreshed in Update,
            // so it lags behind an action (roll/jump) started earlier this frame.
            // In the air, HandleFalling owns the rigidbody.
            if (playerAnimatorHandler.animator.GetBool("isInteracting") || playerManager.isAirborne)
            {
                // Keep the locomotion blend tracking the stick underneath the action, so control returns
                // straight into the right walk/run cycle instead of catching up from a stale pose
                UpdateLocomotionAnimation(inputManager.flag_Sprint && inputManager.moveAmount > 0.5f);
                return;
            }

            moveDirection = cameraObject.forward * inputManager.vertical;
            moveDirection += cameraObject.right * inputManager.horizontal;
            moveDirection.Normalize();
            moveDirection.y = 0;

            float speed = _movementSpeed;

            if (inputManager.moveAmount < 0.5)
            {
                moveDirection *= _walkSpeed;
                playerManager.isSprinting = false;
            }

            else if (inputManager.flag_Sprint && inputManager.moveAmount > 0.5)
            {
                speed = _sprintSpeed;
                playerManager.isSprinting = true;
                moveDirection *= speed;

                // Sprinting only costs stamina in combat
                if (playerManager.isInCombat)
                    playerStats.TakeStaminaDamage(sprintCost * delta);
            }

            else
            {
                moveDirection *= speed;
                playerManager.isSprinting = false;
            }

            Vector3 _projectedVelocity = Vector3.ProjectOnPlane(moveDirection, _normalVector);
            rigidbody.linearVelocity = _projectedVelocity;

            UpdateLocomotionAnimation(playerManager.isSprinting);
        }

        private void UpdateLocomotionAnimation(bool isSprinting)
        {
            if (inputManager.flag_LockOn && inputManager.flag_Sprint == false)
                playerAnimatorHandler.UpdateAnimatorValues(inputManager.vertical, inputManager.horizontal, isSprinting);

            else
                playerAnimatorHandler.UpdateAnimatorValues(inputManager.moveAmount, 0, isSprinting);
        }

        private bool IsBuffered(float pressedAt)
        {
            return Time.time - pressedAt <= _inputBufferTime;
        }

        // Lets input cut the recovery tail of a roll/backstep short, so the player isn't locked out
        // of control while the animation finishes settling
        public void HandleActionCancel()
        {
            if (playerManager.isAirborne || _isLanding)
                return;

            Animator _animator = playerAnimatorHandler.animator;

            if (!_animator.GetBool("isInteracting") || _animator.IsInTransition(_overrideLayerIndex))
                return;

            bool _wantsToAct = inputManager.moveAmount > 0 || IsBuffered(_rollBufferedAt) || IsBuffered(_jumpBufferedAt);

            if (!_wantsToAct)
                return;

            AnimatorStateInfo _state = _animator.GetCurrentAnimatorStateInfo(_overrideLayerIndex);

            foreach (ActionCancelWindow _window in _cancelWindows)
            {
                if (!_state.IsName(_window.stateName) || _state.normalizedTime < _window.cancelFrom)
                    continue;

                landingCarryVelocity = Vector3.zero;
                _animator.SetBool("isInvulnerable", false);
                playerAnimatorHandler.PlayTargetAnimation("Empty", false, true, _cancelBlendTime);
                playerManager.isInteracting = false;
                return;
            }
        }

        public void HandleRollingAndSprinting(float delta)
        {
            // In the air a roll press is buffered: touching down shortly after turns the landing into a roll
            if (playerManager.isAirborne)
            {
                if (inputManager.flag_Roll)
                    _landingRollRequestTime = Time.time;

                return;
            }

            // Remember the press, so a roll tapped near the end of another action still comes out
            if (inputManager.flag_Roll)
                _rollBufferedAt = Time.time;

            if (!IsBuffered(_rollBufferedAt))
                return;

            // Unless the player is currently interacting
            if (playerAnimatorHandler.animator.GetBool("isInteracting"))
                return;

            // Unless the player has insufficient stamina
            if (playerStats.stamina_Current <= 0)
                return;

            _rollBufferedAt = float.NegativeInfinity;

            moveDirection = cameraObject.forward * inputManager.vertical;
            moveDirection += cameraObject.right * inputManager.horizontal;
            moveDirection.y = 0;

            if(inputManager.moveAmount > 0 && moveDirection.sqrMagnitude > 0.0001f)
            {
                playerAnimatorHandler.PlayTargetAnimation("Roll", true);
                Quaternion _rollRotation = Quaternion.LookRotation(moveDirection);
                myTransform.rotation = _rollRotation;
                playerStats.TakeStaminaDamage(rollStaminaCost);
            }

            else
            {
                playerAnimatorHandler.PlayTargetAnimation("Backstep", true);
                playerStats.TakeStaminaDamage(backstepStaminaCost);
            }
        }

        public void HandleFalling(float delta, Vector3 moveDirection)
        {
            playerManager.isGrounded = false;
            RaycastHit _hit;
            Vector3 _origin = myTransform.position;
            _origin.y += _groundDetectionRayStartPoint;

            bool _wallAhead = Physics.Raycast(_origin, myTransform.forward, out _hit, 0.4f, _ignoreForGroundCheck);

            if(_wallAhead)
                moveDirection = Vector3.zero;

            if(playerManager.isAirborne)
            {
                _airPeakY = Mathf.Max(_airPeakY, myTransform.position.y);

                rigidbody.AddForce(-Vector3.up * _fallSpeed);
                HandleAirControl(delta, _wallAhead);

                // Look ahead along the fall so the legs reach for the ground just before contact
                float _verticalSpeed = rigidbody.linearVelocity.y;
                bool _landingSoon = _verticalSpeed < 0 && Physics.Raycast(_origin, -Vector3.up,
                    _groundDetectionRayStartPoint - _verticalSpeed * _landAnticipationTime, _ignoreForGroundCheck);
                playerAnimatorHandler.UpdateAirborneAnimation(_verticalSpeed, _landingSoon);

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
            bool _groundFound = !_isRising && Physics.Raycast(_origin, -Vector3.up, out _hit, _minimumDistanceNeededToBeginFall, _ignoreForGroundCheck);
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
                        playerAnimatorHandler.PlayTargetAnimation("Empty", false, true);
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

            if(_justLanded)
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

        private void HandleAirControl(float delta, bool wallAhead)
        {
            Vector3 _velocity = rigidbody.linearVelocity;
            Vector3 _horizontal = new Vector3(_velocity.x, 0, _velocity.z);

            if (!wallAhead && inputManager.moveAmount > 0)
            {
                Vector3 _input = cameraObject.forward * inputManager.vertical + cameraObject.right * inputManager.horizontal;
                _input.y = 0;
                _input = _input.normalized * inputManager.moveAmount;

                // Steering can redirect momentum, but not build more than the player left the ground with
                _horizontal += _input * _airControl * delta;
                _horizontal = Vector3.ClampMagnitude(_horizontal, Mathf.Max(_airborneSpeedCap, _walkSpeed));
            }

            // Face the direction of travel
            if (_horizontal.sqrMagnitude > 0.25f)
            {
                Quaternion _travelRotation = Quaternion.LookRotation(_horizontal);
                myTransform.rotation = Quaternion.Slerp(myTransform.rotation, _travelRotation, _rotationSpeed * 0.5f * delta);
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

            if (!_requested || playerStats.stamina_Current <= 0)
                return false;

            // Roll the way we're travelling; fall back to the stick, then to where we're facing
            Vector3 _direction = landingVelocity;

            if (_direction.sqrMagnitude < 0.25f)
                _direction = cameraObject.forward * inputManager.vertical + cameraObject.right * inputManager.horizontal;

            _direction.y = 0;

            if (_direction.sqrMagnitude < 0.0001f)
                _direction = myTransform.forward;

            _direction.Normalize();
            myTransform.rotation = Quaternion.LookRotation(_direction);

            playerAnimatorHandler.PlayTargetAnimation("Roll", true, false, 0.1f);
            playerStats.TakeStaminaDamage(landingRollStaminaCost);

            // Keep part of the landing speed so the roll carries the momentum instead of resetting to roll speed
            landingCarryVelocity = _direction * landingVelocity.magnitude * _landingRollMomentumKeep;
            _isLanding = false;
            _stumbleAmount = 0;

            Debug.Log($"Landing roll: speed {landingVelocity.magnitude:F1}m/s");
            return true;
        }

        public void HandleLandingRecovery(float delta)
        {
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

            // A roll pressed just after a hard touchdown can still turn the landing into a roll
            if (_landElapsed <= _landingRollLateGrace && inputManager.flag_Roll)
            {
                _landingRollRequestTime = Time.time;

                if (TryLandingRoll(_landingImpactVelocity))
                {
                    // Consumed by the landing roll, so it isn't buffered into a second roll
                    inputManager.flag_Roll = false;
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
            // Remember the press, so a jump tapped just before touchdown or near the end of a roll still comes out
            if (inputManager.input_Jump)
                _jumpBufferedAt = Time.time;

            if (!IsBuffered(_jumpBufferedAt))
                return;

            // Unless the player is currently interacting or already in the air.
            // Read the animator directly so a roll started earlier this frame blocks the jump.
            if (playerAnimatorHandler.animator.GetBool("isInteracting") || playerManager.isAirborne)
                return;

            // Unless the player has insufficient stamina (jumping is free out of combat)
            if (playerManager.isInCombat && playerStats.stamina_Current <= 0)
                return;

            _jumpBufferedAt = float.NegativeInfinity;

            // Direction XZ - toward the stick, or straight up when standing still
            moveDirection = cameraObject.forward * inputManager.vertical * inputManager.moveAmount;
            moveDirection += cameraObject.right * inputManager.horizontal * inputManager.moveAmount;
            moveDirection.y = 0;

            // Animations
            JumpVariant _variant = ChooseJumpVariant(playerAnimatorHandler.IsRightFootPlanted());
            float _playbackSpeed = Random.Range(_jumpPlaybackSpeedRange.x, _jumpPlaybackSpeedRange.y);
            // The airborne pose comes from the left-foot Jump clip, so mirror it for right-foot takeoffs
            playerAnimatorHandler.PlayJump(_variant.stateName, _variant.rightFootTakeoff, _playbackSpeed);
            _inAirAnimation = true;

            // Rotation
            if (moveDirection.sqrMagnitude > 0.0001f)
                myTransform.rotation = Quaternion.LookRotation(moveDirection);

            // Launch: keep current ground momentum, add the vertical speed needed to reach _jumpHeight
            // under the same gravity applied while airborne (Unity gravity + HandleFalling's down force)
            float _gravity = _fallSpeed / rigidbody.mass + (rigidbody.useGravity ? -Physics.gravity.y : 0);
            Vector3 _jumpVelocity = rigidbody.linearVelocity;
            _jumpVelocity.y = Mathf.Sqrt(2 * _gravity * _jumpHeight);
            rigidbody.linearVelocity = _jumpVelocity;

            BecomeAirborne();

            if (playerManager.isInCombat)
                playerStats.TakeStaminaDamage(jumpStaminaCost);
        }
        #endregion
    }
}
