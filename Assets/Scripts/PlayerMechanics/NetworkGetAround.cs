using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

public class NetworkGetAround: NetworkBehaviour
{
    
    [Header("input")]
    public Vector2 move;
    public Vector2 look;
    public bool jump;
    public bool sprint;
    public bool crouch;

    [Header("cursor settings")]
    public bool cursorLocked = true;
    public bool cursorLook = true;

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

    #region Unity Input System Events

    #if ENABLE_INPUT_SYSTEM
        public void OnMove(InputValue value)
        {
            if (!isLocalPlayer) return;

            move = value.Get<Vector2>();
            Debug.Log("move" + jump);
        }

        public void OnLook(InputValue value)
            {
                if (!isLocalPlayer) return;


                if(cursorLook)
                {
                    look = value.Get<Vector2>();
                }
            }

        public void OnJump(InputValue value)
            {
                if (!isLocalPlayer) return;

                jump = value.isPressed;
                Debug.Log("jump" + jump);
            }

        public void OnSprint(InputValue value)
            {
                if(!isLocalPlayer) return;

                sprint = value.isPressed;
                Debug.Log("sprint" + sprint);
            }

        public void OnCrouch(InputValue value)
            {
                if (!isLocalPlayer) return;

                crouch = value.isPressed;
                Debug.Log("crouch" + crouch);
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
