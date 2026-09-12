using UnityEngine;
using Mirror;

public class GameplayManager : NetworkBehaviour
{
    [SyncVar]
    public int score = 0;
}
