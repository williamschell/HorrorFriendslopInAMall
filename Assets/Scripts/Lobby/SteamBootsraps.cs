using Steamworks;
using UnityEngine;

public class SteamBootstrap : MonoBehaviour
{
    public static bool Ready { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Ready = false;
    }

    void Awake()
    {
        if (Ready) return;

        Ready = SteamAPI.Init();
        if (!Ready) Debug.LogError("steam didnt start. is steam open and logged in?");
    }

    void Update()
    {
        if (Ready) SteamAPI.RunCallbacks();
    }

    void OnApplicationQuit()
    {
        if (!Ready) return;
        SteamAPI.Shutdown();
        Ready = false;
    }
}