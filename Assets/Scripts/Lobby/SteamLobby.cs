using Mirror;
using Steamworks;
using UnityEngine;

public class SteamLobby : MonoBehaviour
{
    public static SteamLobby Instance { get; private set; }
    public static CSteamID CurrentLobby { get; private set; }

    const string HostAddressKey = "HostAddress";

    Callback<LobbyCreated_t> lobbyCreated;
    Callback<GameLobbyJoinRequested_t> joinRequested;
    Callback<LobbyEnter_t> lobbyEntered;

    void Start()
    {
        if (Instance != null && Instance != this) return;
        Instance = this;

        if (!SteamBootstrap.Ready) return;
        lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
        joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
        lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
    }

    // NEW HOST BUTTON HERE
    public void HostGame()
    {
        if (!SteamBootstrap.Ready) return;
        SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, NetworkManager.singleton.maxConnections);
    }

    // potential invite friends button from in a lobby...
    public void InviteFriends()
    {
        if (CurrentLobby.IsValid()) SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
    }

    void OnLobbyCreated(LobbyCreated_t result)
    {
        if (result.m_eResult != EResult.k_EResultOK)
        {
            Debug.LogError("couldnt make the steam lobby: " + result.m_eResult);
            return;
        }

        CurrentLobby = new CSteamID(result.m_ulSteamIDLobby);

        SteamMatchmaking.SetLobbyData(CurrentLobby, HostAddressKey, SteamUser.GetSteamID().ToString());
        NetworkManager.singleton.StartHost();
    }

    // accepted invite or pressed join game on steam
    void OnJoinRequested(GameLobbyJoinRequested_t request)
    {
        SteamMatchmaking.JoinLobby(request.m_steamIDLobby);
    }

    void OnLobbyEntered(LobbyEnter_t result)
    {
        if (NetworkServer.active) return;

        CurrentLobby = new CSteamID(result.m_ulSteamIDLobby);
        string hostSteamId = SteamMatchmaking.GetLobbyData(CurrentLobby, HostAddressKey);

        // address is steamid
        NetworkManager.singleton.networkAddress = hostSteamId;
        NetworkManager.singleton.StartClient();
    }
}