using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class LobbyPlayer : NetworkBehaviour
{
    public static readonly string[] CharacterNames =
        { "Dave", "Investigator", "Alien", "Influencer", "Security Guard" };

    public const int AlienIndex = 2;

    // list of lobby playas
    public static readonly List<LobbyPlayer> All = new List<LobbyPlayer>();

    [SyncVar] public int playerNumber;
    [SyncVar] public bool isHostPlayer;
    [SyncVar] public int selectedCharacter = -1;
    [SyncVar] public bool randomAssign = true;
    // -1 means no player is selected ^^
    public bool HasCharacter => selectedCharacter >= 0;

    public override void OnStartServer()
    {
        playerNumber = GetFreePlayerNumber();
        isHostPlayer = connectionToClient == NetworkServer.localConnection;
    }

    public override void OnStartClient()
    {
        All.RemoveAll(p => p == null);
        All.Add(this);
    }
    public override void OnStopClient() { All.Remove(this); }


    [Command]
    public void CmdSelectCharacter(int index)
    {
        LobbyPlayer host = All.Find(p => p.isHostPlayer);
        if (host != null && host.randomAssign == true) return;
        
        if (index < 0 || index >= CharacterNames.Length) return;

        LobbyPlayer owner = FindOwnerOf(index);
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
        // if random selection is assigned, clear all selections just in case, then assign a random character to each player
        // if not randomly selected, all players will have their character selected by now, just use those
        // choose the prefab each player will be playing as <- i lied, send the character info over to the actual game we will do it there instead.
        // hand the code over to the actual round start (this is just lobby start, thats where we will start the timer, gameplay,  assign a random spawn point (different scene) for each player - separate spawn points for aliens vs the other four, etc.)
        if (!isHostPlayer) return;
        if (!randomAssign && !EveryoneHasPicked()) return;

        if (randomAssign) {
            assignRandomToAll();
        } else {
            if (FindOwnerOf(2) == null) {
                int randomPlayer = Random.Range(0, All.Count);
                if (All[randomPlayer] != null) {
                    All[randomPlayer].selectedCharacter = 2;
                }
            }
        }

        foreach (LobbyPlayer p in All) {
            if (p != null) {
               // OUTDATED DONT EVEN BOTHER HERE BYE BYE KEEP GOING
               //DontDestroyOnLoad(p.gameObject);
            }
        }
        ((LobbyNetworkManager)NetworkManager.singleton).StartGameFromLobby();
    }


    private void assignRandomToAll() {

        List<int> pool = new List<int> {0, 1, 2, 3, 4};

        pool.Remove(2);
        
        // big shufflies
        for (int i = 0; i < pool.Count; i++) {
            int temp = pool[i];
            int randomIndex = Random.Range(i, pool.Count);
            pool[i] = pool[randomIndex];
            pool[randomIndex] = temp;
        }

        List<int> finalPool = new List<int>();

        finalPool.Add(2);

        for (int i = 0; i < All.Count - 1; i++){
            if (i < pool.Count) {
                finalPool.Add(pool[i]);
            }
        }

        for (int i = 0; i < finalPool.Count; i++) {
            int temp = finalPool[i];
            int randomIndex = Random.Range(i, finalPool.Count);
            finalPool[i] = finalPool[randomIndex];
            finalPool[randomIndex] = temp;
        }

        for (int p = 0; p < All.Count; p++) {
            if (All[p] != null && p < finalPool.Count) {
                All[p].selectedCharacter = finalPool[p];
            }
        }
    }

    [Command]
    public void CmdToggleRandom(bool frdawg) {
        if (!isHostPlayer) return;
        randomAssign = frdawg;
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