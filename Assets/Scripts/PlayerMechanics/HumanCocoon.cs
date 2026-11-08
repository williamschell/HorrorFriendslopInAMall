using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Mirror;

// goes on every human. handles being stuck in a cocoon AND freeing someone else from theirs
[RequireComponent(typeof(HumanKnockout))]
public class HumanCocoon : NetworkBehaviour
{
    public static readonly List<HumanCocoon> All = new List<HumanCocoon>();

    public const float CenterHeight = 1.1f;

    // how long the server waits without a rescuer's tick before the bar resets
    const float FreeHoldGrace = 0.25f;
    // extra leeway for the server's range check, the rescuer may have moved since pressing F
    const float ServerReachSlack = 1.5f;

    [Header("cocoon")]
    [Tooltip("the cocoon model, pivot at its feet. colliders on it get turned off. leave empty for a placeholder capsule")]
    public GameObject cocoonModel;

    [Header("freeing")]
    public float freeSeconds = 6f;
    [Tooltip("how far away you can free someone, measured from your camera")]
    public float freeReach = 3f;
    [Tooltip("how close your aim has to be to the middle of the cocoon")]
    public float freeAimRadius = 1f;

    // declared BEFORE isCocooned on purpose: Mirror syncs in this order
    [SyncVar] Vector3 anchorPosition;
    [SyncVar] Quaternion anchorRotation = Quaternion.identity;
    [SyncVar] public float freeProgress; // 0 to 1

    [SyncVar] public bool isCocooned;

    Vector3 Center => anchorPosition + Vector3.up * CenterHeight;

    HumanKnockout knockout;
    CharacterController controller;
    Renderer[] bodyRenderers;
    readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    GameObject visual;
    bool appliedCocooned;

    // server only
    HumanCocoon freeTarget;
    float lastFreeTime;

    // local player only
    HumanCocoon sentFreeTarget;

    void Awake()
    {
        knockout = GetComponent<HumanKnockout>();
        controller = GetComponent<CharacterController>();
        // grabbed now because the model gets unparented while ragdolled
        bodyRenderers = GetComponentsInChildren<Renderer>(true);

        // shows up orange in the alien's scan view
        AlienScanHighlight.MarkVisuals(gameObject);
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void OnDestroy()
    {
        if (visual != null) Destroy(visual);
    }

    public override void OnStopLocalPlayer()
    {
        CocoonBarUI.Hide();
    }

    // true for anything that's part of the mall itself, not a player, ragdoll bone or the alien
    static bool IsMapCollider(Collider col)
    {
        return col.attachedRigidbody == null && !(col is CharacterController);
    }

    public static bool CastAtMap(Vector3 from, Vector3 direction, float distance, out RaycastHit closest)
    {
        closest = default;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!IsMapCollider(hit.collider)) continue;
            if (!found || hit.distance < closest.distance)
            {
                closest = hit;
                found = true;
            }
        }
        return found;
    }

    [Server]
    public void EnterCocoon(Vector3 feet, Quaternion facing)
    {
        if (isCocooned) return;

        anchorPosition = feet;
        anchorRotation = facing;
        freeProgress = 0f;
        isCocooned = true;
        freeTarget = null;

        // the win check runs in here, so isCocooned has to be set first
        knockout.EndKnockout();
    }

    [Server]
    void Release()
    {
        isCocooned = false;
        freeProgress = 0f;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null) gm.RefreshStandingHumans();
    }

    [Server]
    void AddFreeTime(float seconds)
    {
        lastFreeTime = Time.time;
        freeProgress = Mathf.Clamp01(freeProgress + seconds / freeSeconds);
        if (freeProgress >= 1f) Release();
    }

    [Command]
    void CmdSetFreeTarget(NetworkIdentity target)
    {
        freeTarget = target != null ? target.GetComponent<HumanCocoon>() : null;
    }

    bool CanFreeOnServer(HumanCocoon target)
    {
        GameplayManager gm = GameplayManager.Instance;
        if (gm == null || !gm.roundActive) return false;
        if (target == null || target == this || !target.isCocooned) return false;
        if (isCocooned || knockout.isKnockedOut) return false;

        Vector3 eye = transform.position + Vector3.up * CenterHeight;
        return Vector3.Distance(eye, target.Center) <= freeReach + ServerReachSlack;
    }

    void Update()
    {
        if (isServer) ServerUpdate();
        if (isLocalPlayer) LocalPlayerUpdate();
    }

    void ServerUpdate()
    {
        if (freeTarget != null)
        {
            if (CanFreeOnServer(freeTarget)) freeTarget.AddFreeTime(Time.deltaTime);
            else freeTarget = null;
        }

        // you have to keep holding, letting go starts it over
        if (isCocooned && freeProgress > 0f && Time.time - lastFreeTime > FreeHoldGrace)
            freeProgress = 0f;
    }

    void LocalPlayerUpdate()
    {
        HumanCocoon aimed = CanFreeLocally() ? FindAimedCocoon() : null;

        Keyboard keyboard = Keyboard.current;
        bool holding = aimed != null && keyboard != null && keyboard.fKey.isPressed && Cursor.lockState == CursorLockMode.Locked;

        HumanCocoon wanted = holding ? aimed : null;
        if (wanted != sentFreeTarget)
        {
            sentFreeTarget = wanted;
            CmdSetFreeTarget(wanted != null ? wanted.netIdentity : null);
        }

        if (isCocooned && freeProgress > 0f) CocoonBarUI.Show("getting freed...", freeProgress);
        else if (aimed != null) CocoonBarUI.Show(holding ? "freeing..." : "hold F to free", aimed.freeProgress);
        else CocoonBarUI.Hide();
    }

    bool CanFreeLocally()
    {
        GameplayManager gm = GameplayManager.Instance;
        return gm != null && gm.roundActive && !isCocooned && !knockout.isKnockedOut;
    }

    HumanCocoon FindAimedCocoon()
    {
        Transform eye = knockout.playerCamera != null ? knockout.playerCamera : transform;

        HumanCocoon best = null;
        float bestOffAim = freeAimRadius;

        foreach (HumanCocoon cocoon in All)
        {
            if (cocoon == this || !cocoon.isCocooned) continue;

            Vector3 toCocoon = cocoon.Center - eye.position;
            float along = Vector3.Dot(toCocoon, eye.forward);
            if (along < 0f || along > freeReach) continue;

            float offAim = Vector3.Cross(eye.forward, toCocoon).magnitude;
            if (offAim > bestOffAim) continue;
            if (CastAtMap(eye.position, toCocoon.normalized, toCocoon.magnitude, out _)) continue;

            best = cocoon;
            bestOffAim = offAim;
        }

        return best;
    }

    // runs off the synced state instead of a hook, so it can't depend on whether
    // HumanKnockout's GetUp ran before or after it. GetUp turns the controller back on
    void LateUpdate()
    {
        if (isCocooned != appliedCocooned)
        {
            appliedCocooned = isCocooned;
            if (isCocooned) OnCocooned();
            else OnFreed();
        }

        if (!isCocooned) return;

        if (controller != null && controller.enabled) controller.enabled = false;
        transform.position = anchorPosition;
    }

    void OnCocooned()
    {
        transform.SetPositionAndRotation(anchorPosition, anchorRotation);

        if (isLocalPlayer)
        {
            // stop the server draining stamina if they were sprinting when they went down
            NetworkStaminaBar stamina = GetComponent<NetworkStaminaBar>();
            if (stamina != null) stamina.CmdSetSprintingState(false);
            return;
        }

        // your own cocoon isn't spawned on your screen so it can't block your view
        visual = SpawnVisual();

        foreach (Renderer body in bodyRenderers)
        {
            if (body == null || !body.enabled) continue;
            body.enabled = false;
            hiddenRenderers.Add(body);
        }
    }

    void OnFreed()
    {
        if (visual != null) Destroy(visual);

        foreach (Renderer body in hiddenRenderers)
            if (body != null) body.enabled = true;
        hiddenRenderers.Clear();

        if (controller != null) controller.enabled = true;
    }

    GameObject SpawnVisual()
    {
        GameObject spawned;
        if (cocoonModel != null)
        {
            spawned = Instantiate(cocoonModel, anchorPosition, anchorRotation);
        }
        else
        {
            spawned = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.transform.SetPositionAndRotation(Center, anchorRotation);
            spawned.transform.localScale = Vector3.one * CenterHeight;
            spawned.GetComponent<Renderer>().material.color = new Color(0.35f, 0.4f, 0.25f);
        }

        // just a visual, so it can't trap the player when they're freed or block anyone's aim
        foreach (Collider col in spawned.GetComponentsInChildren<Collider>(true)) col.enabled = false;

        // the body inside is hidden, so the cocoon takes over the orange highlight
        AlienScanHighlight.MarkVisuals(spawned);
        return spawned;
    }
}
