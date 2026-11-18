using System.Collections.Generic;
using Mirror;
using UnityEngine;

// things humans do that the alien can "hear"
public enum NoiseKind : byte
{
    Voice,       // talking too loud into the mic (proximity chat)
    BottleSmash, // dave's bottle landing
    Jump,
    Sprint,
    PhotoFlash,  // polaroid photo
}

// human -> server: "I just made a noise" (the server uses where that player actually is)
public struct NoiseReportMessage : NetworkMessage
{
    public NoiseKind kind;
}

// server -> alien only: "something made a noise here"
public struct NoiseAlertMessage : NetworkMessage
{
    public Vector3 position;
    public NoiseKind kind;
}

// noise alerts for the alien.
//   - a human's own code calls Report(...) (jumping, sprinting, talking)
//   - server code calls ServerAlert(position, ...) for noises at a spot (bottle smash, photo flash)
//   - the server forwards it ONLY to the alien's machine, which shows the notification icon there (NoiseNotificationUI)
public static class NoiseAlerts
{
    // how loud (0..1) the mic has to be before the alien hears it. for proximity chat: call ReportVoiceLevel every frame
    public const float LoudVoiceThreshold = 0.6f;

    // ---------------- called by humans (on their own machine) ----------------

    // the local player made a noise where they're standing
    public static void Report(NoiseKind kind)
    {
        if (!NetworkClient.active || !NetworkClient.ready) return;
        if (!ClientThrottle(kind)) return;
        NetworkClient.Send(new NoiseReportMessage { kind = kind });
    }

    // for proximity chat: pass the current mic loudness (0..1), alerts the alien when it's too loud
    public static void ReportVoiceLevel(float loudness01)
    {
        if (loudness01 >= LoudVoiceThreshold) Report(NoiseKind.Voice);
    }

    // ---------------- server ----------------

    // a noise at a specific spot (bottle landing, a player's camera flash...). server only
    public static void ServerAlert(Vector3 position, NoiseKind kind)
    {
        if (!NetworkServer.active) return;

        NoiseAlertMessage alert = new NoiseAlertMessage { position = position, kind = kind };
        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn != null && IsAlien(conn.identity)) conn.Send(alert);
        }
    }

    public static void RegisterServerHandlers()
    {
        serverLastAlert.Clear();
        NetworkServer.RegisterHandler<NoiseReportMessage>(OnServerReport);
    }

    public static void RegisterClientHandlers()
    {
        clientLastReport.Clear();
        NetworkClient.RegisterHandler<NoiseAlertMessage>(msg => NoiseNotificationUI.Show(msg.position, msg.kind));
    }

    static void OnServerReport(NetworkConnectionToClient conn, NoiseReportMessage msg)
    {
        NetworkIdentity player = conn.identity;
        if (player == null || IsAlien(player)) return; // the alien doesn't alert itself

        // don't let one player spam alerts
        var key = (conn.connectionId, msg.kind);
        double now = NetworkTime.time;
        if (serverLastAlert.TryGetValue(key, out double last) && now - last < MinInterval(msg.kind) * 0.8f) return;
        serverLastAlert[key] = now;

        ServerAlert(player.transform.position, msg.kind);
    }

    public static bool IsAlien(NetworkIdentity identity)
    {
        return identity != null && identity.GetComponent<AlienMovement>() != null;
    }

    // ---------------- throttling ----------------

    static readonly Dictionary<NoiseKind, float> clientLastReport = new Dictionary<NoiseKind, float>();
    static readonly Dictionary<(int, NoiseKind), double> serverLastAlert = new Dictionary<(int, NoiseKind), double>();

    // continuous noises (sprinting, talking) ping every so often instead of every frame
    static float MinInterval(NoiseKind kind)
    {
        switch (kind)
        {
            case NoiseKind.Sprint: return 1.25f;
            case NoiseKind.Voice: return 1f;
            default: return 0.3f;
        }
    }

    static bool ClientThrottle(NoiseKind kind)
    {
        float now = Time.unscaledTime;
        if (clientLastReport.TryGetValue(kind, out float last) && now - last < MinInterval(kind)) return false;
        clientLastReport[kind] = now;
        return true;
    }
}
