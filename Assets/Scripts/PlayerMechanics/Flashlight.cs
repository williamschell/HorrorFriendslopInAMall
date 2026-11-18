using UnityEngine;
using UnityEngine.Rendering;
using Mirror;

// security guard's flashlight. press 1 to toggle.
// - the light is real and synced: every human sees the beam and what it lights up (the alien never does)
// - it points wherever the guard is looking, up/down included (pitch is synced to everyone)
// - the flashlight model is held out in front, upright, with the beam coming out of its tip
public class Flashlight : NetworkBehaviour
{
    [Header("Refrences")]
    [Tooltip("the flashlight model. can be a prefab/model asset (it gets spawned) or an object already in this prefab (it gets moved). " +
             "leave empty for a simple stand-in flashlight")]
    [SerializeField] private GameObject flashlightModel;
    [SerializeField] private Light flashlightSource;
    [Tooltip("the guard's view. leave empty to use the first camera in this prefab")]
    [SerializeField] private Transform viewPoint;

    [Header("Beam")]
    [SerializeField] private Color beamColor = new Color(1f, 0.96f, 0.86f);
    [Tooltip("URP lights fade fast with distance, so this has to be big to light up a room")]
    [SerializeField] private float beamIntensity = 80f;
    [SerializeField] private float beamRange = 40f;
    [SerializeField, Range(1f, 179f)] private float beamAngle = 95f;
    [SerializeField, Range(0f, 179f)] private float beamInnerAngle = 45f;
    [SerializeField] private bool beamShadows = true;

    [Header("Holding")]
    [Tooltip("where the flashlight sits, relative to the guard's eyes (x = right, y = up, z = forward)")]
    [SerializeField] private Vector3 holdPosition = new Vector3(0.28f, -0.28f, 0.45f);
    [Tooltip("extra rotation for the model so it lines up with the beam. tweak this if your model points the wrong way")]
    [SerializeField] private Vector3 modelRotation = Vector3.zero;
    [Tooltip("resizes the model so its longest side is this many meters, whatever scale it was exported at. 0 = use Model Scale instead")]
    [SerializeField] private float fitLength = 0.24f;
    [SerializeField] private float modelScale = 1f;
    [Tooltip("where the light comes out, measured from the front tip of the flashlight")]
    [SerializeField] private Vector3 beamOffset = new Vector3(0f, 0f, 0.02f);

    [SyncVar(hook = nameof(OnToggleStateChanged))]
    private bool isOn = false;

    // where the guard is looking up/down, sent by the owner so everyone's beam points the same way
    [SyncVar] private float aimPitch;

    Transform mount;       // follows the guard's view: position at the eyes, rotation = look direction
    GameObject heldModel;
    float shownPitch;
    float lastSentPitch;
    float nextPitchSend;
    const float PitchSendRate = 15f;

    private void Awake()
    {
        if (flashlightSource == null) TryGetComponent(out flashlightSource);
        if (viewPoint == null)
        {
            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam != null) viewPoint = cam.transform;
        }

        BuildMount();
        UpdateFlashlightState(false);
    }

    void BuildMount()
    {
        mount = new GameObject("FlashlightMount").transform;
        mount.SetParent(transform, false);
        mount.localPosition = viewPoint != null ? transform.InverseTransformPoint(viewPoint.position) : new Vector3(0f, 1.55f, 0.3f);

        // the model, held upright in front of the guard
        Transform hold = new GameObject("FlashlightHold").transform;
        hold.SetParent(mount, false);
        hold.localPosition = holdPosition;

        if (flashlightModel != null)
        {
            bool isAsset = !flashlightModel.scene.IsValid();
            heldModel = isAsset ? Instantiate(flashlightModel) : flashlightModel;
            heldModel.transform.SetParent(hold, false);
            heldModel.transform.localPosition = Vector3.zero;
        }
        else
        {
            heldModel = MakeStandInFlashlight();
            heldModel.transform.SetParent(hold, false);
        }
        heldModel.transform.localRotation = Quaternion.Euler(modelRotation);
        heldModel.transform.localScale = Vector3.one * modelScale;
        Vector3 front = FitModel(hold);
        // no physics on the held model, it shouldn't bump into anything (or the guard)
        foreach (Collider col in heldModel.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
        foreach (Renderer r in heldModel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

        // the light, coming out of the front of the flashlight
        if (flashlightSource != null)
        {
            flashlightSource.transform.SetParent(hold, false);
            flashlightSource.transform.localPosition = front + beamOffset;
            flashlightSource.transform.localRotation = Quaternion.identity;

            flashlightSource.type = LightType.Spot;
            flashlightSource.color = beamColor;
            flashlightSource.intensity = beamIntensity;
            flashlightSource.range = beamRange;
            flashlightSource.spotAngle = beamAngle;
            flashlightSource.innerSpotAngle = Mathf.Min(beamInnerAngle, beamAngle);
            flashlightSource.shadows = beamShadows ? LightShadows.Soft : LightShadows.None;
            flashlightSource.shadowNearPlane = 0.2f;
            flashlightSource.renderMode = LightRenderMode.ForcePixel;
        }
    }

    // sizes the model to fitLength, centers it on the hold point, and returns where its front tip is (in hold space)
    Vector3 FitModel(Transform hold)
    {
        Renderer[] renderers = heldModel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return Vector3.zero;

        Bounds b = HoldSpaceBounds(hold, renderers);
        float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (fitLength > 0f && longest > 0.0001f)
        {
            heldModel.transform.localScale *= fitLength / longest;
            b = HoldSpaceBounds(hold, renderers);
        }

        // center it on the hold point
        heldModel.transform.localPosition -= b.center;
        return new Vector3(0f, 0f, b.extents.z);
    }

    static Bounds HoldSpaceBounds(Transform hold, Renderer[] renderers)
    {
        Bounds result = new Bounds();
        bool first = true;
        foreach (Renderer r in renderers)
        {
            // the 8 corners of each mesh's own box, brought into hold space
            Bounds local = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = hold.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    // simple placeholder: a dark handle with a lighter head, standing in until a real model is assigned
    static GameObject MakeStandInFlashlight()
    {
        GameObject root = new GameObject("StandInFlashlight");

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lie along the beam
        body.transform.localScale = new Vector3(0.04f, 0.09f, 0.04f);
        body.GetComponent<Renderer>().material.color = new Color(0.08f, 0.08f, 0.09f);

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        head.name = "Head";
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 0f, 0.1f);
        head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        head.transform.localScale = new Vector3(0.06f, 0.025f, 0.06f);
        head.GetComponent<Renderer>().material.color = new Color(0.25f, 0.25f, 0.27f);

        return root;
    }

    private void Update()
    {
        if (isLocalPlayer)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                CmdToggleFlashlight();
            }

            // send our look pitch so other players' copies of us aim the beam the same way
            float pitch = CurrentViewPitch();
            if (Time.time >= nextPitchSend && Mathf.Abs(Mathf.DeltaAngle(pitch, lastSentPitch)) > 0.5f)
            {
                nextPitchSend = Time.time + 1f / PitchSendRate;
                lastSentPitch = pitch;
                CmdSetPitch(pitch);
            }
            shownPitch = pitch;
        }
        else
        {
            shownPitch = Mathf.LerpAngle(shownPitch, aimPitch, 1f - Mathf.Exp(-15f * Time.deltaTime));
        }
    }

    private void LateUpdate()
    {
        if (mount == null) return;
        // follow the eyes (so crouching lowers the flashlight too) and the look direction
        if (viewPoint != null) mount.localPosition = transform.InverseTransformPoint(viewPoint.position);
        mount.localRotation = Quaternion.Euler(shownPitch, 0f, 0f);

        // kept in sync every frame so late joiners / missed hooks still see the right state
        if (heldModel != null && heldModel.activeSelf != isOn) heldModel.SetActive(isOn);
        // the alien never sees the flashlight beam (its ultrasound view isn't affected by light)
        if (flashlightSource != null)
            flashlightSource.enabled = isOn && !LocalPlayerIsAlien();
    }

    // the guard's look pitch, measured against the body so it works however the camera is rotated
    float CurrentViewPitch()
    {
        if (viewPoint == null) return 0f;
        Vector3 localForward = transform.InverseTransformDirection(viewPoint.forward);
        return -Mathf.Asin(Mathf.Clamp(localForward.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    static bool LocalPlayerIsAlien()
    {
        NetworkIdentity local = NetworkClient.localPlayer;
        return local != null && local.GetComponent<AlienMovement>() != null;
    }

    [Command]
    private void CmdToggleFlashlight()
    {
        // Server flips state
        isOn = !isOn;
    }

    [Command(channel = Channels.Unreliable)]
    private void CmdSetPitch(float pitch)
    {
        aimPitch = Mathf.Clamp(pitch, -89f, 89f);
    }

    private void OnToggleStateChanged(bool oldState, bool newState)
    {
        UpdateFlashlightState(newState);
    }

    private void UpdateFlashlightState(bool active)
    {
        // the flashlight only appears in his hand while it's on
        if (heldModel != null)
        {
            heldModel.SetActive(active);
        }

        if (flashlightSource != null)
        {
            flashlightSource.enabled = active && !LocalPlayerIsAlien();
        }
    }
}
