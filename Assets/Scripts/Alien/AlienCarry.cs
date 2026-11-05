using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

public class AlienCarry : NetworkBehaviour
{
    [Tooltip("empty child IN FRONT of the alien at chest height, where carried humans are held")]
    public Transform carryPoint;

    [Tooltip("how far the grab reaches, measured from the alien's camera (which is ~3.5m off the ground)")]
    public float grabReach = 6f;
    [Tooltip("how thick the grab ray is. bigger = more forgiving aim")]
    public float grabRadius = 0.4f;
    [Tooltip("only for humans whose model has no colliders: pretend hitbox size around the body")]
    public float noHitboxBodyRadius = 1f;

    // extra leeway for the server's range check, the alien may have moved since pressing E
    const float ServerReachSlack = 2f;
    const int GrabLayers = Physics.DefaultRaycastLayers;

    HumanKnockout carried;

    void Update()
    {
        if (!isLocalPlayer) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
        {
            HumanKnockout target = FindAimedHuman(out Vector3 grabPoint);
            CmdTogglePickup(target != null ? target.netIdentity : null, grabPoint);
        }
    }

    HumanKnockout FindAimedHuman(out Vector3 grabPoint)
    {
        grabPoint = Vector3.zero;

        Transform eye = Eye();
        
        HumanKnockout[] humans = FindObjectsByType<HumanKnockout>();

        HumanKnockout best = null;
        float bestDistance = float.MaxValue;

        RaycastHit[] hits = Physics.SphereCastAll(eye.position, grabRadius, eye.forward, grabReach, GrabLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance >= bestDistance) continue;

            HumanKnockout human = BodyOwner(hit.collider.transform, humans);
            if (human == null || !CanGrab(human)) continue;

            Vector3 point = hit.collider.bounds.center;
            if (IsBlocked(eye.position, point, human)) continue;

            best = human;
            bestDistance = hit.distance;
            grabPoint = point;
        }

        if (best != null) return best;

        foreach (HumanKnockout human in humans)
        {
            if (!CanGrab(human) || HasHitboxes(human)) continue;

            Vector3 point = human.BodyPosition + Vector3.up * 0.3f;
            Vector3 toBody = point - eye.position;
            float along = Vector3.Dot(toBody, eye.forward);
            if (along < 0f || along > grabReach || along >= bestDistance) continue;

            float offAim = Vector3.Cross(eye.forward, toBody).magnitude;
            if (offAim > grabRadius + noHitboxBodyRadius) continue;
            if (IsBlocked(eye.position, point, human)) continue;

            best = human;
            bestDistance = along;
            grabPoint = point;
        }

        return best;
    }

    Transform Eye()
    {
        AlienMovement movement = GetComponent<AlienMovement>();
        return movement != null && movement.cameraRoot != null ? movement.cameraRoot : transform;
    }

    static bool CanGrab(HumanKnockout human)
    {
        return human != null && human.isKnockedOut && human.carrier == null;
    }

    static bool HasHitboxes(HumanKnockout human)
    {
        return human.model != null && human.model.GetComponentInChildren<Collider>(true) != null;
    }

    // the ragdoll gets unparented from the player when knocked out,
    // so GetComponentInParent<HumanKnockout>() can't find it from a bone
    static HumanKnockout BodyOwner(Transform bone, HumanKnockout[] humans)
    {
        foreach (HumanKnockout human in humans)
            if (IsPartOf(bone, human)) return human;
        return null;
    }

    static bool IsPartOf(Transform part, HumanKnockout human)
    {
        return human != null && (part.IsChildOf(human.transform) || (human.model != null && part.IsChildOf(human.model)));
    }

    static bool IsBlocked(Vector3 from, Vector3 to, HumanKnockout human)
    {
        return Physics.Linecast(from, to, out RaycastHit hit, GrabLayers, QueryTriggerInteraction.Ignore)
            && !IsPartOf(hit.collider.transform, human);
    }

    [Command]
    void CmdTogglePickup(NetworkIdentity targetIdentity, Vector3 grabPoint)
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

        if (targetIdentity == null)
        {
            TargetResult("nobody to grab... aim at a knocked-out human");
            return;
        }

        HumanKnockout target = targetIdentity.GetComponent<HumanKnockout>();
        if (!CanGrab(target))
        {
            TargetResult("can't grab that one, they're awake or already carried");
            return;
        }

        // grabPoint comes from the client because the server's copy of the ragdoll can be
        // somewhere else entirely. this only stops grabs that are way out of reach
        float distance = Vector3.Distance(Eye().position, grabPoint);
        if (distance > grabReach + ServerReachSlack)
        {
            TargetResult($"too far to grab ({distance:0.0}m)");
            return;
        }

        target.PickUp(netIdentity);
        carried = target;
        TargetResult($"grabbed {target.name}");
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
