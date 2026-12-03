using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class GameplayManager : NetworkBehaviour
{
    public static GameplayManager Instance { get; private set; }

    [Header("spawn points")]
    public Transform[] humanSpawnPoints;
    public Transform[] alienSpawnPoints;

    [Header("rules")]
    [SerializeField] public float proofToWin = 0f;
    [Tooltip("how long the win screen shows before everyone goes back to the lobby. 0 = stays until someone presses space")]
    public float secondsBeforeLobby = 6f;

    [Header("round state")]
    [SyncVar] public bool roundActive;
    [SyncVar] public bool roundOver;
    [SyncVar] public bool humansWon;
    [SyncVar] public int aliveHumans;
    [SyncVar] public float proofMeter;
    [SyncVar] double roundStartTime;
    [SyncVar] float finalRoundTime;
    [SyncVar] double lobbyReturnTime;

    public float RoundTime => roundActive ? (float)(NetworkTime.time - roundStartTime) : finalRoundTime;
    public float SecondsUntilLobby => roundOver ? Mathf.Max(0f, (float)(lobbyReturnTime - NetworkTime.time)) : 0f;

    readonly List<Transform> usedSpawnPoints = new List<Transform>();
    bool returningToLobby;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public Transform GetSpawnPoint(bool forAlien)
    {
        // lets uhhhh randomly assign spawn points shall we?
        Transform[] points = forAlien ? alienSpawnPoints : humanSpawnPoints;

        List<Transform> options = new List<Transform>();
        foreach (Transform point in points)
            if (point != null && !usedSpawnPoints.Contains(point)) options.Add(point);

        // reuse instead of failing just in case
        if (options.Count == 0)
            foreach (Transform point in points)
                if (point != null) options.Add(point);

        if (options.Count == 0)
        {
            Debug.LogError($"set some spawn points mf");
            return transform;
        }

        Transform chosen = options[Random.Range(0, options.Count)];
        usedSpawnPoints.Add(chosen);
        return chosen;
    }

    [Server]
    public void StartRound(int humanCount)
    {
        // set all of the stats and stuffies
        aliveHumans = humanCount;
        proofMeter = 0f;
        finalRoundTime = 0f;
        roundOver = false;
        humansWon = false;
        roundStartTime = NetworkTime.time;
        roundActive = true;
        Debug.Log($"booyah. {humanCount} humans and 1 alien");
    }

    [Server]
    public void AddProof(float amount)
    {
        if (!roundActive) return;

        proofMeter = Mathf.Min(proofMeter + amount, proofToWin);
        if (proofMeter >= proofToWin) EndRound(true);
    }

    // HumanKnockout and HumanCocoon call this whenever someone goes down, gets up, or gets cocooned or freed
    [Server]
    public void RefreshStandingHumans()
    {
        int standing = 0;
        int cocooned = 0;
        foreach (HumanKnockout human in HumanKnockout.All)
        {
            if (human == null) continue;
            if (human.IsCocooned) cocooned++;
            else if (!human.isKnockedOut) standing++;
        }

        aliveHumans = standing;

        // everyone's cocooned at the same time = alien wins
        if (roundActive && HumanKnockout.All.Count > 0 && cocooned == HumanKnockout.All.Count) EndRound(false);
    }

    [Server]
    public void HumanDied()
    {
        //TODO: make this kill a human through the alien script
        if (!roundActive) return;

        aliveHumans = Mathf.Max(aliveHumans - 1, 0);
        if (aliveHumans == 0) EndRound(false);
    }

    [Server]
    void EndRound(bool humansWin)
    {
        if (roundOver) return;

        finalRoundTime = RoundTime;
        roundActive = false;
        humansWon = humansWin;
        lobbyReturnTime = NetworkTime.time + secondsBeforeLobby;
        roundOver = true;

        Debug.Log(humansWin ? "BOOOYAHHHH W HUMANS" : "W alien ig...");
    }

    void Update()
    {
        // SEND EVERYONE BACK AFTER WIN SCREEN WOO!!!
        if (!isServer || !roundOver || secondsBeforeLobby <= 0f) return;
        if (NetworkTime.time < lobbyReturnTime) return;

        SendEveryoneToLobby();
    }

    // any player pressing space on the win screen sends everyone back
    [Command(requiresAuthority = false)]
    public void CmdReturnToLobby()
    {
        if (roundOver) SendEveryoneToLobby();
    }

    [Server]
    void SendEveryoneToLobby()
    {
        if (returningToLobby) return;

        returningToLobby = true;
        LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
        if (manager != null) manager.ReturnToLobby();
    }
}