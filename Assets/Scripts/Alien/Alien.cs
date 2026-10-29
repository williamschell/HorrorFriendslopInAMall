using UnityEngine;
using Mirror;

public class Alien : NetworkBehaviour
{
    [SyncVar]
    public bool isBeingRecorded = false;

    void Update()
    {
        if (!isServer || !isBeingRecorded) return;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null) gm.AddProof(Time.deltaTime);
    }
}