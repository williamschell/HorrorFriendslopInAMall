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
    public float proofToWin = 25f;

    [Header("round state")]
    [SyncVar] public bool roundActive;
    [SyncVar] public int aliveHumans;
    [SyncVar] public float proofMeter;
    [SyncVar] double roundStartTime;
    [SyncVar] float finalRoundTime;

    public float RoundTime => roundActive ? (float)(NetworkTime.time - roundStartTime) : finalRoundTime;

    readonly List<Transform> usedSpawnPoints = new List<Transform>();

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
        roundStartTime = NetworkTime.time;
        roundActive = true;
        Debug.Log($"booyah. {humanCount} humans and 1 alien");
    }

    [Server]
    public void AddProof(float amount)
    {
        // THIS IS THE NEW RECORDING SYSTEM I ADDED FROM THE ALIEN FILE, NOT SURE WHAT WE ARE DOING WITH IT BUT THIS IS TEMP SOLUTION
        if (!roundActive) return;

        proofMeter = Mathf.Min(proofMeter + amount, proofToWin);
        if (proofMeter >= proofToWin) EndRound(true);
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
    void EndRound(bool humansWon)
    {
        // final time at the end recorded
        finalRoundTime = RoundTime;
        roundActive = false;
        RpcRoundEnded(humansWon);
    }

    [ClientRpc]
    void RpcRoundEnded(bool humansWon)
    {
        Debug.Log(humansWon ? "BOOOYAHHHH W HUMANS" : "W alien ig...");
        // TODO: show a win screen here, send everyone back to lobby
    }


    [Server]
    void AddScore(float score) {
        proofMeter += score;
    }

    
}