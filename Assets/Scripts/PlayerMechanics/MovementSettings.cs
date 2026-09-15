using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
    
public class MovementSettings : MonoBehaviour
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
    public StaminaBar staminaBar;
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
    private GetAround _input;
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
        _input = GetComponent<GetAround>();
#if ENABLE_INPUT_SYSTEM
        _playerInput = GetComponent<PlayerInput>();
#else
        Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

        //reset timeouts are on
        _jumpTimeoutDelta = JumpTimeout;
        _fallTimeDelta = FallTimeout;
    }

    private void Update()
    {
        JumpAndGravity();
        GroundedCheck();
        Move();
    }

    private void LateUpdate()
    {
        CameraRotation();
    }

    private void GroundedCheck()
    {
        // set sphere posistion with offset
        Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
        Grounded = Physics.CheckSphere(spherePosition, GroundRadius, GroundLayers, QueryTriggerInteraction.Ignore);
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
        float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;
        // here is where we implement stamina: 

        // no input > set speed to 0
        if(_input.move == Vector2.zero) targetSpeed = 0.0f;

        // refrencing current horizontal velocity
        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

        float speedOffset = 0.1f;
        float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

        // accel or decel to target speed
        if(currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
        {
            // curved, realistic result
            // T in Lerp is clamped, don't need to clamp speed
            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

            // round speed to 3 decimal
            _speed = Mathf.Round(_speed * 1000f) / 1000f;
        }
        else
        {
            _speed = targetSpeed;
        }
         // if input says sprinting
            // THEN ask Stamina Bar, do we have sufficient stamina to sprint?
            // IF YES, tell Stamina Bar to use Stamina
                // THEN set targetSpeed (currentSpeed) to SprintSpeed
                // IF NO, set targetSpeed to moveSpeed
            // IF input NOT sprinting, set targetSPeed to moveSpeed
        if(_input.sprint == true)
        {
            bool canRun = staminaBar.HasSufficientStamina(runStaminaDrain);

            if (canRun)
            {
                _speed = SprintSpeed;
                staminaBar.UseStamina(runStaminaDrain);
            }
            else
            {
                Debug.Log("too tired");
            }
            
        }

        // normalise input direction
        Vector3 inputDirection = new Vector3(_input.move.x,0.0f, _input.move.y). normalized;

        // Vector2's != operator uses approximation so not floating point error prone; cheaper than magnitude
        // rotate the player when the player is moving if move input
        if (_input.move != Vector2.zero)
        {
            // move
            inputDirection = transform.right * _input.move.x + transform.forward *_input.move.y;
        }
        
        // move player
        _controller.Move(inputDirection.normalized * (_speed *Time.deltaTime) + new Vector3( 0.0f, _verticalVelocity, 0.01f) *Time.deltaTime);
    }

    private void JumpAndGravity()
    {
        if (Grounded)
        {
            // reset fall timeout timer
            _fallTimeDelta = FallTimeout;

            // stop velecity dropping infinitely when grounded
            if (_verticalVelocity <0.0f)
            {
                _verticalVelocity = -2f;
            }

            // jump
            if (_input.jump && _jumpTimeoutDelta <=0.0f)
            {
                // square root of H * -2 * G = how much velocity needed to reach desired height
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

    private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
    {
        if (lfAngle < -360f) lfAngle += 360f;
        if (lfAngle > 360f) lfAngle -= 360f;
        return Mathf.Clamp(lfAngle, lfMin, lfMax);
    }


}