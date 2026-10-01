using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

[RequireComponent(typeof(CharacterController))]
public class AlienMovement : NetworkBehaviour
{
    [Header("references")]
    public Transform cameraRoot;
    public GameObject model;

    [Header("speed")]
    public float walkSpeed = 4f;
    public float runSpeed = 8f;
    public float gravity = -20f;

    [Header("looking")]
    public float mouseSensitivity = 0.1f;
    public float maxLookAngle = 90f;

    CharacterController controller;
    float yaw;
    float pitch;
    float verticalVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    public override void OnStartLocalPlayer()
    {
        if (cameraRoot != null) {
            Debug.Log(cameraRoot.gameObject.activeSelf);
            cameraRoot.gameObject.SetActive(true);
            Debug.Log(cameraRoot.gameObject.activeSelf);
            Debug.Log("camera SHOULD be on....", cameraRoot);
        }
        if (model != null) model.SetActive(false);

        yaw = transform.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        Debug.Log("test " + cameraRoot.gameObject.activeSelf);
        
        if (!isLocalPlayer) return;
        
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;

        if (Cursor.lockState == CursorLockMode.Locked) Look(mouse);
        Move(keyboard);
    }

    void Look(Mouse mouse)
    {
        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
        yaw += delta.x;
        pitch = Mathf.Clamp(pitch - delta.y, -maxLookAngle, maxLookAngle);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Move(Keyboard keyboard)
    {
        // MOVE NO JUMP YET
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;

        float speed = keyboard.leftShiftKey.isPressed ? runSpeed : walkSpeed;
        Vector3 move = (transform.right * input.x + transform.forward * input.y).normalized * speed;

        //GRAV!!
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);
    }
}