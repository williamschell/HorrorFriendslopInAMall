using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;


public class PhoneRecording : NetworkRecordingDevice
{
    // [Header("Phone Camera Settings")]
    // // Total vertical field of view
    // [SerializeField] private float cameraFOV = 40f;
    // // Fraction of screen width that represents the portrait viewfinder
    // [SerializeField] private float verticalAspectWidth = 0.4f;

    // [Header("Recording & Evidence Accumulation")]
    // // How frequently (in seconds) evidence reports are sent to server
    // [SerializeField] private float sendTickInterval = 0.5f;
    // // UI parent containing portrait frame and blurred background
    // [SerializeField] private GameObject phoneOverlayUI;
    // // Blinking "● REC" icon / recording UI overlay
    // [SerializeField] private GameObject recordingIndicatorUI;

    // // Tracks if phone is up and screen is on
    // private bool isAiming = false;
    // // Tracks if active video recording is running
    // private bool isRecording = false;
    // // Timer accumulation for server reporting
    // private float tickTimer = 0f;
    // // Deduplication set per tick
    // private HashSet<string> visibleLimbKeysThisTick = new HashSet<string>();

    // private void Start()
    // {
    //     // Ensure UI start disabled
    //     if (phoneOverlayUI != null) phoneOverlayUI.SetActive(false);
    //     if (recordingIndicatorUI != null) recordingIndicatorUI.SetActive(false);
    // }

    // // Aim Input Phase: Raises/lowers the phone screen
    // protected override void HandleDeviceAimInput(DeviceInputPhase phase)
    // {
    //     if(phase == DeviceInputPhase.Started)
    //     {
    //         isAiming = true;
    //         if (phoneOverlayUI != null) phoneOverlayUI.SetActive(true);
    //     }
    //     else if (phase == DeviceInputPhase.Canceled)
    //     {
    //         isAiming = false;

    //         // Stop recording if phone is lowered
    //         if (!isRecording)
    //         {
    //             StopRecording();
    //         }

    //         if (phoneOverlayUI != null) phoneOverlayUI.SetActive(false);
    //     }
    // }

    // // Use Input Phase: Toggles video recording on and off    
    // protected override void HandleDeviceUseInput(DeviceInputPhase phase)
    // {
    //     // Only allow toggling record if phone is currently raised/aimed
    //     if (!isAiming) return;

    //     if (phase == DeviceInputPhase.Started)
    //     {
    //         // Toggle recording when pressed
    //         if (!isRecording)
    //         {
    //             StartRecording();
    //         }
    //         else
    //         {
    //             StopRecording();
    //         }
    //     }
    // }

    // private void StartRecording()
    // {
    //     isRecording = true;
    //     tickTimer = 0f;
    //     if (recordingIndicatorUI != null) recordingIndicatorUI.SetActive(true);
    //     Debug.Log("[Phone] Started recording video");
    // }

    // private void StopRecording()
    // {
    //     isRecording = false;
    //     tickTimer = 0f;
    //     if (recordingIndicatorUI != null) recordingIndicatorUI.SetActive(false);
    //     Debug.Log("[Phone] Stopped recording video");
    // }

    // private void Update()
    // {
    //     // Only run tick processor if aimed AND actively recording
    //     if (!isLocalPlayer || !isAiming || !isRecording) return;

    //     tickTimer += Time.deltaTime;

    //     if (tickTimer >= sendTickInterval)
    //     {
    //         ProcessRecordingTick(sendTickInterval);
    //         tickTimer = 0f;
    //     }
    // }

    // // Scans environment for target limbs inside vertical frame
    // private void ProcessRecordingTick(float durationInFrame)
    // {
    //     visibleLimbKeysThisTick.Clear();

    //     Vector3 origin = GetOriginPosition();
    //     Vector3 forwardDir = InteractionPoint != null ? InteractionPoint.forward : transform.forward;

    //     Collider[] hitColliders = Physics.OverlapSphere(origin, MaxRange, TargetLayer);

    //     foreach (var col in hitColliders)
    //     {
    //         // Skip self-collision
    //         if (col.gameObject == this.gameObject || col.transform.IsChildOf(this.transform)) continue;

    //         NetworkIdentity playerIdentity = col.GetComponentInParent<NetworkIdentity>();
    //         if (playerIdentity == null) continue;

    //         if (!col.TryGetComponent(out TargetLimb limb)) continue;

    //         // Deduplicate multiple colliders on same limb
    //         string limbkey = $"{playerIdentity.netId}_{limb.LimbName}";
    //         if (visibleLimbKeysThisTick.Contains(limbkey)) continue;

    //         Vector3 limbPosition = col.bounds.center;
    //         Vector3 directionToLimb = (limbPosition - origin).normalized;
    //         float distanceToLimb = Vector3.Distance(origin, limbPosition);

    //         // Pitch/Vertical FOV check
    //         float verticalAngle = Vector3.Angle(forwardDir, directionToLimb);
    //         if (verticalAngle > cameraFOV / 2f) continue;

    //         // portrait aspect angle check
    //         Vector3 horizontalProjection = Vector3.ProjectOnPlane(directionToLimb, transform.up). normalized;
    //         float horizontalAngle = Vector3.Angle(forwardDir, horizontalProjection);
    //         float maxHorizontalFOV = (cameraFOV * verticalAspectWidth) / 2f;
    //         if (horizontalAngle > maxHorizontalFOV) continue;

    //         // line of sight raycast
    //         float rayDistance = Mathf.Max(0f, distanceToLimb - 0.2f);
    //         if (!Physics.Raycast (origin, directionToLimb, rayDistance, ObstacleLayer))
    //         {
    //             visibleLimbKeysThisTick.Add(limbkey);
    //             SendCaptureToServer(playerIdentity, "Video", limb.LimbName);
    //         }
    //     } 
    // }

    // // server processing hook
    // protected override void OnServerValidatedCapture(NetworkIdentity targetIdentity, string actionType, string limbName, string soundName, float proximityFactor, bool isTarget)
    // {
    //     base.OnServerValidatedCapture(targetIdentity, actionType, limbName, soundName, proximityFactor, isTarget);
        
    //     if (targetIdentity == null) return;
        
    //     int basePointValue = 0;

    //     TargetLimb[] limbs = targetIdentity.GetComponentsInChildren<TargetLimb>();
    //     foreach (var limb in limbs)
    //     {
    //         if (limb.LimbName == limbName)
    //         {
    //             basePointValue = limb.PointValue;
    //             break;
    //         }
    //     }

    //     float earnedScore = basePointValue * sendTickInterval;
    //     Debug.Log($"[EVIDENCE RECORDED] +{earnedScore} pts from {targetIdentity.name}'s {limbName} over {sendTickInterval}s");
    // }
}

