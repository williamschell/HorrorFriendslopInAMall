using NUnit.Framework;
using UnityEngine;
using Mirror;
using UnityEngine.UI;


public class NetworkStaminaBar : NetworkBehaviour
{
        [Header("UI Refrence")]
    public Slider staminaSlider;

        [Header("stamina Stats")]
    
    public float maxStamina = 100f;
    public float minStamina = 0f;
    [SyncVar(hook = nameof(OnStaminaChanged))]
    private float currentStamina;
    public float CurrentStamina => currentStamina;
    //public float drainRate = 20f;
    public float recharge = 15;
    private bool isExhausted;

    public override void OnStartServer()
    {
        base.OnStartServer();
        currentStamina = maxStamina;
    }

    void Start()
    {
        if (!isLocalPlayer && staminaSlider !=null) 
        {
            staminaSlider.gameObject.SetActive(false);
            return;
        }

        Debug.Log("Tired");
        if (staminaSlider != null)
        {
            staminaSlider.maxValue = 1f;
            staminaSlider. value = currentStamina / maxStamina;
        }
    }

    private void OnStaminaChanged(float oldStamina, float newStamina)
    {
        if (staminaSlider != null && maxStamina > 0f)
        {
            staminaSlider.value = newStamina/maxStamina;
        }
    }

    public bool HasSufficientStamina(float staminaRequest)
    {
        if (currentStamina > staminaRequest)
        {
            Debug.Log("can run");
            return true;
        }
        else
        {
            Debug.Log("can't run");
            return false;
        }
    }

    [Server]
    public void UseStamina(float staminaUsageAmount)
    {
        Debug.Log("Listen");
        currentStamina = Mathf.Clamp(currentStamina - staminaUsageAmount, minStamina, maxStamina);
    }

    [Command]
    public void CmdUseStamina(float staminaUsageAmount)
    {
        UseStamina(staminaUsageAmount);
    }
}