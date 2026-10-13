using Mirror;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using UnityEngine;

public class LobbyNetworkManager : NetworkManager
{
    [Header("game scnee")]
    public string gameSceneName = "Game";
    [Header("lobby scene")]
    public string lobbySceneName = "Lobby";
    // dave, investigator, alien, influencer, security guard <- THIS ORDER, IMPORTANT!!!
    [Header("prefab for each character")]
    public GameObject[] characterPrefabs = new GameObject[5];

    readonly Dictionary<int, int> chosenCharacters = new Dictionary<int, int>();

    readonly HashSet<int> spawnedConnections = new HashSet<int>();

    bool roundStarted;

    bool InGameScene => SceneManager.GetActiveScene().name == gameSceneName;

    public void StartGameFromLobby()
    {
        if (!NetworkServer.active || NetworkServer.isLoadingScene || InGameScene) return;

        chosenCharacters.Clear();
        spawnedConnections.Clear();
        roundStarted = false;

        // copy down characters for each player
        foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
        {
            if (conn.identity == null) continue;

            LobbyPlayer lobbyPlayer = conn.identity.GetComponent<LobbyPlayer>();
            if (lobbyPlayer != null && lobbyPlayer.HasCharacter)
            {
                chosenCharacters[conn.connectionId] = lobbyPlayer.selectedCharacter;
            }
        }

        ServerChangeScene(gameSceneName);
    }


    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (!InGameScene)
        {
            base.OnServerAddPlayer(conn);
            return;
        }

        if (!chosenCharacters.TryGetValue(conn.connectionId, out int character))
        {
            Debug.LogWarning($"connection {conn.connectionId} has no character so they wont be spawned");
            return;
        }

        if (character < 0 || character >= characterPrefabs.Length || characterPrefabs[character] == null)
        {
            Debug.LogError($"no prefab assigned for character {character}");
            return;
        }

        GameplayManager gm = GameplayManager.Instance;
        if (gm == null)
        {
            Debug.LogError("put in a gameplay manager sonion");
            return;
        }

        bool isAlien = character == LobbyPlayer.AlienIndex;
        Transform spawnPoint = gm.GetSpawnPoint(isAlien);

        GameObject player = Instantiate(characterPrefabs[character], spawnPoint.position, spawnPoint.rotation);
        player.name = $"{LobbyPlayer.CharacterNames[character]} [conn {conn.connectionId}]";
        NetworkServer.AddPlayerForConnection(conn, player);

        spawnedConnections.Add(conn.connectionId);
        TryStartRound();
    }

    void TryStartRound()
    {
        if (roundStarted || !InGameScene || GameplayManager.Instance == null) return;
        if (chosenCharacters.Count == 0) return;

        int humans = 0;
        foreach (KeyValuePair<int, int> pick in chosenCharacters)
        {
            // wait for all to load
            if (!spawnedConnections.Contains(pick.Key)) return;
            if (pick.Value != LobbyPlayer.AlienIndex) humans++;
        }

        roundStarted = true;
        GameplayManager.Instance.StartRound(humans);
    }

    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        chosenCharacters.Remove(conn.connectionId);
        spawnedConnections.Remove(conn.connectionId);
        base.OnServerDisconnect(conn);
        TryStartRound();
    }


    public void ReturnToLobby()
    {
        if (!NetworkServer.active || NetworkServer.isLoadingScene || !InGameScene) return;

        chosenCharacters.Clear();
        spawnedConnections.Clear();
        roundStarted = false;

        ServerChangeScene(lobbySceneName);
    }
}