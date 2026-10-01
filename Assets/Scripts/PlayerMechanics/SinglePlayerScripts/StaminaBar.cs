using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;


public class StaminaBar : MonoBehaviour
{
    

    [Header("UI Refrence")]
    public Slider staminaSlider;

        [Header("stamina Stats")]
    
    public float maxStamina = 100f;
    public float minStamina = 0f;
    public float currentStamina { get; private set; }
    //public float drainRate = 20f;
    public float recharge = 15;
    private bool isExhausted;

    

    void Start()
    {
        Debug.Log("Tired");
        currentStamina = maxStamina;
        //staminaSlider.maxValue = maxStamina;
        staminaSlider.value = maxStamina;

    }

    void Update()
    {

       if(staminaSlider != null)
        {
        staminaSlider.value = currentStamina / maxStamina;
        }
    }

    // void HandleStamina()
    // {
    //     if (sprint)
    // }

    public bool HasSufficientStamina(float staminaRequest)
    {
        // check staminaRequest against currentStamins
        // return true or false
        if (currentStamina > staminaRequest)
        {
            Debug.Log("Can Run");
            return true;
        }
        else
        {
            Debug.Log("Can't run");
            return false;
        }
    }

    public void UseStamina(float staminaUsageAmount)
    {
        Debug.Log("listen");
        currentStamina = currentStamina - staminaUsageAmount;
        // subtract staminaUsageAmount from currentStamina
    }

}
