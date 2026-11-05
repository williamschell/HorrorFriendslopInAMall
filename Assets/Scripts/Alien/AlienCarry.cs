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

        HumanKnockout target = FindKnockedHuman(out float closestSeen);
        if (target == null)
        {
            if (closestSeen < float.MaxValue)
                TargetResult($"nobody to grab... closest knocked-out human is {closestSeen:0.0}m away");
            else
                TargetResult("nobody to grab... no one is knocked out");
            return;
        }

        target.PickUp(netIdentity);
        carried = target;
        TargetResult($"grabbed {target.name}");
    }

    HumanKnockout FindKnockedHuman(out float closestSeen)
    {
        HumanKnockout best = null;
        float bestDistance = pickupRange;
        closestSeen = float.MaxValue;

        foreach (HumanKnockout human in HumanKnockout.All)
        {
            if (human == null || !human.isKnockedOut || human.carrier != null) continue;

            // whichever is closer: the player object or the actual flopped-over body
            float toPlayer = Vector3.Distance(transform.position, human.transform.position);
            float toBody = Vector3.Distance(transform.position, human.BodyPosition);
            float distance = Mathf.Min(toPlayer, toBody);

            closestSeen = Mathf.Min(closestSeen, distance);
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