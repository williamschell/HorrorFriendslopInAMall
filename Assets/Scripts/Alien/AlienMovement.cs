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

    [Header("goop form (shows while sprinting)")]
    [Tooltip("the AlienGoop model. shown instead of the normal model while sprinting")]
    public Transform goopModel;
    [Tooltip("empty where the camera sits while in goop form (CameraGoop)")]
    public Transform goopCameraPoint;
    [Tooltip("how fast the camera slides between normal and goop height")]
    public float goopCameraSpeed = 10f;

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

    // synced so everyone sees the goop. set by the local alien through CmdSetGoop
    [SyncVar(hook = nameof(OnGoopChanged))] bool goopForm;
    Vector3 normalCameraPosition;
    bool localGoop; // the local alien's own state (camera), so it doesn't wait on the server
    Renderer[] bodyRenderers; // every renderer of the normal alien (not the goop, not the camera)

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();

        rb.isKinematic = true;
        rb.useGravity = false;    
        rb.freezeRotation = true; 

        if (cameraRoot != null) normalCameraPosition = cameraRoot.localPosition;
        CollectBodyRenderers();
        ApplyForm();

        Footsteps steps = GetComponent<Footsteps>();
        if (steps == null) steps = gameObject.AddComponent<Footsteps>();
        steps.isAlien = true;
    }

    // anyone joining mid-sprint sees the right form straight away
    public override void OnStartClient() => ApplyForm();

    public override void OnStartLocalPlayer()
    {
        if (cameraRoot != null) cameraRoot.gameObject.SetActive(true);
        if (model != null) model.SetActive(false);
        ApplyForm();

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
        // no sprinting while carrying someone
        bool carrying = IsCarrying();
        running = keyboard.leftShiftKey.isPressed && !carrying;

        // goop while sprinting and actually moving, normal form when walking / standing / carrying
        bool wantGoop = running && moveInput.sqrMagnitude > 0.01f;
        if (wantGoop != localGoop)
        {
            localGoop = wantGoop;
            CmdSetGoop(wantGoop); // tells everyone else
        }

        // camera slides down to CameraGoop in goop form, back up otherwise
        if (cameraRoot != null && goopCameraPoint != null)
        {
            Vector3 target = localGoop ? goopCameraPoint.localPosition : normalCameraPosition;
            cameraRoot.localPosition = Vector3.Lerp(cameraRoot.localPosition, target, 1f - Mathf.Exp(-goopCameraSpeed * Time.deltaTime));
        }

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

    [Command]
    void CmdSetGoop(bool goop)
    {
        // server double-checks the carry rule
        goopForm = goop && !IsCarrying();
    }

    void OnGoopChanged(bool oldValue, bool newValue) => ApplyForm();

    // which model is visible. the local alien sees neither (first person), everyone else sees the right one
    void ApplyForm()
    {
        bool showBody = !isLocalPlayer;
        if (bodyRenderers != null)
            foreach (Renderer r in bodyRenderers)
                if (r != null) r.enabled = showBody && !goopForm;
        if (goopModel != null) goopModel.gameObject.SetActive(showBody && goopForm);
    }

    // grabbed in Awake, before anyone is carried, so a held human never gets hidden with the alien
    void CollectBodyRenderers()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (goopModel != null && r.transform.IsChildOf(goopModel)) continue;
            if (cameraRoot != null && r.transform.IsChildOf(cameraRoot)) continue;
            list.Add(r);
        }
        bodyRenderers = list.ToArray();
    }

    // true while a knocked-out human is being held by this alien (works on every client: carrier is synced)
    public bool IsCarrying()
    {
        foreach (HumanCocoon human in HumanCocoon.All)
        {
            if (human == null || !human.TryGetComponent(out HumanKnockout knockout)) continue;
            if (knockout.carrier != null && knockout.carrier == netIdentity) return true;
        }
        return false;
    }

    Vector3 MoveDirection(Quaternion rot, Vector3 up)
    {
        Vector3 forward = Vector3.ProjectOnPlane(rot * Vector3.forward, up);
        Vector3 right = Vector3.ProjectOnPlane(rot * Vector3.right, up);
        return (forward * moveInput.y + right * moveInput.x).normalized;
    }
}