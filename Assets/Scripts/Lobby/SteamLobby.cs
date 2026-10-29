using System;
using Mirror;
using Steamworks;
using UnityEngine;

public class SteamLobby : MonoBehaviour
{
    public static SteamLobby Instance { get; private set; }
    public static CSteamID CurrentLobby { get; private set; }

    const string HostAddressKey = "HostAddress";

    const string GameKey = "game";
    const string GameValue = "HorrorFriendslopInAMall";

    Callback<LobbyCreated_t> lobbyCreated;
    Callback<GameLobbyJoinRequested_t> joinRequested;
    Callback<LobbyEnter_t> lobbyEntered;
    CallResult<LobbyMatchList_t> lobbyListResult;

    Action<string> status;

    void Start()
    {
        if (Instance != null && Instance != this) return;
        Instance = this;

        if (!SteamBootstrap.Ready) return;
        lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
        joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
        lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
        lobbyListResult = CallResult<LobbyMatchList_t>.Create(OnLobbyList);
    }

    public void HostGame()
    {
        if (!SteamBootstrap.Ready) return;
        SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, NetworkManager.singleton.maxConnections);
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
        SteamMatchmaking.SetLobbyData(CurrentLobby, GameKey, GameValue); // so the join button can find it
        NetworkManager.singleton.StartHost();
    }

    public void SetJoinable(bool joinable)
    {
        if (SteamBootstrap.Ready && CurrentLobby.IsValid())
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, joinable);
    }

    // maybe if we wanna add an invite friends button idek...
    public void InviteFriends()
    {
        if (CurrentLobby.IsValid()) SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
    }

    // join button now...
    public void JoinFirstLobby(Action<string> statusCallback = null)
    {
        status = statusCallback;

        if (!SteamBootstrap.Ready)
        {
            Report("steam isnt running....");
            return;
        }

        Report("looking for a lobby... or somethin..");

        SteamMatchmaking.AddRequestLobbyListStringFilter(GameKey, GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);

        SteamAPICall_t call = SteamMatchmaking.RequestLobbyList();
        lobbyListResult.Set(call);
    }

    void OnLobbyList(LobbyMatchList_t result, bool ioFailure)
    {
        if (ioFailure || result.m_nLobbiesMatching == 0)
        {
            Report("no lobbies found....");
            return;
        }

        Report("found one, joining...");
        SteamMatchmaking.JoinLobby(SteamMatchmaking.GetLobbyByIndex(0));
    }

    void OnJoinRequested(GameLobbyJoinRequested_t request)
    {
        SteamMatchmaking.JoinLobby(request.m_steamIDLobby);
    }

    void OnLobbyEntered(LobbyEnter_t result)
    {
        if (NetworkServer.active) return;

        if (result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
        {
            Report("couldnt get into that lobby....");
            return;
        }

        CurrentLobby = new CSteamID(result.m_ulSteamIDLobby);
        string hostSteamId = SteamMatchmaking.GetLobbyData(CurrentLobby, HostAddressKey);

        if (string.IsNullOrEmpty(hostSteamId))
        {
            Report("that lobby has no host??");
            return;
        }

        Report("JOINING IT WORKED HOLY SHIZ...");
        NetworkManager.singleton.networkAddress = hostSteamId;
        NetworkManager.singleton.StartClient();
    }

    void Report(string message)
    {
        Debug.Log(message);
        status?.Invoke(message);
    }
}