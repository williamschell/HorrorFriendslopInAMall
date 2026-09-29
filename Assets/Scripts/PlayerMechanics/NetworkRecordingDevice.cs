using UnityEngine;
using Mirror;
using UnityEngine.InputSystem;



public abstract class NetworkRecordingDevice : NetworkBehaviour
{
   [Header("BaseRecording Settings")]
   [SerializeField] protected Transform InteractionPoint;
   [SerializeField] protected LayerMask TargetLayer;
   [SerializeField] protected LayerMask ObstacleLayer;
   [SerializeField] protected float MaxRange = 30f;
   
   public enum DeviceInputPhase
    {
        Started,
        Performed,
        Canceled
    }
   
   public void OnUseAction(InputAction.CallbackContext context)
    {
        if(!isLocalPlayer) return;

        if (context.started) HandleDeviceUseInput(DeviceInputPhase.Started);
        else if (context.performed) HandleDeviceUseInput(DeviceInputPhase.Performed);
        else if (context.canceled) HandleDeviceUseInput(DeviceInputPhase.Canceled);
    }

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

    protected void SendCaptureToServer(NetworkIdentity targetIdentity, string actionType)
    {
        CmdReportCapture(targetIdentity, actionType);
    }

    // Mirror Command excutes on server when called by player
    [Command]
    private void CmdReportCapture(NetworkIdentity targetIdentity, string actionType)
{
    if(targetIdentity == null) return;

    // connectionToClient gives the network connection of the player who shot
    int photographerConnectionID = connectionToClient. connectionId;

    Debug.Log($"[SERVER] Player on Connection {photographerConnectionID} captured: {targetIdentity.name} via {actionType}");

    // authoritative gameplay logic
}

protected virtual void OnServerValidatedCapture(NetworkIdentity target, string actionType)
    {
   // Subclasses can override this to run individual server-side rewards or score rules
    }
}
