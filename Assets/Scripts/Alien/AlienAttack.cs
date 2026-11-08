using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

public class AlienAttack : NetworkBehaviour
{
    [Header("attack")]
    [Tooltip("measured from the alien's eyes to the human's chest")]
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
            CmdAttack(AimDirection());

        cursorWasLocked = cursorLocked;
    }

    Vector3 AimDirection()
    {
        AlienMovement movement = GetComponent<AlienMovement>();
        if (movement != null && movement.cameraRoot != null) return movement.cameraRoot.forward;
        return transform.forward;
    }

    [Command]
    void CmdAttack(Vector3 aim)
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm == null || !gm.roundActive) return;
        if (NetworkTime.time < nextAttackTime) return;

        nextAttackTime = NetworkTime.time + attackCooldown;

        if (aim.sqrMagnitude < 0.001f) aim = transform.forward;
        HumanKnockout target = FindTarget(aim.normalized);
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

    HumanKnockout FindTarget(Vector3 aim)
    {
        HumanKnockout best = null;
        float bestDistance = attackRange;

        Vector3 eye = transform.position + transform.up * eyeHeight;

        foreach (HumanKnockout human in HumanKnockout.All)
        {
            if (human == null || human.isKnockedOut || human.IsCocooned) continue;

            Vector3 chest = human.transform.position + Vector3.up * 1f;
            Vector3 toHuman = chest - eye;
            float distance = toHuman.magnitude;

            if (distance > bestDistance) continue;
            if (Vector3.Angle(aim, toHuman) > attackAngle) continue;

            if (Physics.Linecast(eye, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(human.transform))
                continue;

            best = human;
            bestDistance = distance;
        }

        return best;
    }
}