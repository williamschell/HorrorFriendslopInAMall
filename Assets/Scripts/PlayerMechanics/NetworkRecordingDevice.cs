using UnityEngine;
using Mirror;
using UnityEngine.InputSystem;


public abstract class NetworkRecordingDevice : NetworkBehaviour
{
   [Header("BaseRecording Settings")]
    //    point from which scan originates
   [SerializeField] protected Transform InteractionPoint;
    //    layer mask defining what objects can be recorded
   [SerializeField] protected LayerMask TargetLayer;
    //    layer mask defining what objects can block the recording
   [SerializeField] protected LayerMask ObstacleLayer;
    //    Max range device can scan (meters)
   [SerializeField] protected float MaxRange = 30f;
   
   // Custom enum to simplify Unity's InputSystem trigger phases for derived classes.
   public enum DeviceInputPhase
    {
        Started,
        Performed,
        Canceled
    }

    // Input System Callback for the primary "Use" action (e.g., Left Click / Primary Trigger).
    // Bound directly to Unity's Player Input component.
    public void OnUseAction(InputAction.CallbackContext context)
    {
        if(!isLocalPlayer) return;

        if (context.started) HandleDeviceUseInput(DeviceInputPhase.Started);
        else if (context.performed) HandleDeviceUseInput(DeviceInputPhase.Performed);
        else if (context.canceled) HandleDeviceUseInput(DeviceInputPhase.Canceled);
    }

    // Input System Callback for the secondary "Aim" action (e.g., Right Click / Secondary Trigger).
    // Bound directly to Unity's Player Input component.
    public void OnAimAction(InputAction.CallbackContext context)
    {
        if (!isLocalPlayer) return;

        if (context.started) HandleDeviceAimInput(DeviceInputPhase.Started);
        else if (context.performed) HandleDeviceAimInput(DeviceInputPhase.Performed);
        else if (context.canceled) HandleDeviceAimInput(DeviceInputPhase.Canceled);
    }

    // subclasses overide abstract actions to interpret phases uniquely
    protected abstract void HandleDeviceUseInput(DeviceInputPhase phase);
    protected abstract void HandleDeviceAimInput(DeviceInputPhase phase);

    // Helper method for child classes to trigger the network command when a target is detected.
    // <param name="targetIdentity">The NetworkIdentity of the captured target object.</param>
    // <param name="actionType">Descriptor string (e.g., "Photo", "AudioScan", "ThermalScan").</param>
    protected void SendCaptureToServer(NetworkIdentity targetIdentity, string actionType, string limbname)
    {
        CmdReportCapture(targetIdentity, actionType, limbname);
    }

    protected Vector3 GetOriginPosition()
    {
        return InteractionPoint != null ? InteractionPoint.position : transform.position;
    }

    // Mirror Command excutes on server when called by player
    // Sends client-captured data to the host for authoritative validation.
    [Command]
    private void CmdReportCapture(NetworkIdentity targetIdentity, string actionType, string limbName)
    {
        if (targetIdentity == null) return;

        Vector3 origin = GetOriginPosition();

        // find spec limb collider
        Transform limbTransform = FindLimbTransform(targetIdentity, limbName);
        
        // use limb collider bounds center, otherwise use transform position
        Vector3 targetPoint = targetIdentity.transform.position;
        if (limbTransform != null)
        {
            if (limbTransform.TryGetComponent<Collider>(out var limbCol))
            {
                targetPoint = limbCol.bounds.center;
            }
            else
            targetPoint = limbTransform.position;
        }
        else if (targetIdentity.TryGetComponent<Collider>(out var rootCol))
        {
            targetPoint = rootCol.bounds.center;
        }

        // distance check
        float distance = Vector3.Distance(origin, targetPoint);
        if (distance > MaxRange) return;

        // line of sight check
        Vector3 dirToTarget = (targetPoint - origin).normalized;
        float rayDistance = Mathf.Max(0f, distance - 0.2f); // small buffer to avoid self-collision

        if (Physics.Raycast(origin, dirToTarget, rayDistance, ObstacleLayer))
        {
            return; // obstacle block view
        }

        int photographerConnectionID = connectionToClient.connectionId;
        Debug.Log($"[SERVER] Player {photographerConnectionID} captured {targetIdentity.name}'s {limbName} via {actionType}.");

        // Trigger server hook with limb info
        OnServerValidatedCapture(targetIdentity, actionType, limbName);
    }

    private Transform FindLimbTransform(NetworkIdentity targetIdentity, string limbName)
    {
        TargetLimb[] limbs = targetIdentity. GetComponentsInChildren<TargetLimb>();
        foreach (var limb in limbs)
        {
            if (limb.LimbName == limbName)
            {
                return limb.transform;
            }
        }
        return null;
    }

    protected virtual void OnServerValidatedCapture(NetworkIdentity target, string actionType, string limbName)
    {
        // Subclasses can override this to run individual server-side rewards or score rules
    }
}