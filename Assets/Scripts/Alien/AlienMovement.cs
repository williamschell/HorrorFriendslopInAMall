using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class AlienMovement : NetworkBehaviour
{
    [Header("references")]
    public Transform cameraRoot;
    public GameObject model;

    [Header("speed")]
    public float walkSpeed = 4f;
    public float runSpeed = 8f;
    public float gravity = 20f;

    [Header("looking")]
    public float mouseSensitivity = 0.1f;
    public float maxLookAngle = 85f;

    [Header("wall walking")]
    [Tooltip("how far past the body to look for a wall to climb")]
    public float wallCheckDistance = 0.6f;
    [Tooltip("how far below the feet still counts as standing on something")]
    public float groundCheckDistance = 0.25f;
    [Tooltip("how fast the alien tilts to match a new surface")]
    public float surfaceAlignSpeed = 8f;
    [Tooltip("seconds without a surface before normal gravity takes over")]
    public float fallOffDelay = 0.3f;
    [Tooltip("after letting go, seconds before it can stick to things again")]
    public float letGoCooldown = 0.5f;
    public LayerMask walkableLayers = ~0;

    Rigidbody rb;
    CapsuleCollider capsule;

    Vector3 surfaceUp = Vector3.up;
    float pitch;
    float pendingYaw;
    Vector2 moveInput;
    bool running;
    bool letGoPressed;
    float airTime;
    float stickCooldown;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();

        rb.isKinematic = true;
        rb.useGravity = false;    
        rb.freezeRotation = true; 

        Footsteps steps = GetComponent<Footsteps>();
        if (steps == null) steps = gameObject.AddComponent<Footsteps>();
        steps.isAlien = true;
    }

    public override void OnStartLocalPlayer()
    {
        if (cameraRoot != null) cameraRoot.gameObject.SetActive(true);
        if (model != null) model.SetActive(false);

        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        Cursor.lockState = CursorLockMode.Locked;

        // talking sends out ultrasound scans (only the local alien sees them)
        if (GetComponent<AlienUltrasound>() == null) gameObject.AddComponent<AlienUltrasound>();
    }

    void Update()
    {
        if (!isLocalPlayer) return;

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
            pendingYaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -maxLookAngle, maxLookAngle);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        moveInput = Vector2.zero;
        if (keyboard.wKey.isPressed) moveInput.y += 1f;
        if (keyboard.sKey.isPressed) moveInput.y -= 1f;
        if (keyboard.dKey.isPressed) moveInput.x += 1f;
        if (keyboard.aKey.isPressed) moveInput.x -= 1f;
        running = keyboard.leftShiftKey.isPressed;

        if (keyboard.spaceKey.wasPressedThisFrame) letGoPressed = true;
    }


    void FixedUpdate()
    {
        if (!isLocalPlayer) return;

        float dt = Time.fixedDeltaTime;
        Quaternion rot = rb.rotation;
        Vector3 up = rot * Vector3.up;
        Vector3 center = rb.position + rot * capsule.center;
        float halfHeight = Mathf.Max(capsule.height * 0.5f, capsule.radius);
        float castRadius = capsule.radius * 0.9f;

        if (stickCooldown > 0f) stickCooldown -= dt;

        if (letGoPressed)
        {
            letGoPressed = false;
            if (Vector3.Angle(surfaceUp, Vector3.up) > 1f)
            {
                surfaceUp = Vector3.up;
                stickCooldown = letGoCooldown;
            }
        }

        bool canStick = stickCooldown <= 0f;

    
        bool grounded = Physics.SphereCast(center, castRadius, -up, out RaycastHit ground,
            halfHeight - castRadius + groundCheckDistance, walkableLayers, QueryTriggerInteraction.Ignore);

        bool onSurface = grounded && canStick;
        if (onSurface)
        {
            surfaceUp = ground.normal;
            airTime = 0f;
        }
        else
        {
            airTime += dt;
            if (airTime > fallOffDelay) surfaceUp = Vector3.up;
        }

        Vector3 moveDir = MoveDirection(rot, surfaceUp);
        if (canStick && moveDir.sqrMagnitude > 0.01f &&
            Physics.Raycast(center, moveDir, out RaycastHit wall, capsule.radius + wallCheckDistance, walkableLayers, QueryTriggerInteraction.Ignore) &&
            wall.collider.GetComponentInParent<NetworkIdentity>() == null &&
            Vector3.Angle(wall.normal, surfaceUp) > 45f)
        {
            surfaceUp = wall.normal;
            airTime = 0f;
        }

        rot = rot * Quaternion.Euler(0f, pendingYaw, 0f);
        pendingYaw = 0f;
        Quaternion aligned = Quaternion.FromToRotation(rot * Vector3.up, surfaceUp) * rot;
        rot = Quaternion.Slerp(rot, aligned, surfaceAlignSpeed * dt);
        rb.MoveRotation(rot);

        Vector3 desired = MoveDirection(rot, surfaceUp) * (running ? runSpeed : walkSpeed);
        float upSpeed = Vector3.Dot(rb.linearVelocity, surfaceUp);
        if (onSurface && upSpeed < 0f) upSpeed = -1f;
        upSpeed = Mathf.Max(upSpeed - Mathf.Abs(gravity) * dt, -50f);
        rb.linearVelocity = desired + surfaceUp * upSpeed;
    }

    Vector3 MoveDirection(Quaternion rot, Vector3 up)
    {
        Vector3 forward = Vector3.ProjectOnPlane(rot * Vector3.forward, up);
        Vector3 right = Vector3.ProjectOnPlane(rot * Vector3.right, up);
        return (forward * moveInput.y + right * moveInput.x).normalized;
    }
}