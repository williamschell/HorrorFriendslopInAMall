using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

// goes on the alien. press F while carrying a human to stick them to the wall or floor you're facing
public class AlienCocoon : NetworkBehaviour
{
    [Tooltip("how far away a cocoon can be placed, measured from the alien's camera (which is ~3.5m off the ground)")]
    public float placeReach = 6f;
    [Tooltip("how far off a wall the human ends up")]
    public float wallGap = 0.6f;

    // extra leeway for the server's range check, the alien may have moved since pressing F
    const float ServerReachSlack = 2f;
    // surfaces flatter than this are floors, steeper are walls, and upside down ones are ceilings
    const float SurfaceNormalY = 0.5f;

    void Update()
    {
        if (!isLocalPlayer) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.fKey.wasPressedThisFrame || Cursor.lockState != CursorLockMode.Locked) return;

        Transform eye = Eye();
        if (HumanCocoon.CastAtMap(eye.position, eye.forward, placeReach, out RaycastHit surface))
            CmdCocoon(surface.point, surface.normal);
        else
            Debug.Log("cocoon: no wall or floor in reach");
    }

    Transform Eye()
    {
        AlienMovement movement = GetComponent<AlienMovement>();
        return movement != null && movement.cameraRoot != null ? movement.cameraRoot : transform;
    }

    [Command]
    void CmdCocoon(Vector3 point, Vector3 normal)
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm == null || !gm.roundActive) return;

        HumanKnockout human = CarriedHuman();
        if (human == null)
        {
            TargetResult("you're not carrying anyone");
            return;
        }

        HumanCocoon cocoon = human.GetComponent<HumanCocoon>();
        if (cocoon == null)
        {
            Debug.LogError($"{human.name} has no HumanCocoon component");
            return;
        }

        if (normal.sqrMagnitude < 0.01f) return;
        normal.Normalize();

        if (normal.y <= -SurfaceNormalY)
        {
            TargetResult("can't put a cocoon on the ceiling");
            return;
        }

        // the surface comes from the client, this only stops placements that are way out of reach
        float distance = Vector3.Distance(Eye().position, point);
        if (distance > placeReach + ServerReachSlack)
        {
            TargetResult($"too far to place ({distance:0.0}m)");
            return;
        }

        Vector3 facing;
        Vector3 feet;
        if (normal.y >= SurfaceNormalY)
        {
            // floor: stands on it, facing the alien
            facing = transform.position - point;
            feet = point;
        }
        else
        {
            // wall: back against it, with the middle of the cocoon where the alien aimed
            facing = normal;
            facing.y = 0f;
            facing.Normalize();

            Vector3 center = point + facing * wallGap;
            feet = center - Vector3.up * HumanCocoon.CenterHeight;

            // aimed low on the wall? don't sink into the floor
            if (HumanCocoon.CastAtMap(center, Vector3.down, HumanCocoon.CenterHeight, out RaycastHit floor))
                feet = floor.point;
        }

        facing.y = 0f;
        if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;

        cocoon.EnterCocoon(feet, Quaternion.LookRotation(facing, Vector3.up));
        TargetResult($"cocooned {human.name}");
    }

    HumanKnockout CarriedHuman()
    {
        foreach (HumanKnockout human in HumanKnockout.All)
            if (human != null && human.carrier == netIdentity) return human;
        return null;
    }

    [TargetRpc]
    void TargetResult(string message)
    {
        Debug.Log($"cocoon: {message}");
    }
}
