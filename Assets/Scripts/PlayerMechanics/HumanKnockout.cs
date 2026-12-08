using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class HumanKnockout : NetworkBehaviour
{
    public static readonly List<HumanKnockout> All = new List<HumanKnockout>();

    // declared BEFORE isKnockedOut on purpose: Mirror syncs in this order,
    // so these have already arrived when the isKnockedOut hook runs
    [SyncVar] Vector3 launchDirection;
    [SyncVar] double wakeUpTime;
    [SyncVar(hook = nameof(OnCarrierChanged))] public NetworkIdentity carrier; // the alien holding us, or null

    [SyncVar(hook = nameof(OnKnockedOutChanged))]
    public bool isKnockedOut;

    [Header("knocked out like an mf")]
    public Behaviour[] disableWhileKnockedOut;

    [Header("body")]
    [Tooltip("the ragdoll body (has the Rigidbody bones)")]
    public Transform model;
    public Animator animator;
    [Tooltip("other visible bodies to hide while knocked out, e.g. a separate animated body. " +
             "leave empty to find them automatically (any animated skinned body that isn't the ragdoll)")]
    public GameObject[] hideWhileKnockedOut;

    [Header("launch")]
    public float launchForce = 300f;
    public float launchUpForce = 80f;

    [Header("knockout camera (only on your own screen)")]
    [Tooltip("this player's camera")]
    public Transform playerCamera;
    public float cameraDistance = 3f;
    public float cameraHeight = 2f;
    public float cameraSmoothing = 5f;

    public float SecondsLeft => isKnockedOut ? Mathf.Max(0f, (float)(wakeUpTime - NetworkTime.time)) : 0f;
    public Vector3 BodyPosition => HasRagdoll && isKnockedOut ? Hips.position : transform.position;

    CharacterController controller;
    Rigidbody[] bones = new Rigidbody[0];
    Collider[] boneColliders = new Collider[0];
    Vector3[] bonePositions;
    Quaternion[] boneRotations;
    Transform modelParent;
    int modelSiblingIndex;
    Vector3 modelPosition;
    Quaternion modelRotation;
    Vector3 modelScale;
    bool modelWasActive;
    Vector3 cameraPosition;
    Quaternion cameraRotation;
    bool[] wasEnabled;
    Transform carryPoint;
    SkinnedMeshRenderer[] skinnedMeshes = new SkinnedMeshRenderer[0];
    Renderer[] firstPersonBodyRenderers;
    bool[] firstPersonBodyRendererStates;
    HumanCocoon cocoon;

    public bool IsCocooned => cocoon != null && cocoon.isCocooned;
    // knocked out or cocooned: can't attack back, record, or free anyone
    public bool IsIncapacitated => isKnockedOut || IsCocooned;
    bool HasRagdoll => bones.Length > 0;


    Rigidbody Hips => bones[0];

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        cocoon = GetComponent<HumanCocoon>();
        CacheFirstPersonBodyRenderers();

        if (playerCamera != null)
        {
            cameraPosition = playerCamera.localPosition;
            cameraRotation = playerCamera.localRotation;
        }

        if (model == null) return;

        modelParent = model.parent;
        modelSiblingIndex = model.GetSiblingIndex();
        modelPosition = model.localPosition;
        modelRotation = model.localRotation;
        modelScale = model.localScale;

        bones = model.GetComponentsInChildren<Rigidbody>(true);
        if (HasRagdoll)
        {
            boneColliders = model.GetComponentsInChildren<Collider>(true);
            skinnedMeshes = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }
        bonePositions = new Vector3[bones.Length];
        boneRotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            bonePositions[i] = bones[i].transform.localPosition;
            boneRotations[i] = bones[i].transform.localRotation;
        }

        if (hideWhileKnockedOut == null || hideWhileKnockedOut.Length == 0) hideWhileKnockedOut = FindOtherBodies();

        SetRagdoll(false);
    }

    void CacheFirstPersonBodyRenderers()
    {
        List<Renderer> renderers = new List<Renderer>();
        foreach (Renderer bodyRenderer in GetComponentsInChildren<Renderer>(true))
        {
            if (playerCamera != null && bodyRenderer.transform.IsChildOf(playerCamera)) continue;
            renderers.Add(bodyRenderer);
        }

        firstPersonBodyRenderers = renderers.ToArray();
        firstPersonBodyRendererStates = new bool[firstPersonBodyRenderers.Length];
        for (int i = 0; i < firstPersonBodyRenderers.Length; i++)
            firstPersonBodyRendererStates[i] = firstPersonBodyRenderers[i].enabled;
    }

    void SetFirstPersonBodyVisible(bool visible)
    {
        if (firstPersonBodyRenderers == null) return;

        for (int i = 0; i < firstPersonBodyRenderers.Length; i++)
        {
            Renderer bodyRenderer = firstPersonBodyRenderers[i];
            if (bodyRenderer != null)
                bodyRenderer.enabled = visible && firstPersonBodyRendererStates[i];
        }
    }

    // some characters (the Investigator) have a separate animated body next to the ragdoll body.
    // that one has to be hidden while the ragdoll is showing, or other players see it standing there instead
    GameObject[] FindOtherBodies()
    {
        List<GameObject> found = new List<GameObject>();
        foreach (Animator anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim.transform.IsChildOf(model)) continue;                              // part of the ragdoll body
            if (model.IsChildOf(anim.transform)) continue;                              // sits above it (e.g. on the player root)
            if (anim.GetComponentInChildren<SkinnedMeshRenderer>(true) == null) continue; // UI / effect animators
            found.Add(anim.gameObject);
        }
        return found.ToArray();
    }

    void OnDestroy()
    {
        if (model != null && model.parent != modelParent) Destroy(model.gameObject);
    }

    public override void OnStartServer() { All.Add(this); }

    public override void OnStartLocalPlayer()
    {
        SetFirstPersonBodyVisible(false);
    }

    public override void OnStopLocalPlayer()
    {
        SetFirstPersonBodyVisible(true);
    }

    public override void OnStopServer()
    {
        All.Remove(this);

        // if the last free human leaves, everyone left might be cocooned
        GameplayManager gm = GameplayManager.Instance;
        if (gm != null && gm.isServer) gm.RefreshStandingHumans();
    }

    [Server]
    public void KnockOut(float seconds, Vector3 hitDirection)
    {
        if (isKnockedOut || IsCocooned) return;

        hitDirection.y = 0f;
        launchDirection = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : -transform.forward;
        wakeUpTime = NetworkTime.time + seconds;
        isKnockedOut = true;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null) gm.RefreshStandingHumans();
    }

    [Server]
    public void PickUp(NetworkIdentity alien)
    {
        if (!isKnockedOut || carrier != null) return;
        carrier = alien;
    }

    [Server]
    public void Drop()
    {
        carrier = null;
    }

    void Update()
    {
        if (isServer && isKnockedOut && NetworkTime.time >= wakeUpTime) EndKnockout();
    }

    [Server]
    public void EndKnockout()
    {
        carrier = null;
        isKnockedOut = false;

        GameplayManager gm = GameplayManager.Instance;
        if (gm != null) gm.RefreshStandingHumans();
    }

    void FixedUpdate()
    {
        if (carryPoint == null || !isKnockedOut) return;

        if (HasRagdoll)
        {
            Hips.MovePosition(carryPoint.position);
            Hips.MoveRotation(carryPoint.rotation);
        }
        else
        {
            transform.SetPositionAndRotation(carryPoint.position, carryPoint.rotation);
        }
    }

    void OnCarrierChanged(NetworkIdentity oldCarrier, NetworkIdentity newCarrier)
    {
        AlienCarry alien = newCarrier != null ? newCarrier.GetComponent<AlienCarry>() : null;
        carryPoint = alien != null ? alien.carryPoint : null;

        if (!HasRagdoll || !isKnockedOut) return;

        bool held = carryPoint != null;
        SetBoneKinematic(Hips, held);
        foreach (Collider col in boneColliders) col.enabled = !held;
    }

    void LateUpdate()
    {
        if (!isLocalPlayer || !isKnockedOut || !HasRagdoll) return;

        Vector3 cameraFrom = playerCamera != null ? playerCamera.position : Vector3.zero;
        FollowBody();
        UpdateKnockoutCamera(cameraFrom);
    }

    void FollowBody()
    {
        Vector3 hips = Hips.position;
        if (CastIgnoringSelf(hips + Vector3.up * 0.5f, Vector3.down, 20f, out RaycastHit ground))
            transform.position = ground.point;
        else
            transform.position = hips;
    }

    void UpdateKnockoutCamera(Vector3 from)
    {
        if (playerCamera == null) return;

        Vector3 focus = Hips.position;
        Vector3 wanted = focus - launchDirection * cameraDistance + Vector3.up * cameraHeight;

        Vector3 toWanted = wanted - focus;
        if (CastIgnoringSelf(focus, toWanted.normalized, toWanted.magnitude, out RaycastHit wall))
            wanted = wall.point + wall.normal * 0.2f;

        playerCamera.position = Vector3.Lerp(from, wanted, cameraSmoothing * Time.deltaTime);

        Vector3 look = focus - playerCamera.position;
        if (look.sqrMagnitude > 0.01f) playerCamera.rotation = Quaternion.LookRotation(look);
    }

    bool CastIgnoringSelf(Vector3 from, Vector3 direction, float distance, out RaycastHit closest)
    {
        closest = default;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(model) || hit.transform.IsChildOf(transform)) continue;
            if (!found || hit.distance < closest.distance)
            {
                closest = hit;
                found = true;
            }
        }
        return found;
    }

    void OnKnockedOutChanged(bool wasKnockedOut, bool nowKnockedOut)
    {
        if (nowKnockedOut) GoLimp();
        else GetUp();
    }

    void GoLimp()
    {
        if (isLocalPlayer) SetFirstPersonBodyVisible(true);

        wasEnabled = new bool[disableWhileKnockedOut.Length];
        for (int i = 0; i < disableWhileKnockedOut.Length; i++)
        {
            Behaviour script = disableWhileKnockedOut[i];
            if (script == null) continue;
            wasEnabled[i] = script.enabled;
            script.enabled = false;
        }

        if (controller != null) controller.enabled = false;
        if (animator != null) animator.enabled = false;

        // if ragdoll available, ragdoll and FLY
        if (HasRagdoll)
        {
            // the ragdoll body has to be live on EVERY machine, not just ours: other players need to see it,
            // and its bones are what the alien's grab aims at (and an inactive ragdoll doesn't simulate at all)
            modelWasActive = model.gameObject.activeSelf;
            model.gameObject.SetActive(true);
            SetOtherBodiesHidden(true);

            model.SetParent(null, true);

            SetRagdoll(true);

            Vector3 boooooyahhhh = launchDirection * launchForce + Vector3.up * launchUpForce;
            // spread the launch over every bone by mass. shoving only the hips starts them
            // around 100 m/s, fast enough to go straight through the floor
            float totalMass = 0f;
            foreach (Rigidbody bone in bones) totalMass += bone.mass;
            foreach (Rigidbody bone in bones) bone.AddForce(boooooyahhhh * (bone.mass / totalMass), ForceMode.Impulse);
        }
        // no ragdoll? rotate.... (lame)
        else if (model != null) model.RotateAround(transform.position, transform.right, -90f);

        if (isLocalPlayer) Debug.Log("you got knocked out mf");
    }

    void GetUp()
    {
        if (HasRagdoll)
        {
            if (isLocalPlayer) FollowBody();

            SetRagdoll(false);

            model.SetParent(modelParent, false);
            model.SetSiblingIndex(modelSiblingIndex);
            model.localScale = modelScale;
            model.gameObject.SetActive(modelWasActive);
            SetOtherBodiesHidden(false);

            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].transform.localPosition = bonePositions[i];
                bones[i].transform.localRotation = boneRotations[i];
            }
        }

        if (model != null)
        {
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
        }

        if (isLocalPlayer && playerCamera != null)
        {
            playerCamera.localPosition = cameraPosition;
            playerCamera.localRotation = cameraRotation;
        }

        if (animator != null) animator.enabled = true;
        if (controller != null) controller.enabled = true;

        if (wasEnabled != null)
            for (int i = 0; i < disableWhileKnockedOut.Length; i++)
                if (disableWhileKnockedOut[i] != null) disableWhileKnockedOut[i].enabled = wasEnabled[i];

        if (isLocalPlayer) SetFirstPersonBodyVisible(false);

        if (isLocalPlayer) Debug.Log("get up mf");
    }

    bool[] otherBodiesWereActive;

    void SetOtherBodiesHidden(bool hidden)
    {
        if (hideWhileKnockedOut == null) return;
        if (hidden)
        {
            otherBodiesWereActive = new bool[hideWhileKnockedOut.Length];
            for (int i = 0; i < hideWhileKnockedOut.Length; i++)
            {
                if (hideWhileKnockedOut[i] == null) continue;
                otherBodiesWereActive[i] = hideWhileKnockedOut[i].activeSelf;
                hideWhileKnockedOut[i].SetActive(false);
            }
        }
        else if (otherBodiesWereActive != null)
        {
            for (int i = 0; i < hideWhileKnockedOut.Length; i++)
                if (hideWhileKnockedOut[i] != null) hideWhileKnockedOut[i].SetActive(otherBodiesWereActive[i]);
        }
    }

    void SetRagdoll(bool limp)
    {
        // the mesh's bounds don't follow a flying ragdoll, so the camera culls it while it's still on screen
        foreach (SkinnedMeshRenderer mesh in skinnedMeshes) mesh.updateWhenOffscreen = limp;

        foreach (Rigidbody bone in bones) SetBoneKinematic(bone, !limp);
        foreach (Collider col in boneColliders) col.enabled = limp;
    }

    static void SetBoneKinematic(Rigidbody bone, bool kinematic)
    {
        // kinematic bodies can't use Continuous, so the order matters here
        if (kinematic) bone.collisionDetectionMode = CollisionDetectionMode.Discrete;
        bone.isKinematic = kinematic;
        if (!kinematic) bone.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }
}