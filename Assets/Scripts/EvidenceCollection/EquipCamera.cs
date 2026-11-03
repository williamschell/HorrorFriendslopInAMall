using Mirror;
using UnityEngine;


public class EquipCamera : NetworkBehaviour
{
[Header("Camera Settings")]
[SerializeField] public Camera playerCamera;
// public GameObject cameraModel;

[SyncVar(hook = nameof(OnEquipChanged))]
private bool isEquipped = false;

void Start()
    {
    // cameraModel.SetActive(false);
    }

    void Update()
    {
        if(!isLocalPlayer) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            CmdToggleCamera();
            Debug.Log("Camera toggle");
        }
    }

    [Command]
    void CmdToggleCamera()
    {
        isEquipped = !isEquipped;

        OnEquipChanged(!isEquipped, isEquipped);


    }

    void OnEquipChanged(bool oldState, bool newState)
    {
        // cameraModel.SetActive(newState);

        if (isLocalPlayer)
        {
            // playerCamera.enabled = newState;

            if (newState)
            {
                Debug.Log("Viewfinder Active! Ready to take a picture.");
            }

            else
            {
                Debug.Log ("Camera away");
            }
        }
    }
}
