using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;



public class Polaroid : NetworkRecordingDevice
{
    [Header("Camera Settings")]
    [SerializeField] private Camera lensRenderCamera;
    [SerializeField] private float cameraFOV = 45f;
    [SerializeField] private GameObject viewfinderOverlay;
    [SerializeField] private NetworkRecordingDevice activeDevice;

    [Header("camera zoom settings")]
    [SerializeField] private float defaultFOV = 60f;
    [SerializeField] private float zoomedFOV = 30f;

    [Header("Polaroid Developing & Flash Settings")]
    [SerializeField] private float developCooldown = 3f;
    [SerializeField] private CanvasGroup flashOverlayCanvasGroup;
    [SerializeField] private GameObject worldFlashLight;

    private Coroutine activeFlashRoutine;
    private bool isDeveloping = false; // Flag to prevent multiple captures during cooldown

    public override void OnStartClient()
    {
        base.OnStartClient();

        // If this player belongs to someone else, turn off local-only UI elements
        if (!isLocalPlayer)
        {
            if (viewfinderOverlay != null)
                viewfinderOverlay.SetActive(false);

            if (flashOverlayCanvasGroup != null)
                flashOverlayCanvasGroup.gameObject.SetActive(false);
        }
    }
    
    // Aim input phases (Started, Performed, Canceled) to toggle the viewfinder UI
    protected override void HandleDeviceAimInput(DeviceInputPhase phase)
    {
        if (phase == DeviceInputPhase.Started || phase == DeviceInputPhase.Performed)
        {
                // take out
                //polaroidGameObject.SetActive(true);
                activeDevice = lensRenderCamera; //assign active device 
                Debug.Log("[Equipment] Polaroid equipped!");

            // show viewfinder UI overlay
            if (viewfinderOverlay != null) viewfinderOverlay.SetActive(true);
                Debug.Log("[Polaroid] Aim started: Viewfinder ON");

            // zoom in main player camere
            if (lensRenderCamera != null) lensRenderCamera.fieldOfView = zoomedFOV;
            Debug.Log("[Polaroid] Aim canceled: Viewfinder OFF");
        }
        else if (phase == DeviceInputPhase.Canceled)
        {
                // put away
                polaroidGameObject.SetActive(false);
                activeDevice = null; //clear device so clicking/aiming does nothing while away
                Debug.Log("[Equipment] Polaroid put away.");

            // hide viewfinder UI overlay
            if (viewfinderOverlay != null) viewfinderOverlay.SetActive(false);
            
            // reset main player camera FOV to default
            if (lensRenderCamera != null) lensRenderCamera.fieldOfView = defaultFOV;
        }

    //     if (polaroidGameObject == null || polaroidDevice ==null)
    //         {
    //             Debug.LogWarning("[Equipment] Polaroid references are not assigned in NetworkGetAround!");
    //             return;
    //         }

    //         // check if currently active in hands
    //         bool isEquiped = polaroidGameObject.activeSelf;

    //         if (isEquiped)
    //         {

    //         }
    //         else
    //         {

    //         }
    // }

    // public void ToggleActiveDevice()
        // {
        //     if (polaroidGameObject == null || polaroidDevice ==null)
        //     {
        //         Debug.LogWarning("[Equipment] Polaroid references are not assigned in NetworkGetAround!");
        //         return;
        //     }

        //     // check if currently active in hands
        //     bool isEquiped = polaroidGameObject.activeSelf;

        //     if (isEquiped)
        //     {
        //         // put away
        //         polaroidGameObject.SetActive(false);
        //         activeDevice = null; //clear device so clicking/aiming does nothing while away
        //         Debug.Log("[Equipment] Polaroid put away.");
        //     }
        //     else
        //     {
        //         // take out
        //         polaroidGameObject.SetActive(true);
        //         activeDevice = polaroidDevice; //assign active device 
        //         Debug.Log("[Equipment] Polaroid equipped!");
        //     }

            
        // }

    // Capture input phase (firing the camera snapshot)
    protected override void HandleDeviceUseInput(DeviceInputPhase phase)
    {
        // instant camera fire
        if (phase == DeviceInputPhase.Performed || phase == DeviceInputPhase.Started)
        {
            // Block photo capture if currently developing
            if (isDeveloping)
            {
                Debug.Log("[Polaroid] Photo is developing! Please wait");
                return;
            }

            // trigger local blinding and short local flash
            if (activeFlashRoutine != null) StopCoroutine(activeFlashRoutine);
            activeFlashRoutine = StartCoroutine(TriggerLocalFlashEffect());

            // broadcast network flash to other players via mirror
            CmdTriggerNetworkFlash();

            // Excute raycast capture & server reporting
            ExecutePhotoSnap();
        }
    }

    // Scans the environment for targets and sends ALL valid limb hits to the server, explicitly allowing duplicate captures of the same limbs.
    private void ExecutePhotoSnap()
    {
        // Start developing cooldown and obstruct cororoutine locally
        StartCoroutine(RunDevelopingCooldown());

        // Trigger local flash effect for immediate feedback
        StartCoroutine(TriggerLocalFlashEffect());

        // Tell server to trigger flash for all other players via RPC
        CmdTriggerNetworkFlash();
        
        // Retrieve safe origin position and camera forward direction for raycasting
        Vector3 origin = GetOriginPosition();
        Vector3 forwardDir = InteractionPoint != null ? InteractionPoint.forward : transform.forward;

        // Find all colliders within max range on target layer
        Collider[]hitColliders = Physics.OverlapSphere(origin, MaxRange, TargetLayer);

        foreach (var col in hitColliders)
        {
            // skip self-collison
            if (col.gameObject == this.gameObject || col.transform.IsChildOf(this.transform))
            continue;

            // Ensure targets belong to a networked player root object
            NetworkIdentity playerIdentity = col.GetComponentInParent<NetworkIdentity>();
            if (playerIdentity == null) continue;

            // Check if hit collider has TargetLimb component
            if (!col.TryGetComponent(out TargetLimb limb)) continue;

            // calc center bounds and relative direction to limb
            Vector3 limbPosition = col.bounds.center;
            Vector3 directionToLimb = (limbPosition - origin).normalized;
            float distanceToLimb = Vector3.Distance(origin, limbPosition);

            // Check if limb is within the camera's field of view
            float angle = Vector3.Angle(forwardDir, directionToLimb);
            if (angle <= cameraFOV / 2f)
            {
                // line of sight check
                float rayDistance = Mathf.Max(0f, distanceToLimb - 0.2f); // small buffer to avoid self-collision

                if (!Physics.Raycast(origin, directionToLimb, rayDistance, ObstacleLayer))
                {
                    // Repory capture to server
                    SendCaptureToServer(playerIdentity, "Photo", limb.LimbName);
                }

                // start self-healing development countdown routine
                StartCoroutine(RunDevelopingCooldown());
            }
        }
    }

    // Coroutine that locks camera during cooldown period to prevent multiple captures
    private IEnumerator RunDevelopingCooldown()
    {
        isDeveloping = true;
        float elapsed = 0f;

        while (elapsed < developCooldown)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        isDeveloping = false;
        Debug.Log("[Polaroid] Photo developed. ready for hunting");
    }

    // Blinds photographer locally with a flash effect that fades
    private IEnumerator TriggerLocalFlashEffect()
    {
        if (flashOverlayCanvasGroup == null) yield break;

        // max out white screen opacity
        flashOverlayCanvasGroup.alpha = 1f;

        // Turn on world flash for local player if assigned
        if (worldFlashLight != null) worldFlashLight.SetActive(true);

        // keep physical world flash
        float flashBulDuration = 0.15f;
        yield return new WaitForSeconds(flashBulDuration);

        // Fade out blinding screen over remaining time
        float fadeDuration = 1.5f; // fade duration
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            // Gradually fade alpha back to 0
            flashOverlayCanvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
            yield return null;
        }

        flashOverlayCanvasGroup.alpha = 0f;
        activeFlashRoutine = null; // reset refrence when done
    }

    // Networked flash for other players

    [Command]
    private void CmdTriggerNetworkFlash()
    {
        // Broadcast flash event to other players
        RpcPlayRemoteFlash();
    }

    [ClientRpc]
    private void RpcPlayRemoteFlash()
    {
        // Skip running this on local player
        if(isLocalPlayer) return;

        // Play flash effect for remote players
        StartCoroutine(RemoteFlashRoutine());
    }

    private IEnumerator RemoteFlashRoutine()
    {
        if (worldFlashLight != null)
        {
            worldFlashLight.SetActive(true);
            yield return new WaitForSeconds(0.2f); // short flash burst
            worldFlashLight.SetActive(false);
        }
    }

    // Server-side hook processing captured limb
    protected override void OnServerValidatedCapture(NetworkIdentity targetIdentity, string actionType, string limbName, string soundName, float proximityFactor, bool isTarget)
    {
        base.OnServerValidatedCapture(targetIdentity, actionType, limbName, soundName, proximityFactor, isTarget);
        
        if (targetIdentity == null) return;
       
        int points = 0;

        TargetLimb[] limbs = targetIdentity.GetComponentsInChildren<TargetLimb>();
        foreach (var limb in limbs)
        {
            if (limb.LimbName == limbName)
            {
                points = limb.PointValue;
                break;
            }
        }
        Debug.Log($"[SERVER REWARD] Awarded {points} points for capturing {targetIdentity.name}'s {limbName}!");
    }
}
