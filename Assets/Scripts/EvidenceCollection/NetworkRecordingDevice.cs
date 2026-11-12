using UnityEngine;
using Mirror;
using UnityEngine.InputSystem;


public abstract class NetworkRecordingDevice : NetworkBehaviour
{
//    [Header("BaseRecording Settings")]
//     //    point from which scan originates
//    [SerializeField] protected Transform InteractionPoint;
//     //    layer mask defining what objects can be recorded
//    [SerializeField] protected LayerMask TargetLayer;
//     //    layer mask defining what objects can block the recording
//    [SerializeField] protected LayerMask ObstacleLayer;
//     //    Max range device can scan (meters)
//    [SerializeField] protected float MaxRange = 30f;
//    [SerializeField] protected Camera PlayerCamera;

//     // Input System Callback for the primary "Use" action (e.g., Left Click / Primary Trigger).
//     // Bound directly to Unity's Player Input component.
    
//     public void ReceiveAimInput(DeviceInputPhase phase)
//     {
//         HandleDeviceAimInput(phase);
//     }

//     public void ReceiveUseInput(DeviceInputPhase phase)
//     {
//         HandleDeviceUseInput(phase);
//     }
    
//     public void OnUseAction(InputAction.CallbackContext context)
//     {
//         if(!isLocalPlayer) return;

//         if (context.started) HandleDeviceUseInput(DeviceInputPhase.Started);
//         else if (context.performed) HandleDeviceUseInput(DeviceInputPhase.Performed);
//         else if (context.canceled) HandleDeviceUseInput(DeviceInputPhase.Canceled);
//     }

//     // Input System Callback for the secondary "Aim" action (e.g., Right Click / Secondary Trigger).
//     // Bound directly to Unity's Player Input component.
//     public void OnAimAction(InputAction.CallbackContext context)
//     {
//         if (!isLocalPlayer) return;

//         if (context.started) HandleDeviceAimInput(DeviceInputPhase.Started);
//         else if (context.performed) HandleDeviceAimInput(DeviceInputPhase.Performed);
//         else if (context.canceled) HandleDeviceAimInput(DeviceInputPhase.Canceled);
//     }

//     // subclasses overide abstract actions to interpret phases uniquely
//     protected abstract void HandleDeviceUseInput(DeviceInputPhase phase);
//     protected abstract void HandleDeviceAimInput(DeviceInputPhase phase);

//     // Helper method for child classes to trigger the network command when a target is detected.
//     // <param name="targetIdentity">The NetworkIdentity of the captured target object.</param>
//     // <param name="actionType">Descriptor string (e.g., "Photo", "AudioScan", "ThermalScan").</param>
//     protected void SendCaptureToServer(NetworkIdentity targetIdentity, string actionType, string limbName)
// {
//     CmdReportCapture(targetIdentity, actionType, limbName, "Visual Capture", 1.0f, true);
// }

//     protected Vector3 GetOriginPosition()
//     {
//         return InteractionPoint != null ? InteractionPoint.position : transform.position;
//     }

//     // Client -> server call with prox and target classification payload
//     protected void SendCaptureToServer(NetworkIdentity targetIdentity, string actionType, string limbName, string soundName, float proximityFactor, bool isTarget)
// {
//     CmdReportCapture(targetIdentity, actionType, limbName, soundName, proximityFactor, isTarget);
// }

//     // Mirror Command excutes on server when called by player
//     // Sends client-captured data to the host for authoritative validation.
//     [Command]
//     private void CmdReportCapture(NetworkIdentity targetIdentity, string actionType, string limbName, string soundName, float proximityFactor, bool isTarget)
//     {
//     Vector3 origin = GetOriginPosition();
//     Vector3 targetPoint = origin;

//     // 1. Resolve Target Point (Works for Networked Entities & Static Environment Emitters)
//     if (targetIdentity != null)
//     {
//         Transform limbTransform = FindLimbTransform(targetIdentity, limbName);
//         if (limbTransform != null)
//         {
//             targetPoint = limbTransform.TryGetComponent<Collider>(out var limbCol) 
//                 ? limbCol.bounds.center 
//                 : limbTransform.position;
//         }
//         else if (targetIdentity.TryGetComponent<Collider>(out var rootCol))
//         {
//             targetPoint = rootCol.bounds.center;
//         }
//         else
//         {
//             targetPoint = targetIdentity.transform.position;
//         }
//     }

//     // 2. Server Distance Verification
//     float distance = Vector3.Distance(origin, targetPoint);
//     if (distance > MaxRange + 1.0f) // 1m buffer for network latency/interpolation
//     {
//         Debug.LogWarning($"[SERVER] Capture rejected: Target out of range ({distance:F1}m > {MaxRange}m).");
//         return;
//     }

//     // 3. Server Line-of-Sight Occlusion Check
//     if (distance > 0.2f)
//     {
//         Vector3 dirToTarget = (targetPoint - origin).normalized;
//         float rayDistance = distance - 0.2f;

//         if (Physics.Raycast(origin, dirToTarget, rayDistance, ObstacleLayer))
//         {
//             Debug.LogWarning($"[SERVER] Capture rejected: Line of sight blocked by obstacle layer.");
//             return; // Wall/Door occlusion
//         }
//     }

//     // 4. Server-Side Authority Verification (Prevent Client Cheat Injection)
//     bool serverVerifiedIsTarget = isTarget;
//     if (targetIdentity != null && targetIdentity.TryGetComponent<AudioEvidenceSource>(out var serverSource))
//     {
//         serverVerifiedIsTarget = serverSource.IsTarget;
//     }

//     // Re-calculate proximity factor on server to guarantee physics authority
//     float serverCalculatedProximity = 1f - Mathf.Clamp01(distance / MaxRange);

//     int photographerID = connectionToClient != null ? connectionToClient.connectionId : -1;
//     Debug.Log($"[SERVER] Player {photographerID} captured '{soundName}' via {actionType} (IsTarget: {serverVerifiedIsTarget}, Proximity: {serverCalculatedProximity:F2})");

//     // 5. Trigger Complete Server Hook
//     OnServerValidatedCapture(targetIdentity, actionType, limbName, soundName, serverCalculatedProximity, serverVerifiedIsTarget);
// }

//     private Transform FindLimbTransform(NetworkIdentity targetIdentity, string limbName)
//     {
//         TargetLimb[] limbs = targetIdentity. GetComponentsInChildren<TargetLimb>();
//         foreach (var limb in limbs)
//         {
//             if (limb.LimbName == limbName)
//             {
//                 return limb.transform;
//             }
//         }
//         return null;
//     }

//     protected virtual void OnServerValidatedCapture(NetworkIdentity target, string actionType, string limbName, string soundName, float proximityFactor, bool isTarget)
//     {
//         // Subclasses can override this to run individual server-side rewards or score rules
//     }
}