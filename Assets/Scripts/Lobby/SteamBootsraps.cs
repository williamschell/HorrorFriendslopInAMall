using Steamworks;
using UnityEngine;

public class SteamBootstrap : MonoBehaviour
{
    public static bool Ready { get; private set; }

    void Awake()
    {
        if (Ready) return;

        Ready = SteamAPI.Init();
        if (!Ready) Debug.LogError("steam didnt start..... did you open it first.....");
    }

    void Update()
    {
        if (Ready) SteamAPI.RunCallbacks();
    }

    void OnApplicationQuit()
    {
        if (Ready) SteamAPI.Shutdown();
    }
}