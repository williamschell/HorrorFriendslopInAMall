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
    [Range(0.1f, 0.9f)] public float crouchHeightPercentage = 0.5f;
    public float crouchTransitionSpeed = 10f;
    public Transform crouchView;

    private float standHeight;
    private float targetHeight;
    private Vector3 cameraStandposition;
    private Vector3 cameraCrouchposition;

     [Header("Animation")]
     public Animator animator;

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
    private HumanCocoon _cocoon;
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

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
        staminaBar = GetComponent<NetworkStaminaBar>();
        _cocoon = GetComponent<HumanCocoon>();
        _input = GetComponent<NetworkGetAround>();

        // every copy starts with its eyes/ears OFF. only the local player turns theirs back on (OnStartLocalPlayer).
        // without this, a prefab saved with its camera active (Influencer, SecurityGuard) renders on everyone
        // else's screen too, and whichever camera draws last "wins", which randomly broke other players' views (e.g. the alien's)
        foreach (Camera cam in GetComponentsInChildren<Camera>(true))
        {
            if (cam.targetTexture != null) continue; // render-texture cameras (photos etc) aren't a player view
            cam.enabled = false;
            disabledViews.Add(cam);
        }
        foreach (AudioListener listener in GetComponentsInChildren<AudioListener>(true))
        {
            listener.enabled = false;
            disabledViews.Add(listener);
        }

        // Clear inputs on clones right away
        if (!isLocalPlayer && _input != null)
        {
            _input.crouch = false;
            _input.sprint = false;
            _input.jump = false;
        }
    }

    private void Start()
    {
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<NetworkGetAround>();
       
       if (!isLocalPlayer) return;
    if (_controller != null && _controller.height > 0.1f)
    {
        standHeight = _controller.height;
    }
    else
    {
        standHeight = 2.0f; // Standard Unity character controller height
    }
        targetHeight = standHeight;

    #if ENABLE_INPUT_SYSTEM
        Debug.Log("assigning player input reference");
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

        // this one is ours: switch the view + listener back on
        foreach (Behaviour view in disabledViews)
            if (view != null) view.enabled = true;
    }

    // cameras / audio listeners switched off in Awake, re-enabled only for the local player
    private readonly System.Collections.Generic.List<Behaviour> disabledViews = new System.Collections.Generic.List<Behaviour>();

    // remote copies don't run Move(), so they work out their animation speed from how far the synced transform moved
    private Vector3 _lastRemotePosition;
    private bool _hasRemotePosition;
    private float _remoteSpeed;

    private void Update()
    {
        if (!isLocalPlayer)
        {
            UpdateRemoteAnimation();
            return;
        }

        // cocooned: LateUpdate still lets you look around, but no moving
        if (_cocoon != null && _cocoon.isCocooned)
        {
            if (animator != null) animator.SetFloat("Speed", 0f);
            return;
        }
        
        GroundedCheck();
        Crouch();
        JumpAndGravity();
        Move();
        
    }

    private void UpdateRemoteAnimation()
    {
        if (animator == null) return;

        Vector3 position = transform.position;
        if (_hasRemotePosition && Time.deltaTime > 0f)
        {
            Vector3 delta = position - _lastRemotePosition;
            delta.y = 0f;
            float measured = delta.magnitude / Time.deltaTime;
            // network updates arrive in steps, so smooth it out or the legs stutter between idle and walk
            _remoteSpeed = Mathf.Lerp(_remoteSpeed, measured, Time.deltaTime * SpeedChangeRate);
        }
        _lastRemotePosition = position;
        _hasRemotePosition = true;

        animator.SetFloat("Speed", _remoteSpeed);
    }

    private void LateUpdate()
    {
        if (!isLocalPlayer) return;

        CameraRotation();
    }

    private void GroundedCheck()
    {
        // set sphere position with offset
        //Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
        //Grounded = Physics.CheckSphere(spherePosition, GroundRadius, GroundLayers, QueryTriggerInteraction.Ignore);
        Grounded = Physics.Raycast(transform.position, -Vector3.up, 0.1f);
        Debug.Log(Grounded + ": WHETHER OR NOT IM GROUNDED RN FR");
    }

    private void OnDrawGizmosSelected()
    {
        Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
        Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

        // Turn green if grounded, red if flying/floating
        Gizmos.color = Grounded ? transparentGreen : transparentRed;

        Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
        Gizmos.DrawSphere(spherePosition, GroundRadius);
    }

    private void CameraRotation()
    {
        // if input
        if(_input.look.sqrMagnitude >= _threshold)
        {
            // don't multi mouse input by Time.deltaTime
            float deltaTimeMuliplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

            _cinemachineTargetPitch += -1* _input.look.y * RotationSpeed * deltaTimeMuliplier;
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
        // Set target speed based on move speed, sprint speed, and if sprint is pressed
        float targetSpeed = MoveSpeed;
       
        // Set target speed based on move speed, crouch speed, and if crouch is pressed
        bool isCrouching = targetHeight < (standHeight - 0.05f);
        
        if (isCrouching)
        {
            targetSpeed = crouchSpeed;
            staminaBar.CmdSetSprintingState(false); // Can't sprint while crouching
       
            if (_input.sprint) Debug.LogWarning("Cannot sprint because the script thinks you are CROUCHING!");

        }
        else if (_input.sprint && _input.move != Vector2.zero)
        {
            // Read the local client copy of the SyncVar property
            if (staminaBar.CurrentStamina > 0.0f) 
            {
                targetSpeed = SprintSpeed;
                staminaBar.CmdSetSprintingState(true); // Alert the server we are running
                // footsteps while sprinting are loud: pings the alien every ~1.25s (throttled inside)
                NoiseAlerts.Report(NoiseKind.Sprint);
                Debug.Log("Movement script SUCCESSFULLY activated Sprint Speed!");
            }
            else
            {
                // targetSpeed = MoveSpeed;
                staminaBar.CmdSetSprintingState(false); // Stop running out of stamina
                Debug.Log("Sprint failed: Not enough stamina.");
            }
        }
        else
        {
            // Default condition: We aren't trying to run, notify server to recharge
            staminaBar.CmdSetSprintingState(false);
        }

        if (_input.move == Vector2.zero) 
        {
            targetSpeed = 0.0f;
            staminaBar.CmdSetSprintingState(false); // Can't sprint if stationary
        }

        float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;
        float speedOffset = 0.1f;
        float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

        if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
        {
            _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
            _speed = Mathf.Round(_speed * 1000f) / 1000f;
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
    
        // not every character has an animator hooked up yet (Dave, Influencer, Security Guard)
        if (animator != null) animator.SetFloat("Speed", _speed);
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
            if (_verticalVelocity <0.0f)
            {
                _verticalVelocity = -2f;
            }

            // jump
            if (_input.jump && _jumpTimeoutDelta <=0.0f)
            {
                Debug.Log("Movement settings jump is true");             // square root of H * -2 * G = how much velocity needed to reach desired height
                _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

                _input.jump = false; // Reset jump input to prevent continuous jumping

                // the alien hears jumps
                NoiseAlerts.Report(NoiseKind.Jump);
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
            Debug.Log("Can't jump");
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
        if (_input.crouch)
        {
            targetHeight = standHeight * crouchHeightPercentage;
        }
        else
        {
            targetHeight = standHeight;
        }
        
        // Smoothly adjust character controller height over time
        float currentHeight = Mathf.Lerp(_controller.height, targetHeight, Time.deltaTime * crouchTransitionSpeed);
        
        // If you are NOT pressing crouch, and you are within 0.05 meters of full height, force it to stand up completely!
        if (!_input.crouch && (standHeight - currentHeight) < 0.05f)    {
            currentHeight = standHeight;
        }
            // If you ARE crouching, and you are close to the target, snap it down cleanly
        else if (_input.crouch && Mathf.Abs(currentHeight - targetHeight) < 0.05f)
        {
            currentHeight = targetHeight;
        }
        
        _controller.height = currentHeight;

        // FIX FLOATING BUG: Adjust center so the player's feet stay locked to the ground
        float heightDifference = standHeight - currentHeight;
        _controller.center = new Vector3(0, (standHeight / 2) - (heightDifference / 2), 0);

        // Select destination offset and smoothly transition
        if(crouchView != null)
        {
            Vector3 targetCamPos = (currentHeight < standHeight - 0.05f) ? cameraCrouchposition : cameraStandposition;
            crouchView.localPosition = Vector3.Lerp(crouchView.localPosition, targetCamPos, Time.deltaTime * crouchTransitionSpeed);
            
            if (Vector3.Distance(crouchView.localPosition, targetCamPos) < 0.01f)
            {
                crouchView.localPosition = targetCamPos;
            }
        }
    }

    private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
    {
        if (lfAngle < -360f) lfAngle += 360f;
        if (lfAngle > 360f) lfAngle -= 360f;
        return Mathf.Clamp(lfAngle, lfMin, lfMax);
    }
}
