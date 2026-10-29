
using UnityEngine;
using Mirror;
using UnityEngine.Assemblies;

public class EquipSystem : NetworkBehaviour
{
   [Tooltip("Drag all local weapon GameObjects here. Ensure the hierarchy matches on all clients")]
   public GameObject[] gears;

    // SyncVar automatically synchronizes this variable from the server to all clients.
    // The 'hook' tells Mirror to run the 'OnGearChanged' method whenever the value changes.
    [SyncVar(hook = nameof(OnGearChanged))]
    private int currentActiveIndex = -1;
    public int CurrentActiveIndex => currentActiveIndex;

    void Update()
    {
        // Safety check: Only let the local player who owns this character press keys
        if (!isLocalPlayer) return;

        for (int i = 0; i < gears.Length; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                // Determine if we are putting it away (-1) or equipping a new one
                int nextIndex = (CurrentActiveIndex == i) ? -1 : i;

                // Commands are sent from the client and executed on the server
                CmdRequestGearChange(nextIndex);
            }
        }
    }

    // Tells the server to update the synchronized gear index
    [Command]
    private void CmdRequestGearChange(int targetIndex)
    {
        currentActiveIndex = targetIndex;
    }
    
    // Mirror automatically calls this on all clients when currentActiveIndex changes.
    // It passes the old value and the new value.
    private void OnGearChanged(int oldIndex, int newIndex)
    {
        for (int i = 0; i < gears.Length; i++)
        {
            if (gears[i] != null)
            {
                gears[i].SetActive(i == newIndex);
            }
        }
    }
}

