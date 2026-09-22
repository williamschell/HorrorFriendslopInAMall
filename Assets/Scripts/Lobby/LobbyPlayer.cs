using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class LobbyPlayer : NetworkBehaviour
{
    public static readonly string[] CharacterNames =
        { "Dave", "Investigator", "Alien", "Influencer", "Security Guard" };

    // list of lobby playas
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    [SyncVar] public int playerNumber;
    [SyncVar] public bool isHostPlayer;
    [SyncVar] public int selectedCharacter = -1;
    // -1 means no player is selected ^^
    public bool HasCharacter => selectedCharacter >= 0;

    public override void OnStartServer()
    {
        playerNumber = GetFreePlayerNumber();
        isHostPlayer = connectionToClient == NetworkServer.localConnection;
    }

    public override void OnStartClient() { All.Add(this); }
    public override void OnStopClient() { All.Remove(this); }


    [Command]
    public void CmdSelectCharacter(int index)
    {
        if (index < 0 || index >= CharacterNames.Length) return;

        LobbyPlayer owner = FindOwnerOf(index);
        //does somebody already own this character?
        if (owner != null && owner != this) return;

        selectedCharacter = index;
    }

    [Command]
    public void CmdDeselect()
    {
        selectedCharacter = -1;
    }

    [Command]
    public void CmdStartGame()
    {
        if (!isHostPlayer) return;
        if (!EveryoneHasPicked()) return;
        RpcGameStarted();
    }

    [ClientRpc]
    void RpcGameStarted()
    {
        Debug.Log("started game");
    }

    public static LobbyPlayer FindOwnerOf(int characterIndex)
    {
        foreach (LobbyPlayer p in All)
            if (p != null && p.selectedCharacter == characterIndex) return p;
        return null;
    }

    public static bool EveryoneHasPicked()
    {
        if (All.Count == 0) return false;
        foreach (LobbyPlayer p in All)
            if (p != null && !p.HasCharacter) return false;
        return true;
    }

    int GetFreePlayerNumber()
    {
        for (int n = 1; n <= 5; n++)
        {
            bool used = false;
            foreach (LobbyPlayer p in All)
                if (p != null && p.playerNumber == n) used = true;
            if (!used) return n;
        }
        return 0;
    }
}