using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// server -> each client right before the game scene loads: "this is who you are"
public struct RoleIntroMessage : NetworkMessage
{
    public int character;
    public float seconds;
}

// the text for one character's intro. edit these on the LobbyNetworkManager under "role intro"
[System.Serializable]
public class RoleIntroEntry
{
    public string roleTitle = "Role";
    [Tooltip("optional: font for this character's name (drag in any .ttf/.otf). leave empty for the default font")]
    public Font nameFont;
    [Tooltip("small line above the title, like HUMAN or ALIEN")]
    public string teamLabel = "Human";
    public Color accentColor = Color.white;
    [TextArea(3, 10)] public string objective;
    [TextArea(3, 10)] public string lore;
    [Tooltip("optional: show this model instead of the character's player prefab (e.g. a posed FBX)")]
    public GameObject previewModelOverride;
}

// the Among Us / Deadlock style "this is you" screen between the lobby and gameplay.
// built entirely in code and kept alive across the scene load (DontDestroyOnLoad).
//
// the whole screen is a little 3D "stage" far away from the map:
//   camera  ->  character  ->  backdrop (Resources/RoleIntroBackdrop material, your background image)
// a spotlight sits right next to the camera like a projector, so the character throws a shadow onto the backdrop.
// text goes on top: role + objective (top left), lore (bottom left).
// it closes itself once your game player has spawned (the server holds the spawn until the intro is over).
public class RoleIntroScreen : MonoBehaviour
{
    // ---- stage tuning ----
    // where the character stands on screen (0..1, 0 = left/bottom). 0.76 is the middle of the red area
    const float ModelScreenX = 0.76f;
    const float ModelScreenY = 0.47f;
    // how much of the screen height the character fills
    const float ModelScreenFill = 0.8f;
    // how far behind the character the backdrop is (1.4 = 40% further than the character). bigger = shadow drifts further
    const float BackdropDepth = 1.4f;
    // projector position next to the camera, as a fraction of the character's distance. (-x = left, +y = up)
    // the shadow falls the opposite way: down and to the right
    static readonly Vector2 ProjectorOffset = new Vector2(-0.22f, 0.14f);
    const float ProjectorBrightness = 0.9f;
    const float CameraFov = 30f;

    // ---- shadow + static (noir look) ----
    // how much the backdrop still shows inside the shadow. 0 = pitch black shadow
    const float ShadowLift = 0f;
    // the shadow is "redrawn" this many times a second, so it steps instead of moving smoothly
    const float ShadowFps = 8f;
    // how much the shadow wobbles each redraw (projector shake as a fraction of distance, and silhouette twist in degrees)
    const float ShadowJitter = 0.02f;
    const float ShadowTwist = 1.5f;
    // film grain / static on the backdrop
    const int StaticFrameCount = 4;
    const float StaticFps = 12f;
    const float StaticGrain = 0.22f;   // how much the grain darkens/brightens the image
    const float StaticSpeckle = 0.03f; // faint grain even on the pure black parts

    // ---- mouse look ----
    // 180 = facing the camera. mouse on the left/right edge turns them this many degrees that way
    const float BaseYaw = 180f;
    const float MouseYawRange = 14f;
    const float MouseYawSmoothing = 5f;

    // empty layer used only for the stage so the stage camera sees nothing else
    const int PreviewLayer = 31;
    // the stage lives far away from the map
    static readonly Vector3 StageOrigin = new Vector3(0f, -5000f, 0f);
    const string BackdropMaterialPath = "RoleIntroBackdrop";

    const float FadeInTime = 0.6f;
    const float FadeOutTime = 0.6f;
    const float SlideInTime = 0.9f;
    // if something goes wrong and we never spawn, don't trap the player behind the screen forever
    const float GiveUpAfterExtra = 30f;

    static RoleIntroScreen current;
    public static bool IsShowing => current != null;

    readonly Color backgroundColor = new Color(0.02f, 0.02f, 0.025f, 1f);

    CanvasGroup group;
    RectTransform textColumn;
    RectTransform topBlock;
    RectTransform bottomBlock;
    float loreY;

    // ---- text layout (in 1920x1080 reference pixels) ----
    const float TextLeft = 90f;
    const float TextTop = 55f;     // gap above the column
    const float TextBottom = 60f;  // the column never goes below this; it shrinks to fit instead
    const float TextWidth = 820f;
    const float BlockGap = 48f;    // space between the objective and the lore
    const float TitleSize = 100f;
    TextMeshProUGUI statusText;
    RawImage stageImage;
    RenderTexture stageTexture;
    Camera stageCamera;
    Transform modelPivot;
    // invisible copy of the model that only casts the shadow, updated at ShadowFps
    Transform shadowPivot;
    Transform backdrop;
    Material backdropMaterial;
    Texture2D[] staticFrames;
    int staticIndex;
    Light projector;
    Vector3 projectorBasePos;
    Vector3 projectorAim;
    float modelDistance = 5f;
    GameObject stage;
    float backdropAspect = 16f / 9f;

    NetworkIdentity lobbyPlayerAtStart;
    float shownAt;
    float minSeconds;
    float closingStartedAt = -1f;
    int framesUntilFraming = 2;
    float currentYaw = BaseYaw;
    float nextShadowStep;
    float nextStaticStep;

    public static void Show(RoleIntroEntry entry, GameObject modelSource, float seconds)
    {
        if (current != null) Destroy(current.gameObject);

        GameObject root = new GameObject("RoleIntroScreen");
        DontDestroyOnLoad(root);
        current = root.AddComponent<RoleIntroScreen>();
        current.Build(entry, modelSource, seconds);
    }

    void Build(RoleIntroEntry entry, GameObject modelSource, float seconds)
    {
        minSeconds = seconds;
        shownAt = Time.unscaledTime;
        // this is still the lobby player right now; we wait for a *different* local player (the game one)
        lobbyPlayerAtStart = NetworkClient.localPlayer;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;

        // solid fallback under everything
        Image bg = NewImage("Background", transform, backgroundColor);
        Stretch(bg.rectTransform, Vector2.zero, Vector2.one);

        // the 3D stage (backdrop + character + projector shadow), full screen
        stageImage = new GameObject("Stage", typeof(RectTransform)).AddComponent<RawImage>();
        stageImage.transform.SetParent(transform, false);
        stageImage.raycastTarget = false;
        Stretch(stageImage.rectTransform, Vector2.zero, Vector2.one);
        BuildStage(entry, modelSource);

        // ---- left column: role + objective, then lore right under it ----
        textColumn = new GameObject("TextColumn", typeof(RectTransform)).GetComponent<RectTransform>();
        textColumn.SetParent(transform, false);
        textColumn.anchorMin = textColumn.anchorMax = textColumn.pivot = new Vector2(0f, 1f);
        textColumn.anchoredPosition = new Vector2(TextLeft, -TextTop);
        textColumn.sizeDelta = new Vector2(TextWidth, 0f);

        topBlock = NewBlock("RoleBlock", textColumn, TextWidth);
        NewText(topBlock, entry.teamLabel.ToUpperInvariant(), 30f, entry.accentColor, FontStyles.Bold).characterSpacing = 12f;

        // character name: one line, in the character's own font if one is set, shrunk if it's too wide
        TextMeshProUGUI title = NewText(topBlock, entry.roleTitle.ToUpperInvariant(), TitleSize, Color.white, FontStyles.Bold);
        TMP_FontAsset nameFont = GetTmpFont(entry.nameFont);
        if (nameFont != null)
        {
            title.font = nameFont;
            title.fontStyle = FontStyles.Normal; // custom fonts usually look best as designed
        }
        title.textWrappingMode = TextWrappingModes.NoWrap;
        float titleWidth = title.GetPreferredValues(title.text).x;
        if (titleWidth > TextWidth) title.fontSize = TitleSize * TextWidth / titleWidth;

        NewText(topBlock, "YOUR OBJECTIVE", 24f, new Color(1f, 1f, 1f, 0.55f), FontStyles.Bold).characterSpacing = 8f;
        NewText(topBlock, entry.objective, 30f, new Color(0.9f, 0.9f, 0.9f), FontStyles.Normal).lineSpacing = 8f;

        bottomBlock = NewBlock("LoreBlock", textColumn, TextWidth);
        NewText(bottomBlock, "WHY YOU'RE HERE", 22f, WithAlpha(entry.accentColor, 0.85f), FontStyles.Bold).characterSpacing = 8f;
        NewText(bottomBlock, entry.lore, 26f, new Color(0.72f, 0.72f, 0.75f), FontStyles.Italic).lineSpacing = 6f;

        FitTextColumn();

        // ---- bottom right: countdown ----
        statusText = NewText(transform, "", 26f, new Color(1f, 1f, 1f, 0.6f), FontStyles.Bold);
        statusText.alignment = TextAlignmentOptions.BottomRight;
        statusText.characterSpacing = 6f;
        RectTransform statusRect = statusText.rectTransform;
        statusRect.anchorMin = statusRect.anchorMax = statusRect.pivot = new Vector2(1f, 0f);
        statusRect.anchoredPosition = new Vector2(-80f, 60f);
        statusRect.sizeDelta = new Vector2(700f, 50f);
    }

    void Update()
    {
        float elapsed = Time.unscaledTime - shownAt;

        if (closingStartedAt < 0f)
        {
            group.alpha = Mathf.Clamp01(elapsed / FadeInTime);

            float left = minSeconds - elapsed;
            statusText.text = left > 0.5f ? $"STARTING IN {Mathf.CeilToInt(left)}" : "WAITING FOR OTHER PLAYERS...";

            NetworkIdentity local = NetworkClient.localPlayer;
            bool spawnedInGame = local != null && local != lobbyPlayerAtStart;
            bool gaveUp = !NetworkClient.active || elapsed > minSeconds + GiveUpAfterExtra;
            if ((spawnedInGame && elapsed > 1.5f) || gaveUp) closingStartedAt = Time.unscaledTime;
        }
        else
        {
            float t = (Time.unscaledTime - closingStartedAt) / FadeOutTime;
            group.alpha = 1f - Mathf.Clamp01(t);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
        }

        // text slides in from the left
        float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / SlideInTime), 3f);
        topBlock.anchoredPosition = new Vector2(-50f * (1f - slide), 0f);
        float loreSlide = 1f - Mathf.Pow(1f - Mathf.Clamp01((elapsed - 0.35f) / SlideInTime), 3f);
        bottomBlock.anchoredPosition = new Vector2(-50f * (1f - loreSlide), loreY);

        UpdateModelTurn();
        UpdateShadowAndStatic();
    }

    // turns the character a little toward whichever side of the screen the mouse is on
    void UpdateModelTurn()
    {
        if (modelPivot == null) return;

        float mouseX = 0.5f;
        if (UnityEngine.InputSystem.Mouse.current != null)
            mouseX = UnityEngine.InputSystem.Mouse.current.position.ReadValue().x / Mathf.Max(1f, Screen.width);
        mouseX = Mathf.Clamp01(mouseX);

        // above 180 turns them toward screen-left, below toward screen-right
        float targetYaw = BaseYaw + (0.5f - mouseX) * 2f * MouseYawRange;
        float blend = 1f - Mathf.Exp(-MouseYawSmoothing * Time.unscaledDeltaTime);
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, blend);
        modelPivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
    }

    // the shadow and the grain only change every few frames, like hand-drawn animation
    void UpdateShadowAndStatic()
    {
        float now = Time.unscaledTime;

        if (shadowPivot != null && projector != null && now >= nextShadowStep)
        {
            nextShadowStep = now + 1f / ShadowFps;

            // the shadow catches up to the model's pose, with a little wobble
            shadowPivot.localRotation = Quaternion.Euler(0f, currentYaw + Random.Range(-ShadowTwist, ShadowTwist), 0f);
            Vector2 shake = Random.insideUnitCircle * ShadowJitter * modelDistance;
            Vector3 pos = projectorBasePos + new Vector3(shake.x, shake.y, 0f);
            projector.transform.localPosition = pos;
            projector.transform.localRotation = Quaternion.LookRotation(projectorAim - pos);
        }

        if (staticFrames != null && backdropMaterial != null && now >= nextStaticStep)
        {
            nextStaticStep = now + 1f / StaticFps;

            staticIndex = (staticIndex + Random.Range(1, staticFrames.Length)) % staticFrames.Length;
            backdropMaterial.SetTexture("_BaseMap", staticFrames[staticIndex]);
            backdropMaterial.SetTexture("_EmissionMap", staticFrames[staticIndex]);
        }
    }

    void LateUpdate()
    {
        // skinned mesh bounds are only right after the model has been updated once, so lay out the stage a couple frames in
        if (framesUntilFraming > 0 && --framesUntilFraming == 0)
        {
            LayoutStage();
            FitTextColumn(); // again, now that fonts and the canvas size are definitely settled
        }
    }

    // stacks the lore under the objective and shrinks the whole column if it's too tall for the screen
    void FitTextColumn()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(topBlock);
        LayoutRebuilder.ForceRebuildLayoutImmediate(bottomBlock);

        float topHeight = LayoutUtility.GetPreferredHeight(topBlock);
        float loreHeight = LayoutUtility.GetPreferredHeight(bottomBlock);
        loreY = -(topHeight + BlockGap);
        bottomBlock.anchoredPosition = new Vector2(bottomBlock.anchoredPosition.x, loreY);

        float canvasHeight = ((RectTransform)transform).rect.height;
        if (canvasHeight <= 1f) canvasHeight = 1080f;
        float available = canvasHeight - TextTop - TextBottom;
        float total = topHeight + BlockGap + loreHeight;
        float scale = total > available ? available / total : 1f;
        textColumn.localScale = new Vector3(scale, scale, 1f);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (stage != null) Destroy(stage);
        if (backdropMaterial != null) Destroy(backdropMaterial);
        if (staticFrames != null)
            foreach (Texture2D frame in staticFrames) Destroy(frame);
        if (stageTexture != null)
        {
            stageTexture.Release();
            Destroy(stageTexture);
        }
    }

    // ---------------- 3D stage ----------------

    void BuildStage(RoleIntroEntry entry, GameObject modelSource)
    {
        // its own root (not under the canvas, which would scale it), cleaned up in OnDestroy
        stage = new GameObject("RoleIntroStage");
        DontDestroyOnLoad(stage);
        stage.transform.position = StageOrigin;

        stageTexture = new RenderTexture(Mathf.Max(256, Screen.width), Mathf.Max(256, Screen.height), 24) { antiAliasing = 4 };
        stageTexture.Create();
        stageImage.texture = stageTexture;

        // camera at the stage origin looking down +Z
        stageCamera = new GameObject("StageCamera").AddComponent<Camera>();
        stageCamera.transform.SetParent(stage.transform, false);
        stageCamera.cullingMask = 1 << PreviewLayer;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = backgroundColor;
        stageCamera.fieldOfView = CameraFov;
        stageCamera.nearClipPlane = 0.05f;
        stageCamera.farClipPlane = 200f;
        stageCamera.targetTexture = stageTexture;

        // the backdrop: a quad with your background image on it
        Material backdropAsset = Resources.Load<Material>(BackdropMaterialPath);
        if (backdropAsset != null)
        {
            // our own copy so the asset in the project never gets changed
            backdropMaterial = new Material(backdropAsset);
            backdropMaterial.EnableKeyword("_EMISSION");
            backdropMaterial.SetColor("_EmissionColor", new Color(ShadowLift, ShadowLift, ShadowLift, 1f));
            // no sky reflections or shine on the backdrop, so where the projector doesn't reach it's truly black
            backdropMaterial.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            backdropMaterial.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            backdropMaterial.SetFloat("_EnvironmentReflections", 0f);
            backdropMaterial.SetFloat("_SpecularHighlights", 0f);

            Texture image = backdropAsset.mainTexture;
            if (image != null)
            {
                staticFrames = MakeStaticFrames(image, StaticFrameCount);
                backdropMaterial.SetTexture("_BaseMap", staticFrames[0]);
                backdropMaterial.SetTexture("_EmissionMap", staticFrames[0]);
            }

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "Backdrop";
            quad.layer = PreviewLayer;
            quad.transform.SetParent(stage.transform, false);
            MeshRenderer quadRenderer = quad.GetComponent<MeshRenderer>();
            quadRenderer.sharedMaterial = backdropMaterial;
            quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            quadRenderer.receiveShadows = true;
            // feed the backdrop zero ambient light (instead of the scene's sky/ambient), so the shadow is pure black
            quadRenderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            MaterialPropertyBlock noAmbient = new MaterialPropertyBlock();
            noAmbient.CopySHCoefficientArraysFrom(new[] { new SphericalHarmonicsL2() });
            quadRenderer.SetPropertyBlock(noAmbient);
            quadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            backdrop = quad.transform;

            if (image != null && image.height > 0) backdropAspect = (float)image.width / image.height;
        }
        else
        {
            Debug.LogWarning($"RoleIntroScreen: no Resources/{BackdropMaterialPath} material, using a plain background");
        }

        // the character
        modelPivot = new GameObject("ModelPivot").transform;
        modelPivot.SetParent(stage.transform, false);
        modelPivot.gameObject.layer = PreviewLayer;
        modelPivot.localRotation = Quaternion.Euler(0f, BaseYaw, 0f);
        if (modelSource != null) CopyVisuals(modelSource.transform, modelPivot, ShadowCastingMode.Off);

        // a second, invisible copy that only casts the shadow. it lags behind in steps (see UpdateShadowAndStatic)
        shadowPivot = new GameObject("ShadowPivot").transform;
        shadowPivot.SetParent(stage.transform, false);
        shadowPivot.gameObject.layer = PreviewLayer;
        shadowPivot.localRotation = modelPivot.localRotation;
        if (modelSource != null) CopyVisuals(modelSource.transform, shadowPivot, ShadowCastingMode.ShadowsOnly);

        // the projector: a spotlight right next to the camera that casts the character's shadow on the backdrop
        projector = new GameObject("Projector").AddComponent<Light>();
        projector.transform.SetParent(stage.transform, false);
        projector.type = LightType.Spot;
        projector.color = new Color(1f, 0.95f, 0.88f);
        projector.shadows = LightShadows.Soft;
        projector.shadowStrength = 1f;
        projector.shadowNearPlane = 0.1f;
        projector.renderMode = LightRenderMode.ForcePixel;
        projector.cullingMask = 1 << PreviewLayer;
        UniversalAdditionalLightData projectorData = projector.GetUniversalAdditionalLightData();
        if (projectorData != null)
            projectorData.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;

        // colored rim light from behind so the character pops off the backdrop. it hits the back of the backdrop, so it doesn't wash it out
        Light rim = new GameObject("RimLight").AddComponent<Light>();
        rim.transform.SetParent(stage.transform, false);
        rim.transform.localRotation = Quaternion.Euler(25f, 155f, 0f);
        rim.type = LightType.Directional;
        rim.color = entry.accentColor;
        rim.intensity = 1.4f;
        rim.shadows = LightShadows.None;
        rim.cullingMask = 1 << PreviewLayer;

        LayoutStage();
    }

    // places character, backdrop and projector based on the character's size and the screen shape
    void LayoutStage()
    {
        if (stageCamera == null) return;

        float tanHalf = Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad);
        float aspect = Mathf.Max(stageCamera.aspect, 0.01f);

        // measure the character (facing the camera, no sway) relative to its pivot
        Bounds local = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(0.8f, 2f, 0.8f)); // stand-in if there's no model
        Renderer[] renderers = modelPivot.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Quaternion savedRotation = modelPivot.localRotation;
            Vector3 savedPosition = modelPivot.localPosition;
            modelPivot.localRotation = Quaternion.Euler(0f, BaseYaw, 0f);
            modelPivot.localPosition = Vector3.zero;

            Bounds world = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) world.Encapsulate(renderers[i].bounds);
            local = new Bounds(world.center - stage.transform.position, world.size);

            modelPivot.localRotation = savedRotation;
            modelPivot.localPosition = savedPosition;
        }

        // distance where the character fills the right amount of screen height
        modelDistance = local.extents.y / (ModelScreenFill * tanHalf) + local.extents.z;

        // slide them over to the red area
        Vector3 target = new Vector3(
            (ModelScreenX * 2f - 1f) * tanHalf * aspect * modelDistance,
            (ModelScreenY * 2f - 1f) * tanHalf * modelDistance,
            modelDistance);
        modelPivot.localPosition = target - local.center;
        shadowPivot.localPosition = modelPivot.localPosition;

        // backdrop behind the character, big enough to fill the screen without stretching the image
        float backdropDistance = modelDistance * BackdropDepth;
        float viewHeight = 2f * backdropDistance * tanHalf;
        float viewWidth = viewHeight * aspect;
        float quadWidth = Mathf.Max(viewWidth, viewHeight * backdropAspect);
        float quadHeight = quadWidth / backdropAspect;
        if (backdrop != null)
        {
            backdrop.localPosition = new Vector3(0f, 0f, backdropDistance);
            backdrop.localRotation = Quaternion.identity;
            backdrop.localScale = new Vector3(quadWidth, quadHeight, 1f);
        }

        // projector just beside the camera, aimed at the middle of the backdrop, wide enough to cover all of it
        Vector3 projectorPos = new Vector3(ProjectorOffset.x * modelDistance, ProjectorOffset.y * modelDistance, 0f);
        Vector3 aimPoint = new Vector3(0f, 0f, backdropDistance);
        projectorBasePos = projectorPos;
        projectorAim = aimPoint;
        projector.transform.localPosition = projectorPos;
        projector.transform.localRotation = Quaternion.LookRotation(aimPoint - projectorPos);

        float widest = 0f;
        Vector3 aimDir = (aimPoint - projectorPos).normalized;
        for (int cx = -1; cx <= 1; cx += 2)
        for (int cy = -1; cy <= 1; cy += 2)
        {
            Vector3 corner = new Vector3(cx * viewWidth * 0.5f, cy * viewHeight * 0.5f, backdropDistance);
            widest = Mathf.Max(widest, Vector3.Angle(aimDir, corner - projectorPos));
        }
        projector.spotAngle = Mathf.Min(170f, widest * 2f + 6f);
        projector.innerSpotAngle = projector.spotAngle * 0.7f;
        projector.range = backdropDistance * 3f;
        // URP lights fade with distance squared, so scale so the backdrop always gets the same brightness
        projector.intensity = ProjectorBrightness * backdropDistance * backdropDistance;

        stageCamera.farClipPlane = backdropDistance * 2f;
    }

    // copies only what you can see (meshes, skinned meshes, animator) from a character prefab.
    // no scripts, no NetworkIdentity, no cameras or UI, so nothing runs and Mirror never notices it
    static void CopyVisuals(Transform source, Transform parent, ShadowCastingMode shadowMode)
    {
        Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
        List<(SkinnedMeshRenderer from, SkinnedMeshRenderer to)> skinned = new List<(SkinnedMeshRenderer, SkinnedMeshRenderer)>();

        CopyNode(source, parent, map, skinned, true, shadowMode);

        foreach ((SkinnedMeshRenderer from, SkinnedMeshRenderer to) in skinned)
        {
            Transform[] bones = from.bones;
            Transform[] newBones = new Transform[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                newBones[i] = bones[i] != null && map.TryGetValue(bones[i], out Transform b) ? b : null;
            to.bones = newBones;
            if (from.rootBone != null && map.TryGetValue(from.rootBone, out Transform root)) to.rootBone = root;
        }
    }

    static void CopyNode(Transform src, Transform parent, Dictionary<Transform, Transform> map,
        List<(SkinnedMeshRenderer, SkinnedMeshRenderer)> skinned, bool isRoot, ShadowCastingMode shadowMode)
    {
        if (!isRoot && !src.gameObject.activeSelf) return;
        // first-person cameras (and the held items under them), screen UI: not part of the body
        if (src.GetComponent<Camera>() != null || src.GetComponent<Canvas>() != null) return;

        GameObject copy = new GameObject(src.name);
        copy.layer = PreviewLayer;
        Transform t = copy.transform;
        t.SetParent(parent, false);
        if (isRoot)
        {
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
        }
        else
        {
            t.localPosition = src.localPosition;
            t.localRotation = src.localRotation;
        }
        t.localScale = src.localScale;
        map[src] = t;

        if (src.TryGetComponent(out MeshFilter filter) && src.TryGetComponent(out MeshRenderer meshRenderer) && meshRenderer.enabled)
        {
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer r = copy.AddComponent<MeshRenderer>();
            r.sharedMaterials = meshRenderer.sharedMaterials;
            r.shadowCastingMode = shadowMode;
            // the visible model ignores shadows, otherwise the lagging shadow copy would shadow it
            r.receiveShadows = shadowMode != ShadowCastingMode.Off;
        }

        if (src.TryGetComponent(out SkinnedMeshRenderer smr) && smr.enabled)
        {
            SkinnedMeshRenderer r = copy.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = smr.sharedMesh;
            r.sharedMaterials = smr.sharedMaterials;
            r.localBounds = smr.localBounds;
            r.updateWhenOffscreen = true;
            r.shadowCastingMode = shadowMode;
            // the visible model ignores shadows, otherwise the lagging shadow copy would shadow it
            r.receiveShadows = shadowMode != ShadowCastingMode.Off;
            skinned.Add((smr, r));
        }

        foreach (Transform child in src)
            CopyNode(child, t, map, skinned, false, shadowMode);

        // added after the children exist so it binds to the copied skeleton
        if (src.TryGetComponent(out Animator animator) && animator.runtimeAnimatorController != null)
        {
            Animator a = copy.AddComponent<Animator>();
            a.avatar = animator.avatar;
            a.runtimeAnimatorController = animator.runtimeAnimatorController;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    // ---------------- static / film grain ----------------

    // bakes a few versions of the background with grain + scanline static on it. cycling them looks like old film / tv static
    static Texture2D[] MakeStaticFrames(Texture source, int count)
    {
        int w = source.width;
        int h = source.height;

        // copy the image through the GPU so it doesn't need Read/Write enabled
        RenderTexture temp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, temp);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = temp;
        Texture2D readback = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        readback.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        readback.Apply(false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(temp);
        Color32[] src = readback.GetPixels32();
        Destroy(readback);

        Texture2D[] frames = new Texture2D[count];
        Color32[] dst = new Color32[src.Length];
        for (int f = 0; f < count; f++)
        {
            System.Random rng = new System.Random(f * 7919 + 13);
            // a couple of brighter static bands per frame
            int bandA = rng.Next(h), bandB = rng.Next(h);
            int bandSizeA = rng.Next(2, 8), bandSizeB = rng.Next(1, 4);

            for (int y = 0; y < h; y++)
            {
                float rowBoost = 0f;
                if (Mathf.Abs(y - bandA) < bandSizeA) rowBoost += 0.12f;
                if (Mathf.Abs(y - bandB) < bandSizeB) rowBoost += 0.08f;
                // faint scanlines
                float scan = (y % 3 == 0) ? 0.92f : 1f;

                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    // grain in 2x2 clumps so it reads at any resolution
                    float n = Hash01(x >> 1, y >> 1, f) - 0.5f;
                    float mult = (1f + n * 2f * StaticGrain + rowBoost) * scan;
                    float add = (n + 0.5f) * StaticSpeckle * 255f;

                    Color32 c = src[row + x];
                    dst[row + x] = new Color32(
                        (byte)Mathf.Clamp(c.r * mult + add, 0f, 255f),
                        (byte)Mathf.Clamp(c.g * mult + add, 0f, 255f),
                        (byte)Mathf.Clamp(c.b * mult + add, 0f, 255f),
                        255);
                }
            }

            Texture2D frame = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = $"RoleIntroStatic{f}",
            };
            frame.SetPixels32(dst);
            frame.Apply(true, true); // upload and drop the CPU copy
            frames[f] = frame;
        }
        return frames;
    }

    static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }
    }

    // ---------------- ui helpers ----------------

    // turns a plain .ttf/.otf into a TextMeshPro font on the fly (made once per font, then reused)
    static readonly Dictionary<Font, TMP_FontAsset> tmpFonts = new Dictionary<Font, TMP_FontAsset>();

    static TMP_FontAsset GetTmpFont(Font font)
    {
        if (font == null) return null;
        if (tmpFonts.TryGetValue(font, out TMP_FontAsset cached) && cached != null) return cached;

        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

        // 1st try: normal smooth SDF text
        TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(font);
        if (created == null)
        {
            Debug.LogWarning($"RoleIntroScreen: TextMeshPro couldn't open the font file '{font.name}'. " +
                             "Check 'Include Font Data' is ticked on the font's import settings. Using the default font.");
            return null;
        }

        // draw every letter up front. if some can't be drawn TMP would silently show the default font for them
        if (!created.TryAddCharacters(letters, out string missing))
        {
            Debug.LogWarning($"RoleIntroScreen: font '{font.name}' couldn't draw these letters as SDF: '{missing}'. Retrying as a plain bitmap font.");

            // 2nd try: plain rasterized bitmap, which copes with fonts whose outlines break SDF generation
            TMP_FontAsset bitmap = TMP_FontAsset.CreateFontAsset(font, 128, 6,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SMOOTH_HINTED, 2048, 2048);
            if (bitmap != null)
            {
                bitmap.TryAddCharacters(letters, out string stillMissing);
                stillMissing ??= "";
                // use whichever version can draw more of the letters
                if (stillMissing.Length < missing.Length) created = bitmap;
                if (stillMissing.Length > 0)
                    Debug.LogWarning($"RoleIntroScreen: font '{font.name}' still can't draw: '{stillMissing}'");
                else
                    Debug.Log($"RoleIntroScreen: font '{font.name}' works in bitmap mode, using that.");
            }
        }

        created.name = font.name + " (role intro)";
        tmpFonts[font] = created;
        return created;
    }

    static RectTransform NewBlock(string name, Transform parent, float width)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, 0f);

        VerticalLayoutGroup layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = rect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return rect;
    }

    static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color, FontStyles style)
    {
        TextMeshProUGUI tmp = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        tmp.transform.SetParent(parent, false);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        // let the layout group give it the full block width so long lines wrap
        tmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        return tmp;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        Image image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
}
