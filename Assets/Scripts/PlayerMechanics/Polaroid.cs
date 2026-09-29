using System.Collections.Generic;
using UnityEngine;
using Mirror;



public class Polaroid : NetworkRecordingDevice
{
    [Header("Camera Settings")]
    [SerializeField] private float cameraFOV = 45f;
    [SerializeField] private GameObject viewfinderOverlay;


    protected override void HandleDeviceAimInput(DeviceInputPhase phase)
    {
        if (phase == DeviceInputPhase.Started || phase == DeviceInputPhase.Performed)
        {
            if (viewfinderOverlay != null) viewfinderOverlay.SetActive(true);
        }
    else if (phase == DeviceInputPhase.Canceled)
        {
            if (viewfinderOverlay != null) viewfinderOverlay.SetActive(false);
        }
    }

    protected override void HandleDeviceUseInput(DeviceInputPhase phase)
    {
        // instant camera fire
        if (phase == DeviceInputPhase.Started)
        {
            ExecutePhotoSnap();
        }
    }

    private void ExecutePhotoSnap()
    {
        Collider[] targets = Physics.OverlapSphere(InteractionPoint.position, MaxRange, TargetLayer);
        foreach (var target in targets)
        {
            if (target.gameObject == this.gameObject) continue;

            Vector3 direction = (target.transform.position - InteractionPoint.position).normalized;
            float angle = Vector3.Angle(InteractionPoint.forward, direction);

            if (angle <= cameraFOV / 2f && !Physics.Raycast(InteractionPoint.position, direction, MaxRange, ObstacleLayer))
            {
                if (target.TryGetComponent(out NetworkIdentity targetIdentity))
                {
                    SendCaptureToServer(targetIdentity, "Photo");
                    break;
                }
            }
        }


    }
}
