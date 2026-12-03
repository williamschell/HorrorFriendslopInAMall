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

    [Header("proximity chat (voice) - tweak live in play mode")]
    public ProximityChatSettings proximityChat = new ProximityChatSettings();

    [Header("footsteps (everyone hears everyone nearby)")]
    public FootstepSettings footsteps = new FootstepSettings();

    [Header("noise alerts (alien only)")]
    [Tooltip("icon the alien sees wherever a human makes a loud noise")]
    public Texture2D noiseNotificationIcon;
    [Tooltip("sound the alien hears coming FROM the direction of each noise")]
    public AudioClip noiseNotificationSound;
    [Range(0f, 1f)] public float noiseNotificationVolume = 0.8f;

    [Header("lobby music (loops while in the lobby)")]
    public AudioClip lobbyMusic;
    [Range(0f, 1f)] public float lobbyMusicVolume = 0.5f;

    [Header("role intro (screen between lobby and gameplay)")]
    [Tooltip("how long everyone sees their role screen before spawning in. 0 = skip it")]
    public float roleIntroSeconds = 9f;
    [Tooltip("song that plays during the role intro / loading screen. leave empty for silence")]
    public AudioClip roleIntroMusic;
    // same order as characterPrefabs: dave, investigator, alien, influencer, security guard
    public RoleIntroEntry[] roleIntros =
    {
        new RoleIntroEntry
        {
            roleTitle = "Dave",
            teamLabel = "Human",
            accentColor = new Color(1f, 0.7f, 0.25f),
            objective =
                "Help your crew prove the alien is real and get out alive.\n\n" +
                "• Press <b>E</b> to throw beer bottles and cause a distraction\n" +
                "• Stick together, the dark is not your friend\n" +
                "• Friend cocooned? Hold <b>F</b> on them to cut them free\n" +
                "• If everyone gets cocooned, you all lose",
            lore =
                "Dave fell asleep in a massage chair at closing time. Again. He woke up to dead lights, " +
                "chained doors, and something wet dragging itself past the food court. He has a six-pack, " +
                "a strong arm, and absolutely no plan.",
        },
        new RoleIntroEntry
        {
            roleTitle = "Investigator",
            teamLabel = "Human",
            accentColor = new Color(0.45f, 0.75f, 1f),
            objective =
                "Gather hard evidence of the alien and fill the proof meter.\n\n" +
                "• Pull out your Polaroid and snap clear shots of the creature\n" +
                "• Use your flashlight to see, but light gets noticed\n" +
                "• Friend cocooned? Hold <b>F</b> on them to cut them free\n" +
                "• If everyone gets cocooned, you all lose",
            lore =
                "Twelve years of chasing reports nobody believed. The night guard's last radio call mentioned " +
                "\"something in the vents,\" then nothing. You brought film because film doesn't lie, and " +
                "tonight you finally get to be right.",
        },
        new RoleIntroEntry
        {
            roleTitle = "The Alien",
            teamLabel = "Alien",
            accentColor = new Color(1f, 0.3f, 0.25f),
            objective =
                "Hunt the humans before they can prove you exist.\n\n" +
                "• <b>Left click</b> to knock a human out\n" +
                "• <b>E</b> to pick them up, <b>F</b> to cocoon them on a wall or floor\n" +
                "• You see by ultrasound: noise gives them away\n" +
                "• Cocoon every human at once to win",
            lore =
                "It came down through the skylight above the fountain three nights ago. It does not like " +
                "being seen. It does not like being filmed. And it has learned that the soft ones always " +
                "come back to look for each other.",
        },
        new RoleIntroEntry
        {
            roleTitle = "Influencer",
            teamLabel = "Human",
            accentColor = new Color(1f, 0.4f, 0.8f),
            objective =
                "Get the clip that proves it, and live long enough to post it.\n\n" +
                "• Pull out your phone and record the alien to build proof\n" +
                "• The longer you keep it in frame, the better the footage\n" +
                "• Friend cocooned? Hold <b>F</b> on them to cut them free\n" +
                "• If everyone gets cocooned, you all lose",
            lore =
                "\"24 Hours in an Abandoned Mall\" was supposed to be a bit. Then the stream caught something " +
                "moving behind the escalator, and chat called it fake. You are not leaving until you have " +
                "the footage that shuts them up.",
        },
        new RoleIntroEntry
        {
            roleTitle = "Security Guard",
            teamLabel = "Human",
            accentColor = new Color(0.4f, 1f, 0.55f),
            objective =
                "Keep the others alive while they gather proof.\n\n" +
                "• You know these halls, so lead the way\n" +
                "• Watch your crew's backs while they get evidence\n" +
                "• Friend cocooned? Hold <b>F</b> on them to cut them free\n" +
                "• If everyone gets cocooned, you all lose",
            lore =
                "Third week on the night shift. Your partner went to check a noise in the service corridor " +
                "two hours ago and his radio has been static ever since. Corporate says stay at your post. " +
                "Corporate isn't here.",
        },
    };

    // server clock time the intro ends; players aren't spawned until then
    double introEndsAt;

    readonly Dictionary<int, int> chosenCharacters = new Dictionary<int, int>();

    readonly HashSet<int> spawnedConnections = new HashSet<int>();

    bool roundStarted;

    bool InGameScene => SceneManager.GetActiveScene().name == gameSceneName;

    public override void ServerChangeScene(string newSceneName)
    {
        base.ServerChangeScene(newSceneName);
        // hosting from the main menu: hold the lobby scene back while the menu camera flies down to it
        MenuToLobbyFlight.HoldLobbyScene();
    }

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

        // tell everyone who they are BEFORE the scene change, so the intro covers the loading too
        introEndsAt = 0;
        if (roleIntroSeconds > 0f)
        {
            introEndsAt = Time.unscaledTimeAsDouble + roleIntroSeconds;
            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (chosenCharacters.TryGetValue(conn.connectionId, out int character))
                    conn.Send(new RoleIntroMessage { character = character, seconds = roleIntroSeconds });
            }
        }

        ServerChangeScene(gameSceneName);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        NetworkClient.RegisterHandler<RoleIntroMessage>(OnRoleIntroMessage);
        NoiseAlerts.RegisterClientHandlers();
        ProximityChat.StartClient();
    }

    public override void OnStopClient()
    {
        ProximityChat.StopClient();
        base.OnStopClient();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        NoiseAlerts.RegisterServerHandlers();
        ProximityChat.StartServer();
    }

    void OnRoleIntroMessage(RoleIntroMessage msg)
    {
        if (msg.character < 0 || msg.character >= roleIntros.Length || roleIntros[msg.character] == null) return;

        RoleIntroEntry entry = roleIntros[msg.character];
        GameObject model = entry.previewModelOverride;
        if (model == null && msg.character < characterPrefabs.Length) model = characterPrefabs[msg.character];

        RoleIntroScreen.Show(entry, model, msg.seconds, roleIntroMusic);
    }


    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (!InGameScene)
        {
            base.OnServerAddPlayer(conn);
            return;
        }

        // hold the spawn until the role intro is over, so nobody can move (or get grabbed) during it
        double wait = introEndsAt - Time.unscaledTimeAsDouble;
        if (wait > 0)
        {
            StartCoroutine(SpawnAfterIntro(conn, (float)wait));
            return;
        }

        SpawnGamePlayer(conn);
    }

    System.Collections.IEnumerator SpawnAfterIntro(NetworkConnectionToClient conn, float wait)
    {
        yield return new WaitForSecondsRealtime(wait);

        // they may have left, or we may have gone back to the lobby, while waiting
        if (conn == null || !NetworkServer.connections.ContainsKey(conn.connectionId)) yield break;
        if (conn.identity != null || !InGameScene) yield break;

        SpawnGamePlayer(conn);
    }

    void SpawnGamePlayer(NetworkConnectionToClient conn)
    {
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

        introEndsAt = 0;
        chosenCharacters.Clear();
        spawnedConnections.Clear();
        roundStarted = false;

        ServerChangeScene(lobbySceneName);
    }
}