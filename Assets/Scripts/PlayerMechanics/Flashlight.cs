using System.Collections.Generic;
using UnityEngine;
using Mirror;
using Unity.VisualScripting;



public class Flashlight : NetworkBehaviour
{
    [Header("Refrences")]
    [SerializeField] private GameObject flashlightModel;
    [SerializeField] private Light flashlightSource;

    [SyncVar(hook = nameof(OnToggleStateChanged))]
    private bool isOn = false;

    private void Awake()
    {
        if (flashlightSource == null)
        {
            TryGetComponent(out flashlightSource);
        }

        UpdateFlashlightState(false);
    }

    private void Update()
    {
        if (!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleFlashlight();           
        }
    }

    [Command]
    private void CmdToggleFlashlight()
    {
        // Server flips state
        isOn = !isOn;
    }

    private void OnToggleStateChanged(bool oldState, bool newState)
    {
        UpdateFlashlightState(newState);
        Debug.Log("Flashlight on");
    }

    private void UpdateFlashlightState(bool active)
    {
        if (flashlightModel != null)
        {
            flashlightModel.SetActive(active);
        }

        if (flashlightSource != null)
        {
            flashlightSource.enabled = active;
        }
    }
}
