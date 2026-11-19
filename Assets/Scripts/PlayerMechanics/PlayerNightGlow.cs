using UnityEngine;
using UnityEngine.Rendering;
using Mirror;

// this stuffies all only runs on your own human player
public class PlayerNightGlow : MonoBehaviour
{
    [Header("Self glow (only you see this)")]
    [SerializeField] private Color glowColor = new Color(0.75f, 0.8f, 1f);   // slightly cool, like moonlit eyes adjusting
    [SerializeField, Range(0f, 3f)] private float glowIntensity = 1f;
    [SerializeField, Range(1f, 20f)] private float glowRange = 24f;
    [SerializeField] private Vector3 glowOffset = new Vector3(0f, 0.3f, 0f); // relative to the camera

    [Header("World darkness (only on your screen)")]
    [SerializeField] private bool darkenWorld = true;
    [SerializeField] private Color ambientColor = new Color(0.005f, 0.055f, 0.07f);
    [SerializeField] private bool hideSkybox = true;
    [SerializeField, Range(0f, 1f)] private float reflectionIntensity = 0.05f;

    [Header("Night fog (fades distant things to black)")]
    [SerializeField] private bool useFog = true;
    [SerializeField] private Color fogColor = Color.black;
    [SerializeField, Range(0f, 0.3f)] private float fogDensity = 0.001f;

    private Light glowLight;
    private bool active;

    // original settings so we can put things back when this player goes away
    private AmbientMode savedAmbientMode;
    private Color savedAmbientLight;
    private SphericalHarmonicsL2 savedAmbientProbe;
    private Material savedSkybox;
    private float savedReflectionIntensity;
    private bool savedFog;
    private Color savedFogColor;
    private FogMode savedFogMode;
    private float savedFogDensity;
    private Camera playerCamera;
    private CameraClearFlags savedClearFlags;
    private Color savedBackground;

    private void Start()
    {
        // safety net in case this was added to a prefab by hand
        if (TryGetComponent(out NetworkIdentity identity) && identity.isLocalPlayer)
            Activate();
    }

    public void Activate()
    {
        if (active) return;
        active = true;

        playerCamera = FindPlayerCamera();
        CreateGlow();
        if (darkenWorld) ApplyDarkness();
    }

    private Camera FindPlayerCamera()
    {
        // the human prefabs keep their view camera on a child called "playerView"
        foreach (Camera cam in GetComponentsInChildren<Camera>(true))
        {
            if (cam.name == "playerView") return cam;
        }
        foreach (Camera cam in GetComponentsInChildren<Camera>(true))
        {
            if (cam.targetTexture == null) return cam; // skip render-texture cameras like the polaroid
        }
        return null;
    }

    private void CreateGlow()
    {
        GameObject glowObject = new GameObject("NightGlow (local only)");
        Transform parent = playerCamera != null ? playerCamera.transform : transform;
        glowObject.transform.SetParent(parent, false);
        glowObject.transform.localPosition = playerCamera != null ? glowOffset : new Vector3(0f, 1.6f, 0f) + glowOffset;

        glowLight = glowObject.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = glowColor;
        glowLight.intensity = glowIntensity;
        glowLight.range = glowRange;
        glowLight.shadows = LightShadows.None; // soft ambient glow, no harsh shadows
        glowLight.renderMode = LightRenderMode.ForcePixel; // make sure URP doesn't drop it for other lights
    }

    private void ApplyDarkness()
    {
        savedAmbientMode = RenderSettings.ambientMode;
        savedAmbientLight = RenderSettings.ambientLight;
        savedAmbientProbe = RenderSettings.ambientProbe;
        savedSkybox = RenderSettings.skybox;
        savedReflectionIntensity = RenderSettings.reflectionIntensity;
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;
        SphericalHarmonicsL2 probe = new SphericalHarmonicsL2();
        probe.AddAmbientLight(ambientColor);
        RenderSettings.ambientProbe = probe;
        RenderSettings.reflectionIntensity = reflectionIntensity;

        if (hideSkybox)
        {
            RenderSettings.skybox = null;
            if (playerCamera != null)
            {
                savedClearFlags = playerCamera.clearFlags;
                savedBackground = playerCamera.backgroundColor;
                playerCamera.clearFlags = CameraClearFlags.SolidColor;
                playerCamera.backgroundColor = Color.black;
            }
        }

        if (useFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
        }
    }

    private void OnDestroy()
    {
        if (!active || !darkenWorld) return;

        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientLight = savedAmbientLight;
        RenderSettings.ambientProbe = savedAmbientProbe;
        RenderSettings.skybox = savedSkybox;
        RenderSettings.reflectionIntensity = savedReflectionIntensity;
        RenderSettings.fog = savedFog;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;

        if (hideSkybox && playerCamera != null)
        {
            playerCamera.clearFlags = savedClearFlags;
            playerCamera.backgroundColor = savedBackground;
        }
    }

    // lets you tweak the glow live in play mode from the inspector
    private void OnValidate()
    {
        if (glowLight == null) return;
        glowLight.color = glowColor;
        glowLight.intensity = glowIntensity;
        glowLight.range = glowRange;
        if (playerCamera != null) glowLight.transform.localPosition = glowOffset;
        if (active && darkenWorld)
        {
            RenderSettings.ambientLight = ambientColor;
            SphericalHarmonicsL2 probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambientColor);
            RenderSettings.ambientProbe = probe;
            if (useFog) RenderSettings.fogDensity = fogDensity;
        }
    }
}
