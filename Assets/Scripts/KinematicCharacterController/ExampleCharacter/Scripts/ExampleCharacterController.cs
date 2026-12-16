using System.Collections.Generic;
using UnityEngine;

namespace KinematicCharacterController.Examples
{
    public enum CharacterState
    {
        Default,
        Climbing,
        Sliding,
        WallRunning,
        Crawling
    }

    public enum OrientationMethod
    {
        TowardsCamera,
        TowardsMovement,
    }

    public struct PlayerCharacterInputs
    {
        public float MoveAxisForward;
        public float MoveAxisRight;
        public Quaternion CameraRotation;
        public bool JumpDown;
        public bool JumpHeld;
        public bool CrouchDown;
        public bool CrouchUp;
        public bool LeftHand;
        public bool RightHand;
        public bool LeftHandDown;
        public bool RightHandDown;
        public bool SprintDown;
    }

    public struct AICharacterInputs
    {
        public Vector3 MoveVector;
        public Vector3 LookVector;
    }

    public enum BonusOrientationMethod
    {
        None,
        TowardsGravity,
        TowardsGroundSlopeAndGravity,
    }

    public partial class ExampleCharacterController : MonoBehaviour, ICharacterController
    {
        public KinematicCharacterMotor Motor;
        public Camera playerCamera;
        public PlayerCharacter playerCharacter;

        [Header("Hands")]
        public Hand leftHand;
        public Hand rightHand;
        public HandController LeftHandController;
        public HandController RightHandController;

        [Header("Momentum System")]
        [Tooltip("Current horizontal speed in m/s. Display only: it is written by the HUD update and does not drive movement.")]
        public float currentSpeed;
        [Tooltip("How fast (m/s per second) grounded horizontal speed above sprint speed bleeds off while movement input is held. Releasing input still stops the player quickly.")]
        public float momentumDecayRate = 0.5f;
        public float maxMomentumSpeed = 25f;

        [Header("Stable Movement")]
        // public float MaxStableMoveSpeed = 10f; // Depricated
        [Tooltip("How quickly ground steering turns your direction while above sprint speed with input held. Higher = snappier.")]
        public float StableMovementSharpness = 15f;
        [Tooltip("Walking ground friction. Each second, speed drops by (this x current speed), so higher = stops faster when you release input. Only applies when no input is held, or while below sprint speed.")]
        public float WalkFriction = 8f;
        [Tooltip("Below this speed (m/s), friction acts as if you were going this fast, so low speeds come to a complete stop instead of decaying forever.")]
        public float WalkStopSpeed = 2f;
        [Tooltip("Walking acceleration towards sprint/crawl speed. The rate is this x target speed (m/s^2). It must beat WalkFriction or you will not reach full speed.")]
        public float WalkAcceleration = 10f;
        [Tooltip("How quickly the character model rotates to face the look direction. Higher = snappier.")]
        public float OrientationSharpness = 10f;
        public OrientationMethod OrientationMethod = OrientationMethod.TowardsCamera;

        [Header("Air Movement")]
        // public float MaxAirMoveSpeed = 15f; //DEPRICATED
        [Tooltip("Air control strength in m/s^2. Below sprint speed it accelerates you towards sprint speed. Above sprint speed it sets how fast input can turn (redirect) your momentum without adding speed.")]
        public float AirAccelerationSpeed = 15f;
        // public float AirStrafeMultiplier = 1.5f; // DEPRICATED?
        [Tooltip("Legacy air drag. Air movement currently applies no drag, so horizontal momentum is fully preserved.")] // used in climbing??
        public float Drag = 0.1f;
        [Tooltip("While crouching in the air, holding A/D steers the travel direction towards this many degrees left/right of the view direction.")]
        [Range(0f, 90f)] public float CrouchAirMaxAngle = 30f;
        [Tooltip("Top speed (degrees per second) the travel direction can rotate at while crouched in the air.")]
        public float CrouchAirMaxTurnRate = 300f;
        [Tooltip("How fast (degrees per second^2) the turn speed ramps up and down. Lower = floatier/slower to start, stop and reverse.")]
        public float CrouchAirTurnAcceleration = 1200f;
        [Tooltip("How strongly the turn speed is pulled towards the target angle. Higher = holds full speed until closer to the target, lower = starts easing off earlier.")]
        public float CrouchAirTurnGain = 8f;

        // Crouched air strafe offset (degrees, + = right) layered on top of the camera-driven steering,
        // and the speed (degrees per second) that offset is currently changing at.
        private float _airStrafeAngle = 0f;
        private float _airStrafeVelocity = 0f;

        [Header("Jumping")]
        [Tooltip("If true, jumping is allowed on any detected ground, including slopes too steep to stand on. If false, only stable ground allows jumping.")]
        public bool AllowJumpingWhenSliding = false;
        public float JumpUpSpeed = 10f;
        [Tooltip("Horizontal speed applied in the input direction when jumping off a climb.")]
        public float JumpScalableForwardSpeed = 10f;
        [Tooltip("Input buffer window, in seconds. If jump is pressed up to this long before landing/touching a wall, the jump will still fire the moment it becomes possible.")]
        public float JumpPreGroundingGraceTime = 0.15f;
        [Tooltip("Coyote time, in seconds. A jump is still allowed this long after leaving the ground.")]
        public float JumpPostGroundingGraceTime = 0.15f;
        public bool PreserveHorizontalMomentumOnJump = true;

        [Header("Bhop Timing")]
        [Tooltip("Window after landing, in seconds, during which a jump counts as a 'perfect' bhop and grants the full speed bonus.")]
        public float BhopPerfectWindow = 0.03f;
        [Tooltip("Total window after landing, in seconds, during which a jump still grants a scaled-down bhop speed bonus. Should stay short to keep the timing tight.")]
        public float BhopTotalWindow = 0.15f;
        [Tooltip("Speed bonus (m/s) granted for a perfectly-timed bhop while sliding.")]
        public float BhopSlideBonusSpeed = 1f;
        [Tooltip("Speed bonus (m/s) granted for a perfectly-timed bhop while standing.")]
        public float BhopStandBonusSpeed = 0.5f;
        [Tooltip("Failed bhop with NO earlier successful bhop: speed is taken down to this fraction of run speed. 1 = exactly run speed, below 1 = a bit below it.")]
        [Range(0f, 1f)] public float BhopFailSpeedFactor = 0.95f;
        [Tooltip("Failed bhop AFTER one or more successful bhops: fraction (0-1) of the speed gained from those bhops that is kept above run speed. The kept speed then decays through normal ground friction/decay.")]
        [Range(0f, 1f)] public float BhopFailRetention = 0.5f;

        // Total speed (m/s) gained from successful bhops since the last failed bhop
        private float _bhopBonusBank = 0f;
        // True from landing until the player either jumps (bhop attempt) or ends up running (bhop failed)
        private bool _bhopPending = false;

        [Header("Bounce")]
        public bool EnableBounce = true;
        public float BounceSpeed = 15f;
        [Tooltip("Scales the speed you hit the surface at into the bounce speed. 1.2 = bounce at 120% of impact speed (before min/max clamping).")]
        public float BounceSpeedMultiplier = 1.2f;
        public float MinBounceSpeed = 10f;
        public float MaxBounceSpeed = 30f;
        public float BounceAirAccelerationMultiplier = 0.3f;
        [Tooltip("Fraction (0-1) of the pre-landing speed along the surface that is kept in the bounce. 0 = straight up, 1 = keep all sideways speed.")]
        public float BounceVelocityRedirection = 0.5f;

        public bool _hasMovedWhileClimbing = false;

        public MemoryType defaultMemoryType;

        public LayerMask climbableLayer;
        public LayerMask wallLayer;
        public LayerMask interactableLayer;

        // Momentum preservation system
        private Vector3 _storedHorizontalMomentum;
        private float _momentumGrabTime;
        private float _momentumGraceWindow;
        private float _momentumRetention;
        private bool _hasMomentumToRestore;

        private bool _sprintPressed = false;

        public DeliveryWaypoint deliveryWaypoint;

        [Header("Misc")]
        public List<Collider> IgnoredColliders = new List<Collider>();
        public BonusOrientationMethod BonusOrientationMethod = BonusOrientationMethod.None;
        public float BonusOrientationSharpness = 10f;
        public Vector3 Gravity = new Vector3(0, -30f, 0);
        public Transform MeshRoot;
        public Transform CameraFollowPoint;
        public float CrouchedCapsuleHeight = 1f;

        public CharacterState CurrentCharacterState { get; private set; }

        private Collider[] _probedColliders = new Collider[8];
        private RaycastHit[] _probedHits = new RaycastHit[8];
        private Vector3 _moveInputVector;
        private Vector3 _lookInputVector;
        private bool _jumpRequested = false;
        private bool _jumpConsumed = false;
        private bool _jumpedThisFrame = false;
        private float _timeSinceJumpRequested = Mathf.Infinity;
        private float _timeSinceLastAbleToJump = 0f;
        private Vector3 _internalVelocityAdd = Vector3.zero;
        private bool _shouldBeCrouching = false;
        private bool _isCrouching = false;

        private bool _jumpHeld = false;
        private bool _shouldBounceOnLanding = false;
        private Vector3 _velocityBeforeLanding = Vector3.zero;
        private bool _isBouncing = false;
        private float _normalAirAcceleration;

        // Bhop timing window: tracks when the player last landed and whether they were sliding
        private float _timeSinceLastLanding = Mathf.Infinity;
        private bool _wasSlidingOnLanding = false;

        private Vector3 lastInnerNormal = Vector3.zero;
        private Vector3 lastOuterNormal = Vector3.zero;

        private void Awake()
        {
            TransitionToState(CharacterState.Default);
            Motor.CharacterController = this;
            playerCamera = Camera.main;
            playerCharacter = GetComponent<PlayerCharacter>();
            _normalAirAcceleration = AirAccelerationSpeed;

            _airDashesRemaining = MaxAirDashes;
            _momentumTank = 0f;
            _lastGrabTime = Time.time;
            _previousHorizontalSpeed = 0f;
            _windowStartTime = Time.time;
            _windowStartSpeed = 0f;

            SetupSpeedDisplay();
        }

        private void Update()
        {
            UpdateSpeedDisplay();
            UpdateWallRunCooldown();
            UpdateMomentumGraceWindow();
            UpdateMomentumTank();
        }

        private void LateUpdate()
        {
            UpdateCameraTilt();
        }

        private void UpdateMomentumGraceWindow()
        {
            if (_hasMomentumToRestore)
            {
                float timeSinceGrab = Time.time - _momentumGrabTime;
                if (timeSinceGrab > _momentumGraceWindow)
                {
                    _hasMomentumToRestore = false;
                    _storedHorizontalMomentum = Vector3.zero;
                }
            }
        }


        // Should this be moved to the momentum tank system/Dash class?
        // keep the hook but make it call a seperate function
        /// <summary>
        /// Called whenever a hand successfully grabs onto something.
        /// Resets the momentum tank's decay grace window and replenishes a dash charge.
        /// </summary>
        private void OnPlayerGrabbed()
        {
            _lastGrabTime = Time.time;

            if (_airDashesRemaining < MaxAirDashes)
            {
                _airDashesRemaining++;

                if (ShowPowerFeedback)
                {
                    Debug.Log($"<color=yellow>★ DASH CHARGED! ({_airDashesRemaining}/{MaxAirDashes}) ★</color>");
                }
            }
        }

        public void TransitionToState(CharacterState newState)
        {
            if (newState == CurrentCharacterState)
            {
                return;
            }
            Debug.Log("Transitioning from " + CurrentCharacterState + " to " + newState);
            CharacterState tmpInitialState = CurrentCharacterState;
            OnStateExit(tmpInitialState, newState);
            CurrentCharacterState = newState;
            OnStateEnter(newState, tmpInitialState);
        }

        public void OnStateEnter(CharacterState state, CharacterState fromState)
        {
            switch (state)
            {
                case CharacterState.Default:
                    {
                        break;
                    }
                case CharacterState.Climbing:
                    {
                        _hasMovedWhileClimbing = false;

                        Vector3 horizontalVel = new Vector3(Motor.BaseVelocity.x, 0f, Motor.BaseVelocity.z);
                        _storedHorizontalMomentum = horizontalVel;
                        _momentumGrabTime = Time.time;

                        bool isLeftMomentum = leftHandhold != null && leftHandhold.handholdType == HandholdType.Momentum;
                        bool isRightMomentum = rightHandhold != null && rightHandhold.handholdType == HandholdType.Momentum;

                        if (isLeftMomentum || isRightMomentum)
                        {
                            Handhold activeHandhold = isLeftMomentum ? leftHandhold : rightHandhold;
                            _momentumGraceWindow = activeHandhold.momentumGraceWindow;
                            _momentumRetention = activeHandhold.momentumRetention;
                            _hasMomentumToRestore = true;
                        }
                        else
                        {
                            _hasMomentumToRestore = false;
                        }

                        break;
                    }
                case CharacterState.WallRunning:
                    {
                        _wallRunTimer = 0f;
                        Vector3 horizontalVel = new Vector3(Motor.BaseVelocity.x, 0f, Motor.BaseVelocity.z);
                        _wallRunEntrySpeed = horizontalVel.magnitude;

                        Vector3 wallForward = Vector3.Cross(_wallRunNormal, Motor.CharacterUp).normalized;
                        float alongVelocity = Vector3.Dot(wallForward, horizontalVel);
                        if (horizontalVel.sqrMagnitude > 0.01f ? alongVelocity < 0f : Vector3.Dot(wallForward, Motor.CharacterForward) < 0f)
                        {
                            wallForward = -wallForward;
                        }
                        _wallRunDirection = wallForward;
                        break;
                    }
                case CharacterState.Sliding:
                    {
                        Vector3 horizontalVel = new Vector3(Motor.BaseVelocity.x, 0f, Motor.BaseVelocity.z);
                        if (horizontalVel.magnitude > 0.1f)
                        {
                            _slideDirection = horizontalVel.normalized;
                        }
                        else
                        {
                            _slideDirection = Motor.CharacterForward;
                        }

                        // Initialize persistent forward slide speed from actual entry speed. This is the
                        // only place (besides HandleSliding's own accel/decel) that _forwardSlideSpeed is
                        // set - it must not be re-derived from velocity magnitude every frame afterwards.
                        _forwardSlideSpeed = horizontalVel.magnitude;

                        // Every slide is a bhop attempt. If it ends back in the running state without a jump,
                        // the failed-bhop penalty applies (a jump clears this flag).
                        _bhopPending = true;
                        break;
                    }
            }
        }

        public void OnStateExit(CharacterState state, CharacterState toState)
        {
            switch (state)
            {
                case CharacterState.Default:
                    {
                        break;
                    }
                case CharacterState.Climbing:
                    {
                        _hasMovedWhileClimbing = false;

                        if (toState == CharacterState.Default && _hasMomentumToRestore)
                        {
                            float timeSinceGrab = Time.time - _momentumGrabTime;
                            if (timeSinceGrab <= _momentumGraceWindow)
                            {
                                Vector3 restoredMomentum = _storedHorizontalMomentum * _momentumRetention;
                                _internalVelocityAdd = restoredMomentum;
                                Debug.Log($"Restored momentum: {restoredMomentum.magnitude:F2} m/s");
                            }
                        }

                        _hasMomentumToRestore = false;
                        _storedHorizontalMomentum = Vector3.zero;

                        leftHandhold = null;
                        rightHandhold = null;
                        break;
                    }
                case CharacterState.WallRunning:
                    {
                        _isWallRunning = false;
                        _wallRunCooldown = WALL_RUN_COOLDOWN_TIME;
                        _canWallRun = false;
                        _wallRunReversing = false;

                        // Coyote window for a mid-air jump (cleared below if this exit was a wall jump)
                        _wallRunCoyoteTimer = WallRunCoyoteTime;
                        break;
                    }
            }
        }

        /// <summary>
        /// This is called every frame by ExamplePlayer in order to tell the character what its inputs are
        /// </summary>
        public void SetInputs(ref PlayerCharacterInputs inputs)
        {
            // Clamp input
            Vector3 moveInputVector = Vector3.ClampMagnitude(new Vector3(inputs.MoveAxisRight, 0f, inputs.MoveAxisForward), 1f);

            _rawMoveInput = moveInputVector;
            if (inputs.CrouchDown)
            {
                _crouchButtonHeld = true;
                _slideTimer = slideMaxTimer; // a fresh crouch press gets a full slide timer
            }
            else if (inputs.CrouchUp) _crouchButtonHeld = false;

            // Calculate camera direction and rotation on the character plane
            Vector3 cameraPlanarDirection = Vector3.ProjectOnPlane(inputs.CameraRotation * Vector3.forward, Motor.CharacterUp).normalized;
            if (cameraPlanarDirection.sqrMagnitude == 0f)
            {
                cameraPlanarDirection = Vector3.ProjectOnPlane(inputs.CameraRotation * Vector3.up, Motor.CharacterUp).normalized;
            }
            Quaternion cameraPlanarRotation = Quaternion.LookRotation(cameraPlanarDirection, Motor.CharacterUp);

            switch (CurrentCharacterState)
            {
                case CharacterState.Default:
                    {
                        // Move and look inputs
                        _moveInputVector = cameraPlanarRotation * moveInputVector;

                        _slideStrafeInput = moveInputVector.x;

                        switch (OrientationMethod)
                        {
                            case OrientationMethod.TowardsCamera:
                                _lookInputVector = cameraPlanarDirection;
                                break;
                            case OrientationMethod.TowardsMovement:
                                _lookInputVector = _moveInputVector.normalized;
                                break;
                        }

                        // Jumping input
                        if (inputs.JumpDown)
                        {
                            _timeSinceJumpRequested = 0f;
                            _jumpRequested = true;
                        }

                        // Track if jump is being held for bounce
                        _jumpHeld = inputs.JumpHeld;

                        // Crouching input
                        if (inputs.CrouchDown)
                        {
                            _shouldBeCrouching = true;

                            if (!_isCrouching)
                            {
                                _isCrouching = true;
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                                MeshRoot.localScale = new Vector3(1f, 0.5f, 1f);
                            }
                        }
                        else if (inputs.CrouchUp)
                        {
                            _shouldBeCrouching = false;
                        }

                        // Grab input
                        wantsGrabL = inputs.LeftHand;
                        wantsGrabR = inputs.RightHand;
                        grabLDown = inputs.LeftHandDown;
                        grabRDown = inputs.RightHandDown;

                        if (grabLDown)
                        {
                            _interactRequestedL = true;
                        }

                        if (grabRDown)
                        {
                            _interactRequestedR = true;
                        }

                        // _sprintPressed = inputs.SprintDown;

                        // Request dash when shift is pressed and cooldown is ready
                        if (inputs.SprintDown && Time.time >= _lastDashTime + DashCooldown)
                        {
                            if (_airDashesRemaining <= 0)
                            {
                                if (ShowPowerFeedback)
                                {
                                    Debug.Log("<color=red>No dash charges remaining! Grab something to recharge.</color>");
                                }
                            }
                            else if (_momentumTank <= 0f)
                            {
                                if (ShowPowerFeedback)
                                {
                                    Debug.Log("<color=red>Momentum tank is empty! Lose some speed first.</color>");
                                }
                            }
                            else
                            {
                                _dashRequested = true;
                            }
                        }

                        break;
                    }

                case CharacterState.WallRunning:
                    {
                        // Store raw input for wall running - don't transform by camera
                        _moveInputVector = cameraPlanarRotation * moveInputVector;

                        // Look direction still follows camera, but doesn't affect wall run direction
                        switch (OrientationMethod)
                        {
                            case OrientationMethod.TowardsCamera:
                                _lookInputVector = cameraPlanarDirection;
                                break;
                            case OrientationMethod.TowardsMovement:
                                // During wall run, look towards wall run direction instead of input
                                _lookInputVector = _wallRunDirection;
                                break;
                        }

                        // Jumping input
                        if (inputs.JumpDown)
                        {
                            _timeSinceJumpRequested = 0f;
                            _jumpRequested = true;
                        }

                        // Track if jump is being held for bounce
                        _jumpHeld = inputs.JumpHeld;

                        // Crouching input
                        if (inputs.CrouchDown)
                        {
                            _shouldBeCrouching = true;

                            if (!_isCrouching)
                            {
                                _isCrouching = true;
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                                MeshRoot.localScale = new Vector3(1f, 0.5f, 1f);
                            }
                        }
                        else if (inputs.CrouchUp)
                        {
                            _shouldBeCrouching = false;
                        }

                        // Grab input
                        wantsGrabL = inputs.LeftHand;
                        wantsGrabR = inputs.RightHand;
                        grabLDown = inputs.LeftHandDown;
                        grabRDown = inputs.RightHandDown;

                        if (grabLDown)
                        {
                            _interactRequestedL = true;
                        }

                        if (grabRDown)
                        {
                            _interactRequestedR = true;
                        }

                        // sprint
                        _sprintPressed = inputs.SprintDown;

                        break;
                    }

                case CharacterState.Crawling:
                    {
                        _moveInputVector = cameraPlanarRotation * moveInputVector;
                        _slideStrafeInput = moveInputVector.x;
                        _lookInputVector = cameraPlanarDirection;

                        if (inputs.JumpDown)
                        {
                            _timeSinceJumpRequested = 0f;
                            _jumpRequested = true;
                        }
                        _jumpHeld = inputs.JumpHeld;

                        if (inputs.CrouchDown)
                        {
                            _shouldBeCrouching = true;
                        }
                        else if (inputs.CrouchUp)
                        {
                            _shouldBeCrouching = false;
                        }

                        wantsGrabL = inputs.LeftHand;
                        wantsGrabR = inputs.RightHand;
                        grabLDown = inputs.LeftHandDown;
                        grabRDown = inputs.RightHandDown;
                        if (grabLDown) _interactRequestedL = true;
                        if (grabRDown) _interactRequestedR = true;

                        break;
                    }


                case CharacterState.Sliding:
                    {
                        _moveInputVector = cameraPlanarRotation * moveInputVector;

                        _slideStrafeInput = moveInputVector.x;

                        switch (OrientationMethod)
                        {
                            case OrientationMethod.TowardsCamera:
                                _lookInputVector = cameraPlanarDirection;
                                break;
                            case OrientationMethod.TowardsMovement:
                                Vector3 horizontalVel = new Vector3(Motor.BaseVelocity.x, 0f, Motor.BaseVelocity.z);
                                if (horizontalVel.magnitude > 0.1f)
                                {
                                    _lookInputVector = horizontalVel.normalized;
                                }
                                else
                                {
                                    _lookInputVector = cameraPlanarDirection;
                                }
                                break;
                        }

                        // Jumping input
                        if (inputs.JumpDown)
                        {
                            _timeSinceJumpRequested = 0f;
                            _jumpRequested = true;
                        }

                        // Crouching input
                        if (inputs.CrouchDown)
                        {
                            _shouldBeCrouching = true;

                            if (!_isCrouching)
                            {
                                _isCrouching = true;
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                                MeshRoot.localScale = new Vector3(1f, 0.5f, 1f);
                            }
                        }
                        else if (inputs.CrouchUp)
                        {
                            _shouldBeCrouching = false;
                        }

                        // Grab input
                        wantsGrabL = inputs.LeftHand;
                        wantsGrabR = inputs.RightHand;
                        grabLDown = inputs.LeftHandDown;
                        grabRDown = inputs.RightHandDown;

                        // Request dash while sliding (100% momentum transfer)
                        if (inputs.SprintDown && Time.time >= _lastDashTime + DashCooldown)
                        {
                            if (_airDashesRemaining <= 0)
                            {
                                if (ShowPowerFeedback)
                                {
                                    Debug.Log("<color=red>No dash charges remaining! Grab something to recharge.</color>");
                                }
                            }
                            else if (_momentumTank <= 0f)
                            {
                                if (ShowPowerFeedback)
                                {
                                    Debug.Log("<color=red>Momentum tank is empty! Lose some speed first.</color>");
                                }
                            }
                            else
                            {
                                _dashRequested = true;
                            }
                        }

                        break;
                    }

                // this used to have drifting and climbing in the same line - recheck if things are funky
                case CharacterState.Climbing:
                    {
                        // Change move input to be where youre looking
                        _moveInputVector = inputs.CameraRotation * moveInputVector;

                        switch (OrientationMethod)
                        {
                            case OrientationMethod.TowardsCamera:
                                _lookInputVector = cameraPlanarDirection;
                                break;
                            case OrientationMethod.TowardsMovement:
                                _lookInputVector = _moveInputVector.normalized;
                                break;
                        }

                        // Jumping input
                        if (inputs.JumpDown)
                        {
                            _timeSinceJumpRequested = 0f;
                            _jumpRequested = true;
                        }

                        // Crouching input
                        if (inputs.CrouchDown)
                        {
                            _shouldBeCrouching = true;

                            if (!_isCrouching)
                            {
                                _isCrouching = true;
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                                MeshRoot.localScale = new Vector3(1f, 0.5f, 1f);
                            }
                        }
                        else if (inputs.CrouchUp)
                        {
                            _shouldBeCrouching = false;
                        }

                        // Grab input
                        wantsGrabL = inputs.LeftHand;
                        wantsGrabR = inputs.RightHand;
                        grabLDown = inputs.LeftHandDown;
                        grabRDown = inputs.RightHandDown;

                        break;
                    }
            }
        }

        void OnDrawGizmos()
        {
            if (Motor == null) return;

            Vector3 origin = playerCamera.transform.position;
            Vector3 dir = playerCamera.transform.forward;

            // End point
            Vector3 end = origin + dir * grabDistance;

            Gizmos.color = Color.red;

            // Draw line
            Gizmos.DrawLine(origin, end);

            // Draw start and end spheres
            Gizmos.DrawWireSphere(origin, grabRadius);
            Gizmos.DrawWireSphere(end, grabRadius);

            // Draw wall run direction when active
            if (CurrentCharacterState == CharacterState.WallRunning)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawRay(Motor.TransientPosition, _wallRunDirection * 2f);
            }

            if (_hasMomentumToRestore && CurrentCharacterState == CharacterState.Climbing)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawRay(Motor.TransientPosition, _storedHorizontalMomentum);
            }

            if (CurrentCharacterState == CharacterState.Sliding)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawRay(Motor.TransientPosition, _slideDirection * 2f);
            }

            DrawGizmosForWallrun();
        }

        private void DrawCircleGizmo(Vector3 center, float radius, int segments = 32)
        {
            float angleStep = 360f / segments;
            Vector3 prevPoint = center + new Vector3(radius, 0f, 0f);

            for (int i = 1; i <= segments; i++)
            {
                float angle = i * angleStep * Mathf.Deg2Rad;
                Vector3 newPoint = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(prevPoint, newPoint);
                prevPoint = newPoint;
            }
        }

        /// <summary>
        /// This is called every frame by the AI script in order to tell the character what its inputs are
        /// </summary>
        public void SetInputs(ref AICharacterInputs inputs)
        {
            _moveInputVector = inputs.MoveVector;
            _lookInputVector = inputs.LookVector;
        }

        private Quaternion _tmpTransientRot;

        /// <summary>
        /// (Called by KinematicCharacterMotor during its update cycle)
        /// This is called before the character begins its movement update
        /// </summary>
        public void BeforeCharacterUpdate(float deltaTime)
        {
            if (_interactRequestedL)
            {
                Interact(false);
            }
            if (_interactRequestedR)
            {
                Interact(true);
            }

            if (wantsGrabL && !isGrabbingL && !LeftHandController.IsOnCooldown && !LeftHandController.IsUsingItem)
            {
                TryGrabL();
            }

            if (wantsGrabR && !isGrabbingR && !RightHandController.IsOnCooldown && !RightHandController.IsUsingItem)
            {
                TryGrabR();
            }

            if (!wantsGrabL)
            {
                if (isGrabbingL)
                {
                    _lastGrabReleaseTime = Time.time;
                }
                isGrabbingL = false;
                LeftHandController.StopGrab();
            }

            if (!wantsGrabR)
            {
                if (isGrabbingR)
                {
                    _lastGrabReleaseTime = Time.time;
                }
                isGrabbingR = false;
                RightHandController.StopGrab();
            }

            // Both hands let go of the fish (covers Approaching and Wrangling, and also hand slips)
            if (currentFish != null && !isGrabbingL && !isGrabbingR)
            {
                FishWrangler releasedFish = currentFish;
                currentFish = null;
                releasedFish.OnReleasedByPlayer(); // no-op if the fish is already fleeing
            }

            if (currentFish != null
                && (currentFish.currentState == FishWrangler.FishState.Wrangling || currentFish.currentState == FishWrangler.FishState.Approaching)
                && MinigameManager.Instance != null)
            {
                MinigameManager.Instance.SetBothHandsGripping(isGrabbingL && isGrabbingR);
            }


            if (!isGrabbingL && !isGrabbingR && CurrentCharacterState == CharacterState.Climbing)
            {
                TransitionToState(CharacterState.Default);
            }

            // Crouched on the ground: fast = slide, slow = crawl
            if (_isCrouching && Motor.GroundingStatus.IsStableOnGround)
            {
                float groundSpeed = PoolSpeed();

                if (CurrentCharacterState == CharacterState.Crawling)
                {
                    if (groundSpeed > crawlStateMaxSpeed + crawlExitSpeedMargin)
                    {
                        StartSlide();
                    }
                }
                else if (CurrentCharacterState != CharacterState.Sliding)
                {
                    if (groundSpeed > crawlStateMaxSpeed)
                    {
                        StartSlide();
                    }
                    else if (CurrentCharacterState == CharacterState.Default)
                    {
                        StartCrawl();
                    }
                }
            }

            // Wall run detection
            if (EnableWallRunning && CurrentCharacterState == CharacterState.Default && !Motor.GroundingStatus.IsStableOnGround && _canWallRun && CanInitiateWallRun())
            {
                Vector3 horizontalVel = new Vector3(Motor.BaseVelocity.x, 0f, Motor.BaseVelocity.z);
                if (horizontalVel.magnitude >= MinSpeedForWallRun)
                {
                    // Entry is judged by look direction vs the wall (inside DetectWallForRunning)
                    if (DetectWallForRunning(out Vector3 wallNormal, out bool isLeftWall))
                    {
                        StartWallRun(wallNormal, isLeftWall);
                    }
                }
            }

        }

        /// <summary>
        /// (Called by KinematicCharacterMotor during its update cycle)
        /// This is where you tell your character what its rotation should be right now. 
        /// This is the ONLY place where you should set the character's rotation
        /// </summary>
        public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
        {
            switch (CurrentCharacterState)
            {
                case CharacterState.Default:
                    {
                        if (_lookInputVector.sqrMagnitude > 0f && OrientationSharpness > 0f)
                        {
                            // Smoothly interpolate from current to target look direction
                            // Vector3 smoothedLookInputDirection = Vector3.Slerp(Motor.CharacterForward, _lookInputVector, 1 - Mathf.Exp(-OrientationSharpness * deltaTime)).normalized;

                            // Set the current rotation (which will be used by the KinematicCharacterMotor)
                            // currentRotation = Quaternion.LookRotation(smoothedLookInputDirection, Motor.CharacterUp);
                            currentRotation = Quaternion.LookRotation(_lookInputVector, Motor.CharacterUp);
                        }

                        Vector3 currentUp = (currentRotation * Vector3.up);
                        if (BonusOrientationMethod == BonusOrientationMethod.TowardsGravity)
                        {
                            // Rotate from current up to invert gravity
                            Vector3 smoothedGravityDir = Vector3.Slerp(currentUp, -playerCharacter.CurrentStats.gravity.normalized, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                            currentRotation = Quaternion.FromToRotation(currentUp, smoothedGravityDir) * currentRotation;
                        }
                        else if (BonusOrientationMethod == BonusOrientationMethod.TowardsGroundSlopeAndGravity)
                        {
                            if (Motor.GroundingStatus.IsStableOnGround)
                            {
                                Vector3 initialCharacterBottomHemiCenter = Motor.TransientPosition + (currentUp * Motor.Capsule.radius);

                                Vector3 smoothedGroundNormal = Vector3.Slerp(Motor.CharacterUp, Motor.GroundingStatus.GroundNormal, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                                currentRotation = Quaternion.FromToRotation(currentUp, smoothedGroundNormal) * currentRotation;

                                // Move the position to create a rotation around the bottom hemi center instead of around the pivot
                                Motor.SetTransientPosition(initialCharacterBottomHemiCenter + (currentRotation * Vector3.down * Motor.Capsule.radius));
                            }
                            else
                            {
                                Vector3 smoothedGravityDir = Vector3.Slerp(currentUp, -playerCharacter.CurrentStats.gravity.normalized, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                                currentRotation = Quaternion.FromToRotation(currentUp, smoothedGravityDir) * currentRotation;
                            }
                        }
                        else
                        {
                            Vector3 smoothedGravityDir = Vector3.Slerp(currentUp, Vector3.up, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                            currentRotation = Quaternion.FromToRotation(currentUp, smoothedGravityDir) * currentRotation;
                        }
                        break;
                    }

                case CharacterState.WallRunning:
                    {
                        // During wall running, orient towards wall run direction, not camera
                        if (_wallRunDirection.sqrMagnitude > 0f && OrientationSharpness > 0f)
                        {
                            currentRotation = Quaternion.LookRotation(_wallRunDirection, Motor.CharacterUp);
                        }

                        Vector3 currentUp = (currentRotation * Vector3.up);
                        if (BonusOrientationMethod == BonusOrientationMethod.TowardsGravity)
                        {
                            Vector3 smoothedGravityDir = Vector3.Slerp(currentUp, -playerCharacter.CurrentStats.gravity.normalized, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                            currentRotation = Quaternion.FromToRotation(currentUp, smoothedGravityDir) * currentRotation;
                        }
                        else
                        {
                            Vector3 smoothedGravityDir = Vector3.Slerp(currentUp, Vector3.up, 1 - Mathf.Exp(-BonusOrientationSharpness * deltaTime));
                            currentRotation = Quaternion.FromToRotation(currentUp, smoothedGravityDir) * currentRotation;
                        }
                        break;
                    }


                /// <summary>
                /// (Called by KinematicCharacterMotor during its update cycle)
                /// This is where you tell your character what its velocity should be right now. 
                /// This is the ONLY place where you can set the character's velocity
                /// </summary>
                case CharacterState.Crawling:
                case CharacterState.Sliding:
                    {
                        if (_lookInputVector.sqrMagnitude > 0f && OrientationSharpness > 0f)
                        {
                            currentRotation = Quaternion.Slerp(currentRotation, Quaternion.LookRotation(_lookInputVector, Motor.CharacterUp), 1f - Mathf.Exp(-OrientationSharpness * deltaTime));
                        }
                        break;
                    }
            }
        }

        [SerializeField] private float crawlSpeed = 5f;
        [SerializeField] private float sprintSpeed = 13f;

        /// <summary>
        /// Shared air steering for normal and crouched air movement, Quake/Source style.
        /// Up to sprint speed: standard accelerate (add speed along targetDir, capped at sprint speed).
        /// Above sprint speed: the target direction is split into a component across the travel direction
        /// (turns, no speed change) and a component against it (brakes in proportion to how directly it opposes).
        /// Both halves apply the same rate at 180 degrees, so there is no seam at sprint speed.
        /// </summary>
        private Vector3 SteerAirVelocity(Vector3 velocityOnPlane, Vector3 targetDir, float airAcceleration, float deltaTime)
        {
            float speed = velocityOnPlane.magnitude;
            float step = airAcceleration * deltaTime;

            if (speed > sprintSpeed)
            {
                Vector3 velocityDir = velocityOnPlane / speed;
                float along = Vector3.Dot(targetDir, velocityDir);
                Vector3 across = targetDir - (velocityDir * along);

                // Turn: rotate the direction by the across component, magnitude handled below
                Vector3 newDir = (velocityDir + (across * (step / speed))).normalized;

                // Brake: only when the target opposes travel, never below sprint speed here
                float newSpeed = Mathf.Max(sprintSpeed, speed + (Mathf.Min(along, 0f) * step));

                return newDir * newSpeed;
            }

            float speedInTargetDir = Vector3.Dot(velocityOnPlane, targetDir);
            float addSpeed = Mathf.Clamp(sprintSpeed - speedInTargetDir, 0f, step);
            Vector3 result = velocityOnPlane + (targetDir * addSpeed);

            return result.magnitude > sprintSpeed ? result.normalized * sprintSpeed : result;
        }

        /// <summary>
        /// Source-style ground friction: speed drops proportionally to itself, with stopSpeed as a floor
        /// on the "control" value so slow movement still comes to a complete stop.
        /// </summary>
        private static Vector3 ApplyGroundFriction(Vector3 velocity, float friction, float stopSpeed, float deltaTime)
        {
            float speed = velocity.magnitude;
            if (speed < 0.0001f)
            {
                return Vector3.zero;
            }

            float control = Mathf.Max(speed, stopSpeed);
            float newSpeed = Mathf.Max(0f, speed - (control * friction * deltaTime));
            return velocity * (newSpeed / speed);
        }

        /// <summary>
        /// Called when a bhop is failed (landed, didn't jump in time, and ended up running).
        /// With no banked bhop speed, drops speed to just under run speed. With banked bhop speed, drops to
        /// run speed plus a retained share of that bonus. Never raises speed.
        /// </summary>
        private Vector3 ApplyFailedBhopPenalty(Vector3 velocity, float runSpeed)
        {
            float targetSpeed = _bhopBonusBank > 0f
                ? runSpeed + (_bhopBonusBank * BhopFailRetention)
                : runSpeed * BhopFailSpeedFactor;

            _bhopPending = false;
            _bhopBonusBank = 0f;

            float speed = velocity.magnitude;
            if (speed <= targetSpeed || speed < 0.0001f)
            {
                return velocity;
            }

            return velocity * (targetSpeed / speed);
        }

        /// <summary>
        /// Computes the bhop speed bonus for a jump currently being executed, based on how much
        /// time has passed since the player last landed. Returns 0 if outside the bhop window.
        /// </summary>
        private float GetBhopBonusSpeed(bool isSliding)
        {
            if (_timeSinceLastLanding > BhopTotalWindow)
            {
                return 0f;
            }

            float fullBonus = isSliding ? BhopSlideBonusSpeed : BhopStandBonusSpeed;

            if (_timeSinceLastLanding <= BhopPerfectWindow)
            {
                return fullBonus;
            }

            // Scale down linearly from the perfect window to the end of the total window
            float remainingWindow = BhopTotalWindow - BhopPerfectWindow;
            if (remainingWindow <= 0f)
            {
                return 0f;
            }

            float t = (_timeSinceLastLanding - BhopPerfectWindow) / remainingWindow;
            return Mathf.Lerp(fullBonus, 0f, Mathf.Clamp01(t));
        }

        public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
        {
            ApplyStateBonus(ref currentVelocity, deltaTime);

            switch (CurrentCharacterState)
            {
                case CharacterState.Default:
                    {
                        // Ground movement
                        // Handle dash request (works in air and on ground)
                        if (_dashRequested)
                        {
                            PerformDash(ref currentVelocity, false);
                        }

                        // Check if dash duration ended
                        if (_isDashing && Time.time >= _dashEndTime)
                        {
                            _isDashing = false;
                            Debug.Log("Dash ended");
                        }
                        // Skip grounded movement smoothing on the exact frame we land: Motor.GroundingStatus
                        // is updated during ground probing (in UpdatePhase1/BeforeCharacterUpdate) BEFORE
                        // UpdateVelocity runs, but our own state transition (e.g. into Sliding via StartSlide())
                        // only happens on the NEXT frame's BeforeCharacterUpdate. Without this check, a landing
                        // player is grounded-but-still-in-Default for exactly one frame, during which this Lerp
                        // silently bled off 2-3 m/s of landing speed towards crawlSpeed/sprintSpeed before the
                        // slide (or bhop) logic ever got a chance to preserve it.
                        bool justLanded = Motor.GroundingStatus.IsStableOnGround && !Motor.LastGroundingStatus.IsStableOnGround;
                        if (Motor.GroundingStatus.IsStableOnGround && !justLanded)
                        {
                            Vector3 effectiveGroundNormal = Motor.GroundingStatus.GroundNormal;

                            // All ground logic below works on the FLAT velocity, so slopes never change the horizontal speed.
                            // The vertical part is rebuilt from the slope at the end of this branch.
                            currentVelocity = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);

                            // Input is already flat (camera-planar), so it is used as is
                            Vector3 reorientedInput = _moveInputVector;

                            float speed = _sprintPressed ? crawlSpeed : sprintSpeed;

                            // Failed bhop: landed, the bhop window expired without a jump, and we are on the ground in
                            // the running state. If the player is sliding this state is not reached, so the check
                            // stays pending until the slide ends and they transition to running.
                            if (_bhopPending && _timeSinceLastLanding > BhopTotalWindow)
                            {
                                currentVelocity = ApplyFailedBhopPenalty(currentVelocity, speed);
                            }

                            // Dynamic FOV based on actual speed for visual feedback
                            float targetFOV = 75f + Mathf.Clamp((currentSpeed - 5f) * 2f, 0f, 20f);
                            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * 5f);

                            bool hasInput = _moveInputVector.sqrMagnitude > 0f;
                            float currentSpeedMagnitude = currentVelocity.magnitude;

                            if (hasInput && currentSpeedMagnitude > speed)
                            {
                                // Above sprint speed with input held: no friction. Steer the direction towards
                                // input and let the excess speed decay slowly at momentumDecayRate, never
                                // dropping below sprint speed.
                                Vector3 steeredVelocity = Vector3.Slerp(
                                    currentVelocity.normalized,
                                    reorientedInput.normalized,
                                    1f - Mathf.Exp(-StableMovementSharpness * deltaTime)) * currentSpeedMagnitude;

                                float newSpeedMagnitude = Mathf.Max(speed, currentSpeedMagnitude - (momentumDecayRate * deltaTime));

                                currentVelocity = steeredVelocity.normalized * newSpeedMagnitude;
                            }
                            else
                            {
                                // Source-style: friction first, then accelerate towards the wish velocity.
                                // Skip friction on a frame that is about to jump so bhopping keeps its speed.
                                bool willJump = _jumpRequested && !_jumpConsumed;
                                if (!willJump)
                                {
                                    currentVelocity = ApplyGroundFriction(currentVelocity, WalkFriction, WalkStopSpeed, deltaTime);
                                }

                                if (hasInput)
                                {
                                    Vector3 wishDir = reorientedInput.normalized;
                                    float wishSpeed = speed * reorientedInput.magnitude;

                                    float speedBeforeAccel = currentVelocity.magnitude;
                                    float speedInWishDir = Vector3.Dot(currentVelocity, wishDir);
                                    float addSpeed = wishSpeed - speedInWishDir;

                                    if (addSpeed > 0f)
                                    {
                                        float accelSpeed = Mathf.Min(WalkAcceleration * wishSpeed * deltaTime, addSpeed);
                                        currentVelocity += wishDir * accelSpeed;

                                        // Acceleration on the ground may turn and speed up the player, but never push total speed
                                        // past what it was (or the wish speed, whichever is higher). Stops strafe speed gain.
                                        float speedCap = Mathf.Max(speedBeforeAccel, wishSpeed);
                                        if (currentVelocity.magnitude > speedCap)
                                        {
                                            currentVelocity = currentVelocity.normalized * speedCap;
                                        }
                                    }
                                }
                            }
                            // Follow the slope: keep the horizontal speed exactly as computed, add the vertical part the slope needs
                            currentVelocity = FlatToSlope(currentVelocity, effectiveGroundNormal, Motor.CharacterUp);
                        }
                        else if (justLanded)
                        {
                            // Just landed: preserve full velocity untouched this frame. Still reorient it flat
                            // onto the ground plane so it doesn't carry a stray vertical component into next
                            // frame's slide/ground logic.
                            currentVelocity = FlatToSlope(Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp), Motor.GroundingStatus.GroundNormal, Motor.CharacterUp);
                        }
                        // Air movement
                        else if (!Motor.GroundingStatus.IsStableOnGround)
                        {
                            // Use modified air acceleration if bouncing
                            float currentAirAcceleration = _isBouncing
                                ? _normalAirAcceleration * BounceAirAccelerationMultiplier
                                : AirAccelerationSpeed;

                            Vector3 currentVelocityOnInputsPlane = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);
                            float currentHorizontalSpeed = currentVelocityOnInputsPlane.magnitude;
                            Vector3 newVelocityOnPlane = currentVelocityOnInputsPlane;

                            bool hasMoveInput = _moveInputVector.sqrMagnitude > 0f;
                            Vector3 steerDir = Vector3.zero;

                            if (Motor.LastGroundingStatus.IsStableOnGround)
                            {
                                // Just left the ground: don't carry strafe state over from a previous airtime
                                _airStrafeAngle = 0f;
                                _airStrafeVelocity = 0f;
                            }

                            if (_isCrouching && currentHorizontalSpeed > 0.1f)
                            {
                                // Crouched: A/D drives a strafe offset angle that ramps with its own turn speed
                                // (so starting, stopping and reversing have weight). That ramp rotates the velocity
                                // directly, so strafing keeps its current feel.
                                float targetAngle = Mathf.Clamp(_slideStrafeInput, -1f, 1f) * CrouchAirMaxAngle;
                                float angleError = targetAngle - _airStrafeAngle;

                                float desiredStrafeVelocity = Mathf.Clamp(angleError * CrouchAirTurnGain, -CrouchAirMaxTurnRate, CrouchAirMaxTurnRate);
                                _airStrafeVelocity = Mathf.MoveTowards(_airStrafeVelocity, desiredStrafeVelocity, CrouchAirTurnAcceleration * deltaTime);

                                float strafeStep = _airStrafeVelocity * deltaTime;
                                if (Mathf.Sign(strafeStep) == Mathf.Sign(angleError) && Mathf.Abs(strafeStep) > Mathf.Abs(angleError))
                                {
                                    strafeStep = angleError;
                                }
                                _airStrafeAngle += strafeStep;

                                newVelocityOnPlane = Quaternion.AngleAxis(strafeStep, Motor.CharacterUp) * currentVelocityOnInputsPlane;

                                // Mouse steering: aim at the camera direction (plus the strafe offset) through the
                                // SAME rate-limited steering as normal air movement, so it behaves identically.
                                // While S is held, don't steer forward: S brakes instead (applied below).
                                if (hasMoveInput && _rawMoveInput.z >= 0f)
                                {
                                    Vector3 lookDir = Vector3.ProjectOnPlane(playerCamera.transform.forward, Motor.CharacterUp);
                                    if (lookDir.sqrMagnitude > 0.0001f)
                                    {
                                        steerDir = Quaternion.AngleAxis(_airStrafeAngle, Motor.CharacterUp) * lookDir.normalized;
                                    }
                                }
                            }
                            else
                            {
                                _airStrafeAngle = 0f;
                                _airStrafeVelocity = 0f;

                                // Normal: steer towards the camera-relative input direction
                                if (hasMoveInput)
                                {
                                    steerDir = _moveInputVector.normalized;
                                }
                            }

                            if (steerDir.sqrMagnitude > 0f)
                            {
                                newVelocityOnPlane = SteerAirVelocity(newVelocityOnPlane, steerDir, currentAirAcceleration, deltaTime);
                            }

                            // Crouched air braking: S brakes in proportion to how much "back" points against the travel direction
                            // (full when looking along your travel direction, none when looking 90 degrees off), same idea as
                            // the uncrouched air brake. The strafe angle ramp above is unchanged.
                            if (_isCrouching && _rawMoveInput.z < 0f)
                            {
                                Vector3 lookFlat = Vector3.ProjectOnPlane(playerCamera.transform.forward, Motor.CharacterUp);
                                float planeSpeed = newVelocityOnPlane.magnitude;
                                if (lookFlat.sqrMagnitude > 0.0001f && planeSpeed > 0.0001f)
                                {
                                    float alignment = Mathf.Max(0f, Vector3.Dot(newVelocityOnPlane / planeSpeed, lookFlat.normalized));
                                    float brake = currentAirAcceleration * deltaTime * -_rawMoveInput.z * alignment;
                                    newVelocityOnPlane *= Mathf.Max(0f, planeSpeed - brake) / planeSpeed;
                                }
                            }

                            Vector3 addedVelocity = newVelocityOnPlane - currentVelocityOnInputsPlane;

                            // Prevent air-climbing sloped walls
                            if (Motor.GroundingStatus.FoundAnyGround)
                            {
                                if (Vector3.Dot(currentVelocity + addedVelocity, addedVelocity) > 0f)
                                {
                                    Vector3 perpenticularObstructionNormal = Vector3.Cross(Vector3.Cross(Motor.CharacterUp, Motor.GroundingStatus.GroundNormal), Motor.CharacterUp).normalized;
                                    addedVelocity = Vector3.ProjectOnPlane(addedVelocity, perpenticularObstructionNormal);
                                }
                            }

                            // Apply added velocity
                            currentVelocity += addedVelocity;

                            // Gravity
                            currentVelocity += playerCharacter.CurrentStats.gravity * deltaTime;

                            // No drag in air: existing horizontal momentum is fully preserved
                        }


                        // Handle jumping with CONSISTENT HEIGHT
                        _jumpedThisFrame = false;
                        _timeSinceJumpRequested += deltaTime;

                        // Reset _jumpConsumed as soon as we detect we're grounded THIS frame, rather than
                        // waiting for AfterCharacterUpdate (which runs after this whole UpdateVelocity call).
                        // Without this, a buffered jump landed on the exact landing frame would be rejected
                        // here (since _jumpConsumed was still true from the previous jump), silently pushing
                        // the actual jump to the NEXT frame - by which point the grounded movement branch's
                        // speed-steering/decay logic has already run once on the landing velocity, causing
                        // a visible dip in speed before the bhop bonus got applied back.
                        if (!_jumpedThisFrame && (AllowJumpingWhenSliding ? Motor.GroundingStatus.FoundAnyGround : Motor.GroundingStatus.IsStableOnGround))
                        {
                            _jumpConsumed = false;
                        }

                        // Wall run coyote jump: mid-air jump shortly after leaving a wall run without jumping
                        if (_jumpRequested && _wallRunCoyoteTimer > 0f && !Motor.GroundingStatus.IsStableOnGround)
                        {
                            Motor.ForceUnground();

                            Vector3 coyoteHorizontal = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);
                            currentVelocity = coyoteHorizontal + (Motor.CharacterUp * JumpUpSpeed);

                            _internalVelocityAdd = Vector3.zero;
                            _isBouncing = false;
                            _wallRunCoyoteTimer = 0f;
                            _jumpRequested = false;
                            _jumpConsumed = true;
                            _jumpedThisFrame = true;
                        }


                        if (_jumpRequested)
                        {
                            // See if we actually are allowed to jump
                            if (!_jumpConsumed && ((AllowJumpingWhenSliding ? Motor.GroundingStatus.FoundAnyGround : Motor.GroundingStatus.IsStableOnGround) || _timeSinceLastAbleToJump <= JumpPostGroundingGraceTime))
                            {
                                // Calculate jump direction before ungrounding
                                Vector3 jumpDirection = Motor.CharacterUp;
                                if (Motor.GroundingStatus.FoundAnyGround && !Motor.GroundingStatus.IsStableOnGround)
                                {
                                    jumpDirection = Motor.GroundingStatus.GroundNormal;
                                }

                                // Makes the character skip ground probing/snapping on its next update. 
                                // If this line weren't here, the character would remain snapped to the ground when trying to jump. Try commenting this line out and see.
                                Motor.ForceUnground();

                                // CONSISTENT JUMP HEIGHT: Zero out vertical component, preserve horizontal
                                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);

                                // BHOP: Apply a speed bonus in the direction of current horizontal movement if jumping within the landing window
                                float bhopBonus = GetBhopBonusSpeed(isSliding: _isCrouching || _shouldBeCrouching);
                                if (bhopBonus > 0f)
                                {
                                    Vector3 bhopDirection = horizontalVelocity.sqrMagnitude > 0.0001f ? horizontalVelocity.normalized : Motor.CharacterForward;
                                    horizontalVelocity += bhopDirection * bhopBonus;
                                    _timeSinceLastLanding = Mathf.Infinity; // Prevent re-triggering on subsequent jumps before landing again
                                    _bhopBonusBank += bhopBonus;
                                }

                                // Any jump counts as a bhop attempt, so this landing can no longer be a failed bhop
                                _bhopPending = false;

                                // Set new velocity: preserved horizontal + FIXED vertical jump speed
                                currentVelocity = horizontalVelocity + (jumpDirection * JumpUpSpeed);

                                // A buffered jump can now fire on the SAME frame OnLanded() ran. OnLanded()
                                // may have already queued a landing bounce into _internalVelocityAdd (since
                                // EnableBounce + _jumpHeld was true at the moment of landing). If we don't
                                // cancel it here, the "additive velocity" block further below will add the
                                // full bounce velocity ON TOP of this jump's velocity later this same frame,
                                // stacking two vertical boosts and launching the player extremely high.
                                // A buffered jump should simply take priority over a same-frame bounce.
                                _internalVelocityAdd = Vector3.zero;
                                _isBouncing = false;

                                _jumpRequested = false;
                                _jumpConsumed = true;
                                _jumpedThisFrame = true;
                            }
                        }


                        // Take into account additive velocity
                        if (_internalVelocityAdd.sqrMagnitude > 0f)
                        {
                            currentVelocity += _internalVelocityAdd;
                            _internalVelocityAdd = Vector3.zero;
                        }
                        break;
                    }

                case CharacterState.Sliding:
                    {
                        if (_dashRequested)
                        {
                            PerformDash(ref currentVelocity, true);
                        }

                        HandleSliding(ref currentVelocity, deltaTime);

                        _jumpedThisFrame = false;
                        _timeSinceJumpRequested += deltaTime;

                        if (_jumpRequested)
                        {
                            // See if we actually are allowed to jump
                            if (!_jumpConsumed && ((AllowJumpingWhenSliding ? Motor.GroundingStatus.FoundAnyGround : Motor.GroundingStatus.IsStableOnGround) || _timeSinceLastAbleToJump <= JumpPostGroundingGraceTime))
                            {
                                // Calculate jump direction before ungrounding
                                Vector3 jumpDirection = Motor.CharacterUp;
                                if (Motor.GroundingStatus.FoundAnyGround && !Motor.GroundingStatus.IsStableOnGround)
                                {
                                    jumpDirection = Motor.GroundingStatus.GroundNormal;
                                }

                                // Makes the character skip ground probing/snapping on its next update. 
                                // If this line weren't here, the character would remain snapped to the ground when trying to jump. Try commenting this line out and see.
                                Motor.ForceUnground();

                                // SLIDE JUMP: Preserve horizontal momentum, CONSISTENT vertical jump
                                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);

                                // BHOP: Apply a speed bonus in the direction of current horizontal movement if jumping within the landing window
                                float bhopBonus = GetBhopBonusSpeed(isSliding: true);
                                if (bhopBonus > 0f)
                                {
                                    Vector3 bhopDirection = horizontalVelocity.sqrMagnitude > 0.0001f ? horizontalVelocity.normalized : Motor.CharacterForward;
                                    horizontalVelocity += bhopDirection * bhopBonus;
                                    _timeSinceLastLanding = Mathf.Infinity; // Prevent re-triggering on subsequent jumps before landing again
                                    _bhopBonusBank += bhopBonus;
                                }

                                // Any jump counts as a bhop attempt, so this landing can no longer be a failed bhop
                                _bhopPending = false;

                                // Set velocity: preserved horizontal + FIXED vertical (consistent height)
                                currentVelocity = horizontalVelocity + (jumpDirection * JumpUpSpeed);

                                _jumpRequested = false;
                                _jumpConsumed = true;
                                _jumpedThisFrame = true;
                            }
                        }

                        // Apply gravity after jump logic (since we may now be airborne)
                        if (!Motor.GroundingStatus.IsStableOnGround)
                        {
                            StopSlide();
                        }
                        break;
                    }

                case CharacterState.Climbing:
                    {
                        HandleClimbVelocity(ref currentVelocity, deltaTime);
                        if (_jumpRequested)
                        {
                            // See if we actually are allowed to jump
                            if (!_jumpConsumed)
                            {
                                // Calculate jump direction before ungrounding
                                Vector3 jumpDirection = Motor.CharacterUp;
                                if (Motor.GroundingStatus.FoundAnyGround && !Motor.GroundingStatus.IsStableOnGround)
                                {
                                    jumpDirection = Motor.GroundingStatus.GroundNormal;
                                }

                                // Makes the character skip ground probing/snapping on its next update. 
                                // If this line weren't here, the character would remain snapped to the ground when trying to jump. Try commenting this line out and see.
                                Motor.ForceUnground();

                                // CLIMB JUMP: Consistent upward velocity
                                currentVelocity = (jumpDirection * JumpUpSpeed) + (_moveInputVector * JumpScalableForwardSpeed);

                                _jumpRequested = false;
                                _jumpConsumed = true;
                                _jumpedThisFrame = true;

                                TransitionToState(CharacterState.Default);
                                _wallRunCoyoteTimer = 0f;

                                // Only hands that were actually holding on get a cooldown
                                if (isGrabbingL)
                                {
                                    LeftHandController.StartReleaseCooldown();
                                }
                                else
                                {
                                    LeftHandController.StopGrab();
                                }

                                if (isGrabbingR)
                                {
                                    RightHandController.StartReleaseCooldown();
                                }
                                else
                                {
                                    RightHandController.StopGrab();
                                }

                                isGrabbingL = false;
                                isGrabbingR = false;
                            }
                        }
                        break;
                    }

                case CharacterState.WallRunning:
                    {
                        // Keep the jump-press timer running so a stale buffered press can't fire a wall jump
                        _timeSinceJumpRequested += deltaTime;

                        HandleWallRunning(ref currentVelocity, deltaTime);

                        // Wall run jump (only a recent press counts)
                        if (_jumpRequested && CurrentCharacterState == CharacterState.WallRunning)
                        {
                            if (!_jumpConsumed && _timeSinceJumpRequested <= WallJumpBufferTime)
                            {
                                Motor.ForceUnground();

                                // WALL JUMP: Preserve ALL momentum and add boost
                                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);

                                // WALL BHOP: a jump right after touching the wall gives a small speed bonus
                                float wallBhopBonus = GetWallBhopBonusSpeed();
                                if (wallBhopBonus > 0f && horizontalVelocity.sqrMagnitude > 0.0001f)
                                {
                                    horizontalVelocity += horizontalVelocity.normalized * wallBhopBonus;
                                    _bhopBonusBank += wallBhopBonus;
                                }

                                // Jump away from the wall by REDIRECTING the horizontal velocity: the away force only sets the
                                // turn angle, the horizontal speed (including any wall bhop bonus) stays exactly the same
                                float horizontalSpeed = horizontalVelocity.magnitude;
                                Vector3 awayDirection = horizontalSpeed > 0.01f
                                    ? (horizontalVelocity + (_wallRunNormal * WallRunJumpAwayForce)).normalized
                                    : _wallRunNormal;

                                // Slow or stationary wall jumps still get pushed off at the away force
                                float launchSpeed = horizontalSpeed > 0.01f ? horizontalSpeed : WallRunJumpAwayForce;

                                currentVelocity = (awayDirection * launchSpeed) + (Motor.CharacterUp * WallRunJumpHeight);

                                _jumpRequested = false;
                                _jumpConsumed = true;
                                _jumpedThisFrame = true;

                                TransitionToState(CharacterState.Default);
                                _wallRunCoyoteTimer = 0f;
                            }
                        }
                        break;
                    }
                case CharacterState.Crawling:
                    {
                        _jumpedThisFrame = false;
                        _timeSinceJumpRequested += deltaTime;

                        HandleCrawling(ref currentVelocity, deltaTime);

                        if (_jumpRequested)
                        {
                            if (!_jumpConsumed && (Motor.GroundingStatus.IsStableOnGround || _timeSinceLastAbleToJump <= JumpPostGroundingGraceTime))
                            {
                                Vector3 jumpDirection = Motor.CharacterUp;
                                if (Motor.GroundingStatus.FoundAnyGround && !Motor.GroundingStatus.IsStableOnGround)
                                {
                                    jumpDirection = Motor.GroundingStatus.GroundNormal;
                                }

                                Motor.ForceUnground();

                                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(currentVelocity, Motor.CharacterUp);
                                currentVelocity = horizontalVelocity + (jumpDirection * JumpUpSpeed);

                                _bhopPending = false;
                                _jumpRequested = false;
                                _jumpConsumed = true;
                                _jumpedThisFrame = true;
                            }
                        }

                        if (!Motor.GroundingStatus.IsStableOnGround)
                        {
                            TransitionToState(CharacterState.Default);
                        }
                        break;
                    }
            }
        }





        /// END OF SORT THIS OUT FUCKIN MESS SECTION





        /// <summary>
        /// (Called by KinematicCharacterMotor during its update cycle)
        /// This is called after the character has finished its movement update
        /// </summary>
        public void AfterCharacterUpdate(float deltaTime)
        {
            // Tick the bhop landing window timer
            _timeSinceLastLanding += deltaTime;

            if (_wallRunBlockTimer > 0f) _wallRunBlockTimer -= deltaTime;
            if (_wallRunCoyoteTimer > 0f)
            {
                _wallRunCoyoteTimer = Motor.GroundingStatus.IsStableOnGround ? 0f : _wallRunCoyoteTimer - deltaTime;
            }

            // Handle jump input buffer expiry. This must run every frame regardless of character
            // state so a buffered jump (e.g. pressed just before landing, or just before touching
            // a wall while sliding/wall-running) reliably expires after JumpPreGroundingGraceTime,
            // instead of only being checked while in the Default state.
            if (_jumpRequested && _timeSinceJumpRequested > JumpPreGroundingGraceTime)
            {
                _jumpRequested = false;
            }

            switch (CurrentCharacterState)
            {
                case CharacterState.Default:
                    {
                        // Handle jump-related values
                        {
                            if (AllowJumpingWhenSliding ? Motor.GroundingStatus.FoundAnyGround : Motor.GroundingStatus.IsStableOnGround)
                            {
                                // If we're on a ground surface, reset jumping values
                                if (!_jumpedThisFrame)
                                {
                                    _jumpConsumed = false;
                                }
                                _timeSinceLastAbleToJump = 0f;
                            }
                            else
                            {
                                // Keep track of time since we were last able to jump (for grace period)
                                _timeSinceLastAbleToJump += deltaTime;
                            }
                        }

                        // Handle uncrouching
                        if (_isCrouching && !_shouldBeCrouching)
                        {
                            // Do an overlap test with the character's standing height to see if there are any obstructions
                            Motor.SetCapsuleDimensions(0.5f, 2f, 1f);
                            if (Motor.CharacterOverlap(
                                Motor.TransientPosition,
                                Motor.TransientRotation,
                                _probedColliders,
                                Motor.CollidableLayers,
                                QueryTriggerInteraction.Ignore) > 0)
                            {
                                // If obstructions, just stick to crouching dimensions
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                            }
                            else
                            {
                                // If no obstructions, uncrouch
                                MeshRoot.localScale = new Vector3(1f, 1f, 1f);
                                _isCrouching = false;
                            }
                        }
                        break;
                    }
                case CharacterState.Sliding:
                    {
                        // Handle uncrouching
                        if (_isCrouching && !_shouldBeCrouching)
                        {
                            // Do an overlap test with the character's standing height to see if there are any obstructions
                            Motor.SetCapsuleDimensions(0.5f, 2f, 1f);
                            if (Motor.CharacterOverlap(
                                Motor.TransientPosition,
                                Motor.TransientRotation,
                                _probedColliders,
                                Motor.CollidableLayers,
                                QueryTriggerInteraction.Ignore) > 0)
                            {
                                // If obstructions, just stick to crouching dimensions
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                            }
                            else
                            {
                                // If no obstructions, uncrouch
                                MeshRoot.localScale = new Vector3(1f, 1f, 1f);
                                _isCrouching = false;
                            }
                        }

                        if (!_isCrouching)
                        {
                            StopSlide();
                        }
                        break;
                    }
                case CharacterState.Crawling:
                    {
                        // Jump-related values
                        if (Motor.GroundingStatus.IsStableOnGround)
                        {
                            if (!_jumpedThisFrame)
                            {
                                _jumpConsumed = false;
                            }
                            _timeSinceLastAbleToJump = 0f;
                        }
                        else
                        {
                            _timeSinceLastAbleToJump += deltaTime;
                        }

                        // Handle uncrouching (stays crawling if something is overhead)
                        if (_isCrouching && !_shouldBeCrouching)
                        {
                            Motor.SetCapsuleDimensions(0.5f, 2f, 1f);
                            if (Motor.CharacterOverlap(
                                Motor.TransientPosition,
                                Motor.TransientRotation,
                                _probedColliders,
                                Motor.CollidableLayers,
                                QueryTriggerInteraction.Ignore) > 0)
                            {
                                Motor.SetCapsuleDimensions(0.5f, CrouchedCapsuleHeight, CrouchedCapsuleHeight * 0.5f);
                            }
                            else
                            {
                                MeshRoot.localScale = new Vector3(1f, 1f, 1f);
                                _isCrouching = false;
                            }
                        }

                        if (!_isCrouching)
                        {
                            TransitionToState(CharacterState.Default);
                        }
                        break;
                    }
            }
        }


        public void PostGroundingUpdate(float deltaTime)
        {
            // Handle landing and leaving ground
            if (Motor.GroundingStatus.IsStableOnGround && !Motor.LastGroundingStatus.IsStableOnGround)
            {
                OnLanded();
            }
            else if (!Motor.GroundingStatus.IsStableOnGround && Motor.LastGroundingStatus.IsStableOnGround)
            {
                OnLeaveStableGround();
            }

            // Store velocity while airborne for bounce calculation
            if (!Motor.GroundingStatus.IsStableOnGround)
            {
                _velocityBeforeLanding = Motor.BaseVelocity;
            }
        }

        public bool IsColliderValidForCollisions(Collider coll)
        {
            if (IgnoredColliders.Count == 0)
            {
                return true;
            }

            if (IgnoredColliders.Contains(coll))
            {
                return false;
            }

            return true;
        }

        public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
        {
        }

        public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, ref HitStabilityReport hitStabilityReport)
        {
        }

        public void AddVelocity(Vector3 velocity)
        {
            switch (CurrentCharacterState)
            {
                case CharacterState.Default:
                    {
                        _internalVelocityAdd += velocity;
                        break;
                    }
            }
        }

        public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint, Vector3 atCharacterPosition, Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport)
        {
        }

        protected void OnLanded()
        {
            _isDashing = false;

            // BHOP WINDOW: Start the tight timing window for a speed-gaining jump.
            // No speed is gained automatically on landing anymore - it's entirely up to jump timing.
            _timeSinceLastLanding = 0f;
            _bhopPending = true;
            _wasSlidingOnLanding = CurrentCharacterState == CharacterState.Sliding;

            // Check if player should bounce on landing
            if (EnableBounce && _jumpHeld && !Motor.LastGroundingStatus.IsStableOnGround)
            {
                // Get the surface normal we landed on
                Vector3 bounceNormal = Motor.GroundingStatus.GroundNormal;

                // Calculate the speed at which player was moving toward the surface
                // Project velocity onto the inverse of the surface normal (downward component relative to surface)
                float impactSpeed = Mathf.Abs(Vector3.Dot(_velocityBeforeLanding, -bounceNormal));

                // Scale bounce speed based on impact speed
                float scaledBounceSpeed = impactSpeed * BounceSpeedMultiplier;

                // Clamp to min/max values
                scaledBounceSpeed = Mathf.Clamp(scaledBounceSpeed, MinBounceSpeed, MaxBounceSpeed);

                // Build momentum based on the size of the bounce
                // AddMomentumFromBounce(scaledBounceSpeed);

                Vector3 bounceVelocity = bounceNormal * scaledBounceSpeed;

                // Get the tangential (parallel to surface) component of velocity to preserve
                Vector3 tangentialVelocity = Vector3.ProjectOnPlane(_velocityBeforeLanding, bounceNormal);

                // Combine bounce with preserved tangential velocity
                Vector3 finalBounceVelocity = bounceVelocity + (tangentialVelocity * BounceVelocityRedirection);

                // CRITICAL: Set velocity directly by canceling current velocity and applying new one
                // Motor.BaseVelocity is the current velocity at landing (should be ~0 after ground snap)
                _internalVelocityAdd = finalBounceVelocity - Motor.BaseVelocity;

                // Set bouncing state to reduce air control
                _isBouncing = true;

                // Force unground to allow the bounce to take effect
                Motor.ForceUnground();
            }
            else
            {
                _isBouncing = false;
            }
        }

        /// <summary>
        /// Called when the fish being wrangled is captured. Releases both hands and clears the fish reference.
        /// The release cooldown stops the hands from instantly re-grabbing the fish before it is destroyed.
        /// </summary>
        public void OnFishCaptured()
        {
            currentFish = null;

            if (isGrabbingL || isGrabbingR)
            {
                _lastGrabReleaseTime = Time.time;
            }

            isGrabbingL = false;
            isGrabbingR = false;

            LeftHandController.StartReleaseCooldown();
            RightHandController.StartReleaseCooldown();
        }

        protected void OnLeaveStableGround()
        {
        }

        public void OnDiscreteCollisionDetected(Collider hitCollider)
        {
        }
    }
}