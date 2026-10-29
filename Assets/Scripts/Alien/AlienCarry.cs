using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

public class AlienCarry : NetworkBehaviour
{
    [Tooltip("empty child IN FRONT of the alien at chest height, where carried humans are held")]
    public Transform carryPoint;
    public float pickupRange = 2.5f;

    HumanKnockout carried;

    void Update()
    {
        if (!isLocalPlayer) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            CmdTogglePickup();
    }

    [Command]
    void CmdTogglePickup()
    {
        if (carried != null && carried.carrier != netIdentity) carried = null;

        if (carried != null)
        {
            carried.Drop();
            carried = null;
            TargetResult("dropped em");
            return;
        }

        GameplayManager gm = GameplayManager.Instance;
        if (gm == null || !gm.roundActive) return;

        HumanKnockout target = FindKnockedHuman();
        if (target == null)
        {
            TargetResult("nobody to grab...");
            return;
        }

        target.PickUp(netIdentity);
        carried = target;
        TargetResult($"grabbed {target.name}");
    }

    HumanKnockout FindKnockedHuman()
    {
        HumanKnockout best = null;
        float bestDistance = pickupRange;

        foreach (HumanKnockout human in HumanKnockout.All)
        {
            if (human == null || !human.isKnockedOut || human.carrier != null) continue;

            float distance = Vector3.Distance(transform.position, human.transform.position);
            if (distance > bestDistance) continue;

            best = human;
            bestDistance = distance;
        }

        return best;
    }

    public override void OnStopServer()
    {
        if (carried != null) carried.Drop();
    }

    [TargetRpc]
    void TargetResult(string message)
    {
        Debug.Log($"carry: {message}");
    }
}