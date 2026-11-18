using Mirror;
using UnityEngine;

// put this on the main menu's camera (Offline scene).
// when you host or join, the lobby scene loads in the background while this camera flies down to Lobby View.
// when it lands (and the lobby has finished loading) the lobby scene appears. the lobby scene's camera sits in the
// exact same spot, so the cut is invisible: it looks like one continuous shot.
//
// setup: make an empty object in the Offline scene called LobbyView, give it the SAME position/rotation as the
// camera in the Lobby Screen scene, and drag it into Lobby View below.
[RequireComponent(typeof(Camera))]
public class MenuToLobbyFlight : MonoBehaviour
{
    [Tooltip("where the flight ends: must match the Lobby Screen camera's position + rotation")]
    public Transform lobbyView;
    [Tooltip("the Lobby Screen camera's Field of View, so the zoom matches too")]
    [Range(10f, 120f)] public float lobbyFieldOfView = 60f;

    [Header("flight")]
    public float flightSeconds = 2.5f;
    [Tooltip("how much the path curves (0 = straight line). bigger = more of a swoop")]
    [Range(0f, 1f)] public float swoopArc = 0.35f;
    public AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("UI")]
    [Tooltip("UI to hide when the flight starts. leave empty to hide every menu canvas in this scene")]
    public GameObject[] hideWhenFlying;

    static MenuToLobbyFlight instance;

    Camera cam;
    AsyncOperation heldLoad;
    float flightStart = -1f;
    Vector3 startPosition;
    Quaternion startRotation;
    float startFov;

    void Awake()
    {
        instance = this;
        cam = GetComponent<Camera>();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // LobbyNetworkManager calls this the moment the host starts loading the lobby (before Unity can show it)
    public static void HoldLobbyScene()
    {
        if (instance != null) instance.TryBegin();
    }

    void Update()
    {
        // joining: the lobby load starts when the server's scene message arrives, catch it here
        TryBegin();
        Fly();
    }

    void TryBegin()
    {
        if (flightStart >= 0f || lobbyView == null) return;
        AsyncOperation load = NetworkManager.loadingSceneAsync;
        if (load == null) return;

        // keep the lobby hidden until we've landed
        heldLoad = load;
        heldLoad.allowSceneActivation = false;

        flightStart = Time.unscaledTime;
        startPosition = transform.position;
        startRotation = transform.rotation;
        startFov = cam.fieldOfView;
        HideMenu();
    }

    void Fly()
    {
        if (flightStart < 0f) return;

        float t = Mathf.Clamp01((Time.unscaledTime - flightStart) / Mathf.Max(0.01f, flightSeconds));
        float e = ease.Evaluate(t);
        transform.SetPositionAndRotation(PathPoint(e), Quaternion.Slerp(startRotation, lobbyView.rotation, e));
        cam.fieldOfView = Mathf.Lerp(startFov, lobbyFieldOfView, e);

        // landed: let the lobby scene appear (if it's still loading, we just wait here at the lobby view)
        if (t >= 1f && heldLoad != null) heldLoad.allowSceneActivation = true;
    }

    // curved path: leaves heading the way the menu camera faces, arrives from behind the lobby view
    Vector3 PathPoint(float t)
    {
        Vector3 p0 = flightStart >= 0f ? startPosition : transform.position;
        Quaternion r0 = flightStart >= 0f ? startRotation : transform.rotation;
        Vector3 p3 = lobbyView.position;
        float distance = Vector3.Distance(p0, p3);
        Vector3 p1 = p0 + r0 * Vector3.forward * distance * swoopArc;
        Vector3 p2 = p3 - lobbyView.forward * distance * swoopArc;
        float u = 1f - t;
        return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
    }

    void HideMenu()
    {
        if (hideWhenFlying != null && hideWhenFlying.Length > 0)
        {
            foreach (GameObject go in hideWhenFlying) if (go != null) go.SetActive(false);
            return;
        }
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace) canvas.gameObject.SetActive(false);
    }

#if UNITY_EDITOR
    // draws the flight path in the Scene view
    void OnDrawGizmosSelected()
    {
        if (lobbyView == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.3f);
        Vector3 last = transform.position;
        for (int i = 1; i <= 24; i++)
        {
            Vector3 next = PathPoint(i / 24f);
            Gizmos.DrawLine(last, next);
            last = next;
        }
        Gizmos.matrix = Matrix4x4.TRS(lobbyView.position, lobbyView.rotation, Vector3.one);
        Gizmos.DrawFrustum(Vector3.zero, lobbyFieldOfView, 4f, 0.3f, 16f / 9f);
    }
#endif
}
