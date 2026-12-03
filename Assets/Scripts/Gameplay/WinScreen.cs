using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

// the end-of-round screen. built entirely in code by GlobalUI when the round ends.
//   - full-screen win image (alien win / humans win)
//   - the winners' models on top: every human in the bottom right, or the alien on the right
//   - "___ wins!" in the top left corner, and that side's win music
//   - SPACE (any player) sends everyone back to the lobby
// the models are rendered by a little camera far away from the map into a transparent render texture.
public class WinScreen : MonoBehaviour
{
    // ---- model placement (0..1 of the screen, 0 = left/bottom) ----
    // alien: one big model on the right
    const float AlienScreenX = 0.74f;
    const float AlienFeetY = 0.06f;
    const float AlienScreenFill = 0.8f;
    // humans: a row in the bottom right corner, lined up from the right edge
    const float HumansRight = 0.97f;
    const float HumansLeft = 0.42f;
    const float HumansFeetY = 0.03f;
    const float HumansScreenFill = 0.45f;
    // how wide each human's spot is, as a fraction of their height (stops a small group spreading out too far)
    const float HumanSlotWidth = 0.55f;

    // 180 = facing the camera. a little extra turn so they don't look flat
    const float AlienYaw = 200f;
    const float HumanYaw = 165f;

    // empty layer used only for this stage so its camera sees nothing else
    const int StageLayer = 31;
    static readonly Vector3 StageOrigin = new Vector3(0f, -6000f, 0f);
    const float OrthoSize = 5f;
    const float ModelDepth = 10f;

    const float FadeInTime = 0.6f;

    static WinScreen current;
    public static bool IsShowing => current != null;

    CanvasGroup group;
    RawImage stageImage;
    RenderTexture stageTexture;
    Camera stageCamera;
    GameObject stage;
    TextMeshProUGUI promptText;
    AudioSource music;
    float musicVolume;

    readonly List<Transform> pivots = new List<Transform>();
    bool humansWon;
    float shownAt;
    int framesUntilLayout = 2;
    bool requestedLobby;

    public static void Show(bool humansWon, Texture background, AudioClip musicClip = null, float volume = 1f)
    {
        if (current != null) return;

        GameObject root = new GameObject("WinScreen");
        current = root.AddComponent<WinScreen>();
        current.Build(humansWon, background);
        current.StartMusic(musicClip, volume);
    }

    void StartMusic(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            Debug.LogWarning("WinScreen: no win music set on GlobalUI");
            return;
        }

        musicVolume = volume;
        music = gameObject.AddComponent<AudioSource>();
        music.clip = clip;
        music.loop = false;
        music.spatialBlend = 0f; // plays the same for everyone, not from a spot in the world
        music.ignoreListenerPause = true;
        music.volume = 0f; // fades in with the screen
        music.Play();
    }

    void Build(bool humansWin, Texture background)
    {
        humansWon = humansWin;
        shownAt = Time.unscaledTime;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;

        // black under everything, in case the image doesn't cover the screen
        Image black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        black.transform.SetParent(transform, false);
        black.color = Color.black;
        black.raycastTarget = false;
        Stretch(black.rectTransform);

        // the win image, filling the screen without stretching (crops the edges if the shape doesn't match)
        if (background != null)
        {
            RawImage bg = new GameObject("WinImage", typeof(RectTransform)).AddComponent<RawImage>();
            bg.transform.SetParent(transform, false);
            bg.texture = background;
            bg.raycastTarget = false;
            Stretch(bg.rectTransform);
            AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = background.height > 0 ? (float)background.width / background.height : 16f / 9f;
        }
        else
        {
            Debug.LogWarning("WinScreen: no win image set on GlobalUI");
        }

        // the models, drawn over the image
        stageImage = new GameObject("Models", typeof(RectTransform)).AddComponent<RawImage>();
        stageImage.transform.SetParent(transform, false);
        stageImage.raycastTarget = false;
        stageImage.color = new Color(1f, 1f, 1f, 0f); // hidden until they've been placed
        Stretch(stageImage.rectTransform);
        BuildStage();

        // top left: who won
        TextMeshProUGUI title = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        title.transform.SetParent(transform, false);
        title.text = humansWin ? "Humans win!" : "Alien wins!";
        title.fontSize = 110f;
        title.fontStyle = FontStyles.Bold;
        title.color = Color.white;
        title.alignment = TextAlignmentOptions.TopLeft;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.raycastTarget = false;
        title.outlineWidth = 0.2f;
        title.outlineColor = Color.black;
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(60f, -40f);
        titleRect.sizeDelta = new Vector2(1100f, 150f);

        // bottom left: how to leave
        promptText = new GameObject("Prompt", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        promptText.transform.SetParent(transform, false);
        promptText.fontSize = 34f;
        promptText.fontStyle = FontStyles.Bold;
        promptText.color = Color.white;
        promptText.characterSpacing = 4f;
        promptText.alignment = TextAlignmentOptions.BottomLeft;
        promptText.raycastTarget = false;
        promptText.outlineWidth = 0.2f;
        promptText.outlineColor = Color.black;
        RectTransform promptRect = promptText.rectTransform;
        promptRect.anchorMin = promptRect.anchorMax = promptRect.pivot = Vector2.zero;
        promptRect.anchoredPosition = new Vector2(60f, 50f);
        promptRect.sizeDelta = new Vector2(800f, 100f);
    }

    void Update()
    {
        group.alpha = Mathf.Clamp01((Time.unscaledTime - shownAt) / FadeInTime);
        if (music != null) music.volume = musicVolume * group.alpha;

        GameplayManager gm = GameplayManager.Instance;

        if (requestedLobby)
        {
            promptText.text = "RETURNING TO LOBBY...";
        }
        else
        {
            string text = "PRESS SPACE TO RETURN TO THE LOBBY";
            if (gm != null && gm.secondsBeforeLobby > 0f)
                text += $"\n<size=70%>going back automatically in {Mathf.CeilToInt(gm.SecondsUntilLobby)}</size>";
            promptText.text = text;
        }

        // anyone can send everyone back
        Keyboard keyboard = Keyboard.current;
        if (!requestedLobby && keyboard != null && keyboard.spaceKey.wasPressedThisFrame && gm != null && NetworkClient.active)
        {
            requestedLobby = true;
            gm.CmdReturnToLobby();
        }
    }

    void LateUpdate()
    {
        // skinned mesh bounds are only right once the models have been animated, so place them a couple frames in
        if (framesUntilLayout > 0 && --framesUntilLayout == 0)
        {
            LayoutModels();
            stageImage.color = Color.white;
        }
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (stage != null) Destroy(stage);
        if (stageTexture != null)
        {
            stageTexture.Release();
            Destroy(stageTexture);
        }
    }

    // ---------------- models ----------------

    void BuildStage()
    {
        stage = new GameObject("WinScreenStage");
        stage.transform.position = StageOrigin;

        stageTexture = new RenderTexture(Mathf.Max(256, Screen.width), Mathf.Max(256, Screen.height), 24, RenderTextureFormat.ARGB32)
        {
            antiAliasing = 4,
        };
        stageTexture.Create();
        stageImage.texture = stageTexture;

        // orthographic, so a spot on the screen maps straight to a spot on the stage
        stageCamera = new GameObject("WinCamera").AddComponent<Camera>();
        stageCamera.transform.SetParent(stage.transform, false);
        stageCamera.orthographic = true;
        stageCamera.orthographicSize = OrthoSize;
        stageCamera.cullingMask = 1 << StageLayer;
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = new Color(0f, 0f, 0f, 0f); // see-through, so the win image shows behind
        stageCamera.nearClipPlane = 0.1f;
        stageCamera.farClipPlane = ModelDepth * 3f;
        stageCamera.targetTexture = stageTexture;

        // key light from the front-left, plus a softer fill from the right
        AddLight("KeyLight", Quaternion.Euler(25f, 30f, 0f), 1.3f);
        AddLight("FillLight", Quaternion.Euler(10f, -40f, 0f), 0.5f);

        LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
        if (manager == null)
        {
            Debug.LogWarning("WinScreen: no LobbyNetworkManager, can't show the character models");
            return;
        }

        foreach (int character in Winners(manager, humansWon))
        {
            GameObject prefab = manager.characterPrefabs[character];
            if (prefab == null) continue;

            Transform pivot = new GameObject(prefab.name).transform;
            pivot.SetParent(stage.transform, false);
            pivot.gameObject.layer = StageLayer;
            pivot.localPosition = new Vector3(0f, 0f, ModelDepth);
            pivot.localRotation = Quaternion.Euler(0f, humansWon ? HumanYaw : AlienYaw, 0f);
            CharacterVisuals.Copy(prefab.transform, pivot, StageLayer, ShadowCastingMode.Off);
            pivots.Add(pivot);
        }
    }

    void AddLight(string name, Quaternion rotation, float intensity)
    {
        Light light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(stage.transform, false);
        light.transform.localRotation = rotation;
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << StageLayer;
    }

    // the characters on the winning side: the humans who played this round, or the alien
    static List<int> Winners(LobbyNetworkManager manager, bool humansWon)
    {
        List<int> result = new List<int>();

        if (!humansWon)
        {
            if (LobbyPlayer.AlienIndex < manager.characterPrefabs.Length) result.Add(LobbyPlayer.AlienIndex);
            return result;
        }

        // which character prefab each spawned player came from
        Dictionary<uint, int> byAsset = new Dictionary<uint, int>();
        for (int i = 0; i < manager.characterPrefabs.Length; i++)
        {
            GameObject prefab = manager.characterPrefabs[i];
            if (prefab != null && prefab.TryGetComponent(out NetworkIdentity identity) && identity.assetId != 0)
                byAsset[identity.assetId] = i;
        }

        foreach (NetworkIdentity spawned in NetworkClient.spawned.Values)
        {
            if (spawned == null || !byAsset.TryGetValue(spawned.assetId, out int character)) continue;
            if (character == LobbyPlayer.AlienIndex || result.Contains(character)) continue;
            result.Add(character);
        }

        // couldn't tell who played (everyone left?): show every human
        if (result.Count == 0)
            for (int i = 0; i < manager.characterPrefabs.Length; i++)
                if (i != LobbyPlayer.AlienIndex) result.Add(i);

        result.Sort();
        return result;
    }

    void LayoutModels()
    {
        if (pivots.Count == 0) return;

        float aspect = Mathf.Max(stageCamera.aspect, 0.01f);
        float halfHeight = OrthoSize;
        float halfWidth = OrthoSize * aspect;
        // screen fraction (0..1) -> stage position
        float ToX(float screenX) => (screenX * 2f - 1f) * halfWidth;
        float ToY(float screenY) => (screenY * 2f - 1f) * halfHeight;

        if (!humansWon)
        {
            Place(pivots[0], ToX(AlienScreenX), ToY(AlienFeetY), AlienScreenFill * 2f * halfHeight);
            return;
        }

        float height = HumansScreenFill * 2f * halfHeight;
        float right = ToX(HumansRight);
        float regionWidth = right - ToX(HumansLeft);
        float slot = Mathf.Min(regionWidth / pivots.Count, height * HumanSlotWidth);

        // lined up from the right edge
        for (int i = 0; i < pivots.Count; i++)
            Place(pivots[i], right - (i + 0.5f) * slot, ToY(HumansFeetY), height);
    }

    // scales a model to the given height and stands it with its feet centered on (x, feetY)
    void Place(Transform pivot, float x, float feetY, float height)
    {
        Renderer[] renderers = pivot.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        if (bounds.size.y < 0.01f) return;

        // where the bottom-middle of the model sits, relative to its pivot (scales with the model)
        Vector3 feetOffset = new Vector3(bounds.center.x, bounds.min.y, 0f) - new Vector3(pivot.position.x, pivot.position.y, 0f);

        float scale = height / bounds.size.y;
        pivot.localScale *= scale;
        pivot.localPosition = new Vector3(x - feetOffset.x * scale, feetY - feetOffset.y * scale, ModelDepth);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
