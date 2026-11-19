using Mirror;
using UnityEngine;

// quiet 3D footsteps for every character, heard by everyone nearby.
// no networking needed: every client already sees every character move (NetworkTransform), so each client just
// plays a step whenever a character has covered one stride of ground. sprinting = more steps per second.
// added automatically: humans in NetworkGetAround.Awake, the alien in AlienMovement.Awake.
// sound / volume / pitch / stride are on the NetworkManager (Lobby Network Manager > Footsteps)
public class Footsteps : MonoBehaviour
{
    public bool isAlien;

    // moving faster than this along your "up" means jumping/falling, so no steps
    const float AirborneSpeed = 3f;
    // slower than this counts as standing still
    const float MinSpeed = 0.5f;
    // a jump in position this big is a teleport/respawn, not walking
    const float TeleportDistance = 5f;

    AudioSource source;
    HumanKnockout knockout;
    HumanCocoon cocoon;
    Vector3 lastPosition;
    float distanceSinceStep;

    void Start()
    {
        knockout = GetComponent<HumanKnockout>();
        cocoon = GetComponent<HumanCocoon>();
        lastPosition = transform.position;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f; // 3D: comes from the character
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.dopplerLevel = 0f;
    }

    void Update()
    {
        Vector3 position = transform.position;
        Vector3 delta = position - lastPosition;
        lastPosition = position;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // knocked out / carried / cocooned humans don't walk
        bool helpless = (knockout != null && (knockout.isKnockedOut || knockout.carrier != null))
                     || (cocoon != null && cocoon.isCocooned);

        // "up" is the character's own up, so the alien still steps while crawling on walls
        Vector3 up = transform.up;
        float upSpeed = Mathf.Abs(Vector3.Dot(delta, up)) / dt;
        float groundDistance = Vector3.ProjectOnPlane(delta, up).magnitude;

        if (helpless || delta.magnitude > TeleportDistance || upSpeed > AirborneSpeed || groundDistance / dt < MinSpeed)
        {
            // first step comes quickly when you start moving again
            distanceSinceStep = Stride() * 0.6f;
            return;
        }

        distanceSinceStep += groundDistance;
        if (distanceSinceStep >= Stride())
        {
            distanceSinceStep = 0f;
            PlayStep();
        }
    }

    FootstepSettings Settings()
    {
        LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
        return manager != null ? manager.footsteps : null;
    }

    float Stride()
    {
        FootstepSettings s = Settings();
        if (s == null) return 2f;
        return Mathf.Max(0.2f, isAlien ? s.alienStride : s.humanStride);
    }

    void PlayStep()
    {
        FootstepSettings s = Settings();
        if (s == null || s.sound == null || source == null) return;

        float pitch = isAlien ? s.alienPitch : s.humanPitch;
        source.pitch = pitch + Random.Range(-s.pitchVariance, s.pitchVariance);
        source.maxDistance = Mathf.Max(2f, s.hearingDistance);
        source.PlayOneShot(s.sound, isAlien ? s.alienVolume : s.humanVolume);
    }
}

[System.Serializable]
public class FootstepSettings
{
    public AudioClip sound;
    [Tooltip("how far away steps can be heard (meters). fades out linearly up to here")]
    public float hearingDistance = 18f;
    [Tooltip("random pitch +/- this much on every step so they don't all sound the same")]
    [Range(0f, 0.5f)] public float pitchVariance = 0.08f;

    [Header("alien")]
    [Range(0f, 1f)] public float alienVolume = 0.18f;
    [Range(0.1f, 2f)] public float alienPitch = 0.55f;
    [Tooltip("meters between steps")]
    public float alienStride = 3f;

    [Header("humans")]
    [Range(0f, 1f)] public float humanVolume = 0.25f;
    [Range(0.1f, 2f)] public float humanPitch = 1f;
    [Tooltip("meters between steps")]
    public float humanStride = 1.8f;
}
