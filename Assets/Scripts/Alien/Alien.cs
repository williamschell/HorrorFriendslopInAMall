using UnityEngine;
using Mirror;
using System.Collections;
public class Alien : NetworkBehaviour
{
    public GameplayManager gameplayManager;

    [SyncVar]
    public bool isBeingRecorded = false;

    [Command (requiresAuthority = false)]

    private void Update()
    {
        if (!isServer || !isBeingRecorded) return;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null)
        {
            gm.AddProof(Time.deltaTime);
        }
    }



    
}
