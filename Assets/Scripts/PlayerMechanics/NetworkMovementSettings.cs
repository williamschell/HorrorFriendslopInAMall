using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public class NetworkMovementSettings : NetworkBehaviour
{
[Header("Speed")]
    [Tooltip("character speed m/s")]
    public float MoveSpeed = 4.0f;
    [Tooltip("sprint speed m/s")]
    public float SprintSpeed = 10.0f;
    [Tooltip("rotation")]
    public float RotationSpeed = 1.0f;
    [Tooltip("accel & decel")]
    public float SpeedChangeRate = 10.0f;
    [SerializeField] private NetworkStaminaBar staminaBar;
    public float runStaminaDrain = 1.0f;

    [Space(10)]
    [Tooltip("jump height")]
    public float JumpHeight = 1.2f;
    [Tooltip("character gravity")]
    public float Gravity = -15.0f;

    [Space(10)]
    [Tooltip("jump reset")]
    public float JumpTimeout = 0.1f;
    [Tooltip("air time")]
    public float FallTimeout = 0.15f;


    [Header("Player Ground")]
    [Tooltip("ground check")]
    public bool Grounded = true;
            // Will we have rough terrain?
    [Tooltip("Useful for rough ground")]
	public float GroundedOffset = -0.14f;
    [Tooltip("match character radius")]
    public float GroundRadius = 0.5f;
    [Tooltip("what layer is used as ground")]
    public LayerMask GroundLayers;

    [Header("Crouch")]
    public float crouchSpeed = 2.5f;
    public float crouchSpeedMultiplier = 0.5f;
    [Range(0.1f, 0.9f)] public float crouchHeightPercentage = 0.05f;
    public float crouchTransitionSpeed = 10f;
    public Transform crouchView;

    private float standHeight;
    private float targetHeight;
    private Vector3 cameraStandposition;
    private Vector3 cameraCrouchposition;

    

    [Header("Cinemachine")]
    [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
    public GameObject CinemachineCameraTarget;
    [Tooltip("how high can look up")]
    public float TopClamp = 90.0f;
    [Tooltip("how far can look down")]
    public float BottomClamp = -90.0f;

    //cinemachine
    private float _cinemachineTargetPitch;

    //player
    private float _speed;
    private float _rotationVelocity;
    private float _verticalVelocity;
    private float _terminalVelocity = 53.0f;

    //timeout deltatime
    private float _jumpTimeoutDelta;
    private float _fallTimeDelta;


#if ENABLE_INPUT_SYSTEM
    private PlayerInput _playerInput;
#endif
    private CharacterController _controller;
    private NetworkGetAround _input;
    private GameObject _mainCamera;

    private const float _threshold = 0.01f;

    private bool IsCurrentDeviceMouse
    {
        get
        {
            #if ENABLE_INPUT_SYSTEM
            return _playerInput.currentControlScheme == "KeyboardMouse";
            #else
            return false;
            #endif
        }
    }

    private void Start()
    {
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<NetworkGetAround>();
        standHeight = _controller.height;
        targetHeight = standHeight;

#if ENABLE_INPUT_SYSTEM
        _playerInput = GetComponent<PlayerInput>();
#else
        Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

        //reset timeouts are on
        _jumpTimeoutDelta = JumpTimeout;
        _fallTimeDelta = FallTimeout;

        if (crouchView != null)
        {
            cameraStandposition = crouchView.localPosition;

            cameraCrouchposition = new Vector3(
                cameraStandposition.x,
                cameraStandposition.y * crouchHeightPercentage,
                cameraStandposition.z
            );
        }

    }

        public override void OnStartLocalPlayer()
    {
        if (CinemachineCameraTarget != null) {
            CinemachineCameraTarget.gameObject.SetActive(true);
            Debug.Log("camera SHOULD be on....", CinemachineCameraTarget);
        }
    }

    private void Update()
    {
        if (!isLocalPlayer) return;
        
        JumpAndGravity();
        GroundedCheck();
        Move();
        Crouch();
    }

    private void LateUpdate()
    {
        CameraRotation();
    }

    private void GroundedCheck()
    {
        // set sphere position with offset
        Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
        Grounded = Physics.CheckSphere(spherePosition, GroundRadius, GroundLayers, QueryTriggerInteraction.Ignore);
        //Gizmos.DrawSphere(spherePosition, GroundRadius);
    }

    private void CameraRotation()
    {
        // if input
        if(_input.look.sqrMagnitude >= _threshold)
        {
            // don't multi mouse input by Time.deltaTime
            float deltaTimeMuliplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

            _cinemachineTargetPitch += _input.look.y * RotationSpeed * deltaTimeMuliplier;
            _rotationVelocity = _input.look.x * RotationSpeed * deltaTimeMuliplier;

            // clamp pitch rotation
            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

            // update cinemachine target pitch
            CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);

            // rotate player left & right
            transform.Rotate(Vector3.up * _rotationVelocity);
        }
    }

    private void Move()
    {
        // set target speed based on move speed, sprint speed, and if sprint is pressed
        float targetSpeed = MoveSpeed;
       
       // set target speed based on move speed, crouch speed, and if crouch is pressed
        bool isCrouching = targetHeight < standHeight;
        
        if(isCrouching)
        {
            targetSpeed = crouchSpeed;
        }

        else if(_input.sprint && _input.move != Vector2.zero)
        {
            // check stamina before sprint
            float activeDrain = runStaminaDrain * Time.deltaTime;
            bool canRun = staminaBar.HasSufficientStamina(activeDrain);

            if (canRun)
            {
                targetSpeed = SprintSpeed;
                staminaBar.CmdUseStamina(activeDrain);
            }
            else
            {
                targetSpeed = MoveSpeed;
            }
        }

        if (_input.move == Vector2.zero) 
        {
            targetSpeed = 0.0f;
        }

        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

        float speedOffset = 0.1f;
        float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

        if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed +speedOffset)
        {
            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
            _speed = Mathf.Round(_speed *1000f) / 1000f;
        }
        else
        {
            _speed = targetSpeed;
        }

        Vector3 inputDirection = Vector3.zero;
        if (_input.move != Vector2.zero)
        {
            inputDirection = transform.right * _input.move.x + transform.forward * _input.move.y;
        }

        _controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

        // float speedOffset = 0.1f;
        // float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

        // // accel or decel to target speed
        // if(currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
        // {
        //     // curved, realistic result
        //     // T in Lerp is clamped, don't need to clamp speed
        //     _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

        //     // round speed to 3 decimal
        //     _speed = Mathf.Round(_speed * 1000f) / 1000f;
        // }
        // else
        // {
        //     _speed = targetSpeed;
        // }
        //  // if input says sprinting
        //     // THEN ask Stamina Bar, do we have sufficient stamina to sprint?
        //     // IF YES, tell Stamina Bar to use Stamina
        //         // THEN set targetSpeed (currentSpeed) to SprintSpeed
        //         // IF NO, set targetSpeed to moveSpeed
        //     // IF input NOT sprinting, set targetSpeed to moveSpeed
        // if(_input.sprint && _input.move != Vector2.zero)
        // {
        //     float activeDrain = runStaminaDrain * Time.deltaTime;
        //     bool canRun = staminaBar.HasSufficientStamina(activeDrain);

        //     if (canRun)
        //     {
        //     //Debug.Log("yessir");
        //         _speed = SprintSpeed;
        //         staminaBar.UseStamina(runStaminaDrain);
        //     }
        //     else
        //     {
        //        // Debug.Log("too tired");
        //        _speed = MoveSpeed;
        //     }
        // }
        // else
        // {
        //     _speed = MoveSpeed;
        // }
            

        // // normalise input direction
        // Vector3 inputDirection = new Vector3(_input.move.x,0.0f, _input.move.y). normalized;

        // // Vector2's != operator uses approximation so not floating point error prone; cheaper than magnitude
        // // rotate the player when the player is moving if move input
        // if (_input.move != Vector2.zero)
        // {
        //     // move
        //     inputDirection = transform.right * _input.move.x + transform.forward *_input.move.y;
        // }
        // else
        // {
        //     inputDirection = Vector3.zero;
        // }
        
        // // move player
        // _controller.Move(inputDirection.normalized * (_speed *Time.deltaTime) + new Vector3( 0.0f, _verticalVelocity, 0.01f) *Time.deltaTime);
    }

    private void JumpAndGravity()
    {
        Debug.Log("Movement settings jump and gravity called... grounded: " + Grounded);  
        if (Grounded)
        {
            Debug.Log("Movement settings grounded is true");  
            // reset fall timeout timer
            _fallTimeDelta = FallTimeout;

            // stop velecity dropping infinitely when grounded
            // if (_verticalVelocity <0.0f)
            // {
            //     _verticalVelocity = -2f;
            // }

            // jump
            if (_input.jump/*&& _jumpTimeoutDelta <=0.0f*/)
            {
                Debug.Log("Movement settings jump is true");             // square root of H * -2 * G = how much velocity needed to reach desired height
                _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
            }

            // jump timeout
            if (_jumpTimeoutDelta >= 0.0f)
            {
                _jumpTimeoutDelta -= Time.deltaTime;
            }
        }
        else
        {
            // reset jump timeout timer
            _jumpTimeoutDelta = JumpTimeout;

            // fall timeout
            if (_fallTimeDelta >= 0.0)
            {
                _fallTimeDelta -= Time.deltaTime;
            }

            // if not grounded don't jump
            _input.jump = false;
        }

        // apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
        if (_verticalVelocity < _terminalVelocity)
        {
            _verticalVelocity += Gravity * Time.deltaTime;
        }
    }


     private void Crouch()
    {
        if (_input. crouch)
        {
            targetHeight = standHeight * crouchHeightPercentage;

        }
        else
        {
            targetHeight = standHeight;
        }
        
         // Smoothly adjust character controller height over time
        float currentHeight = Mathf.Lerp(_controller.height, targetHeight, Time.deltaTime * crouchTransitionSpeed);
        _controller.height = currentHeight;

        // FIX FLOATING BUG: Adjust center so the player's feet stay locked to the ground
        float heightDifference = standHeight - currentHeight;
        _controller.center = new Vector3(0, (standHeight / 2) - (heightDifference / 2), 0);

        // Select destination offset and smoothly transition
        if(crouchView != null)
        {
            Vector3 targetCamPos = (targetHeight < standHeight) ? cameraCrouchposition : cameraStandposition;
            crouchView. localPosition = Vector3.Lerp(crouchView.localPosition, targetCamPos, Time.deltaTime * crouchTransitionSpeed);
        }

        float moveX = Input.GetAxis("Horizontal");
        float moveZ = Input.GetAxis("Vertical");

        // DYNAMIC SPEED: Check if crouching to choose the correct speed limit
        // bool isCrouching = targetHeight < originalHeight;
        // float currentSpeed = isCrouching ? crouchSpeed : walkSpeed;
    }

    private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
    {
        if (lfAngle < -360f) lfAngle += 360f;
        if (lfAngle > 360f) lfAngle -= 360f;
        return Mathf.Clamp(lfAngle, lfMin, lfMax);
    }


}
