using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;
using NUnit.Framework.Constraints;

public class NetworkGetAround: NetworkBehaviour
{
    
    [Header("input")]
    public Vector2 move;
    public Vector2 look;
    public bool jump;
    public bool sprint;
    public bool crouch;
    public bool EquipDevice;

    [Header("cursor settings")]
    public bool cursorLocked = true;
    public bool cursorLook = true;

    [Header("Recording Equipment")]
    [SerializeField] private NetworkRecordingDevice activeDevice;
    [SerializeField] private GameObject polaroidGameObject; //polaroid child
    [SerializeField] private NetworkRecordingDevice polaroidDevice; //polaroid component

    public bool analogMovement;

    #region Mirror Network Callbacks


    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();

        SetCursorState(cursorLocked);

        if (TryGetComponent<PlayerInput>(out var playerInput))
        {
            playerInput.enabled = true;
        }
    }

    public override void OnStopLocalPlayer()
    {
        base.OnStopLocalPlayer();

        SetCursorState(false);
    }

    #endregion

    // --- ADDED NETWORK-SAFE HARDWARE FALLBACK LAYER ---
    void Update()
    {
        // Only verify hardware states for the client sitting at this keyboard
        if(!isLocalPlayer) return;
        
        // EMERGENCY OVERRIDES: If the Input System fails to fire its release phase,
        // we check the raw physical keyboard state to prevent stuck loops [14, 15]
        if (sprint && !Input.GetKey(KeyCode.LeftShift))
        {
            sprint = false;
            Debug.Log("[HARDWARE CORRECTION] Sprint forced to false");
        }

        if (crouch && !Input.GetKey(KeyCode.LeftControl))
        {
            crouch = false;
            Debug.Log("[HARDWARE CORRECTION] Crouch forced to false");
        }
    }

    #region Unity Input System Events

    #if ENABLE_INPUT_SYSTEM
        public void OnMove(InputValue value)
        {
            // if (!isLocalPlayer) return;

            move = value.Get<Vector2>();
            Debug.Log("move" + move);
        }

        public void OnLook(InputValue value)
        {
            // if (!isLocalPlayer) return;


            if(cursorLook)
            {
                look = value.Get<Vector2>();
            }
        }

        public void OnJump(InputValue value)
            {
                // if (!isLocalPlayer) return;

                jump = value.isPressed;
                Debug.Log("jump" + jump);
            }

        public void OnSprint(InputValue value)
        {
            // if(!isLocalPlayer) return;

            sprint = value.isPressed;
            Debug.Log("sprint callback: " + sprint);
        }

        public void OnCrouch(InputValue value)
        {
            // Fetch the raw numeric input value (1.0f when held down, 0.0f when released)
            float rawValue = value.Get<float>();
            
            // Convert it to a clean boolean state
            crouch = rawValue > 0.5f;

            Debug.Log("crouch callback: " + crouch);
        }

        public void OnAim(InputValue value)
        {
            if (!isLocalPlayer) return;

            DeviceInputPhase phase = value.isPressed 
                ? DeviceInputPhase.Started 
                : DeviceInputPhase.Canceled;
            
            if (activeDevice != null)
            {
                activeDevice.ReceiveAimInput(phase);
            }
        }

        public void OnUse(InputValue value)
        {
            // if (!isLocalPlayer) return;

            // For taking a photo or firing the use action, Performed or Started works well
            if (value.isPressed && activeDevice != null)
            {
                activeDevice.ReceiveAimInput(DeviceInputPhase.Performed);

                
            }
        }

        public void OnEquipDevice(InputValue value)
        {
            // if (!isLocalPlayer) return;

            EquipDevice = value.isPressed;
            {
                ToggleActiveDevice();
            }
        }

        private void ToggleActiveDevice()
        {
            if (polaroidGameObject == null || polaroidDevice ==null)
            {
                Debug.LogWarning("[Equipment] Polaroid references are not assigned in NetworkGetAround!");
                return;
            }

            // check if currently active in hands
            bool isEquiped = polaroidGameObject.activeSelf;

            if (isEquiped)
            {
                // put away
                polaroidGameObject.SetActive(false);
                activeDevice = null; //clear device so clicking/aiming does nothing while away
                Debug.Log("[Equipment] Polaroid put away.");
            }
            else
            {
                // take out
                polaroidGameObject.SetActive(true);
                activeDevice = polaroidDevice; //assign active device 
                Debug.Log("[Equipment] Polaroid equipped!");
            }

            
        }

    #endif

    #endregion

    #region Application Focus & Cursor Management

    private void OnApplicationFocus(bool hasFocus)
    {
        // Only re-lock windows click focuses if this is our local character
        if (!isLocalPlayer) return; 
        SetCursorState(cursorLocked);
    }

    private void SetCursorState(bool newState)
    {
        Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
    }

    #endregion
}
