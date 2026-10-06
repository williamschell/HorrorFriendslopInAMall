using UnityEngine;
using Mirror;
using UnityEngine.UI;

public class NetworkStaminaBar : NetworkBehaviour
{
    [Header("UI Reference")]
    public Slider staminaSlider;

    [Header("Stamina Stats")]
    public float maxStamina = 100f;
    public float minStamina = 0f;
    public float runStaminaDrain = 20f;  // Amount lost per second
    public float rechargeRate = 15f;     // Amount gained per second
    
    // Tracks current stamina across the network
    [SyncVar(hook = nameof(OnStaminaChanged))]
    private float currentStamina;
    public float CurrentStamina => currentStamina;

    // Tracks whether this player is actively sprinting on the server
    [SyncVar] 
    private bool isSprintingServerState;

    private NetworkGetAround _input;

    void Awake()
    {
        _input = GetComponent<NetworkGetAround>();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        currentStamina = maxStamina;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();

        // Dynamically locate the stamina slider template sitting in the main game scene UI canvas
        GameObject uiObject = GameObject.FindWithTag("StaminaUI");
        if (uiObject != null)
        {
            staminaSlider = uiObject.GetComponent<Slider>();
            staminaSlider.maxValue = 1f; // Lock scale between 0 and 1 for normalized percentages
            staminaSlider.value = currentStamina / maxStamina;
        }
    }

    // Called by the movement script to update the server on intent changes
    [Command]
    public void CmdSetSprintingState(bool sprinting)
    {
        isSprintingServerState = sprinting;
    }

    void Update()
    {
        // Continuous math checks are handled exclusively on the server to prevent desyncs/cheating
        if (isServer)
        {
            CalculateStaminaOnServer();
        }
    }

    [Server]
    private void CalculateStaminaOnServer()
    {
        if (isSprintingServerState/* && currentStamina > minStamina*/)
        {
            currentStamina -= runStaminaDrain * Time.deltaTime;
        }
        
        if (_input.sprint == false)
        {
            // Recharges if not holding sprint OR if stamina fully hit zero (exhausted)
            isSprintingServerState = false; 
            currentStamina += rechargeRate * Time.deltaTime;
        }

        currentStamina = Mathf.Clamp(currentStamina, minStamina, maxStamina);
    }

    // Fires instantly across clients whenever currentStamina updates on the server
    private void OnStaminaChanged(float oldStamina, float newStamina)
    {
        if (isLocalPlayer && staminaSlider != null && maxStamina > 0f)
        {
            staminaSlider.value = newStamina / maxStamina;
        }
    }
}
