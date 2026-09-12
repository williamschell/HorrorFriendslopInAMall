using UnityEngine;
using Mirror;
using System.Collections;
public class Alien : NetworkBehaviour
{
    public GameplayManager gameplayManager;

    [SyncVar]
    public bool isBeingRecorded = false;

    [Command (requiresAuthority = false)]
    void Start()
    {
        if (!isServer) return;
        StartCoroutine(addScoreToGameplayManager());
    }

    IEnumerator addScoreToGameplayManager()
    {
        if (isBeingRecorded)
        {
            gameplayManager.score += 1;
        }
        Debug.Log(gameplayManager.score);
        yield return new WaitForSeconds(1);
    }
}
