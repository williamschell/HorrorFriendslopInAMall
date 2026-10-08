using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

public class AlienAttack : NetworkBehaviour
{
    [Header("attack")]
    public float attackRange = 2.5f;
    public float attackAngle = 60f;
    public float attackCooldown = 1.5f;
    public float knockoutSeconds = 30f;
    public float eyeHeight = 1.5f;

    double nextAttackTime;
    bool cursorWasLocked;

    void Update()
    {
        if (!isLocalPlayer) return;

        Mouse mouse = Mouse.current;
        bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;

        if (mouse != null && cursorLocked && cursorWasLocked && mouse.leftButton.wasPressedThisFrame)
            CmdAttack();

        cursorWasLocked = cursorLocked;
    }

    [Command]
    void CmdAttack()
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm == null || !gm.roundActive) return;
        if (NetworkTime.time < nextAttackTime) return;

        nextAttackTime = NetworkTime.time + attackCooldown;

        HumanKnockout target = FindTarget();
        if (target == null)
        {
            TargetAttackResult("missed.... u suck");
            return;
        }   

        target.KnockOut(knockoutSeconds, target.transform.position - transform.position);


        Alien alien = GetComponent<Alien>();
        if (alien != null) alien.isBeingRecorded = false;

        TargetAttackResult($"knocked this mf out: {target.name}");
    }


    [TargetRpc]
    void TargetAttackResult(string result)
    {
        Debug.Log($"I JUST DID THIS!!:: {result}");
    }


    HumanKnockout FindTarget()
    {
        HumanKnockout best = null;
        float bestDistance = attackRange;

        foreach (HumanKnockout human in HumanKnockout.All)
        {
            if (human == null || human.isKnockedOut) continue;

            Vector3 toHuman = human.transform.position - transform.position;
            toHuman.y = 0f;
            float distance = toHuman.magnitude;

            if (distance > bestDistance) continue;
            if (Vector3.Angle(transform.forward, toHuman) > attackAngle) continue;

            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 chest = human.transform.position + Vector3.up * 1f;
            if (Physics.Linecast(eye, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(human.transform))
                continue;

            best = human;
            bestDistance = distance;
        }

        return best;
    }
}