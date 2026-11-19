using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

// the alien's "I heard something" markers.
// each noise shows the notification icon over the spot it came from for a couple of seconds.
// if the spot is off screen (or behind you) the icon sticks to that edge of the screen so you know which way to go.
// the icon is set on the NetworkManager (Lobby Network Manager > Noise Notification Icon)
public class NoiseNotificationUI : MonoBehaviour
{
    // ---- tuning ----
    const float Lifetime = 2.5f;      // seconds each notification stays up
    const float FadeIn = 0.12f;
    const float FadeOut = 0.8f;
    const float PopTime = 0.25f;      // little "pop" when it appears
    const float IconSize = 72f;       // pixels at 1080p
    const float EdgeIconScale = 0.8f; // smaller when pinned to the screen edge
    const float EdgeMargin = 60f;     // pixels at 1080p
    const float HeightAboveNoise = 1f; // float the icon a bit above where the noise was
    const int MaxAlerts = 12;

    class Alert
    {
        public Vector3 position;
        public float shownAt;
        public RawImage image;
    }

    static NoiseNotificationUI instance;

    readonly List<Alert> alerts = new List<Alert>();
    Texture icon;
    AudioClip sound;
    float soundVolume = 0.8f;
    Camera viewCamera;
    NetworkIdentity cameraOwner;

    public static void Show(Vector3 position, NoiseKind kind)
    {
        // only the alien ever sees these
        if (!NoiseAlerts.IsAlien(NetworkClient.localPlayer)) return;

        if (instance == null)
        {
            GameObject root = new GameObject("NoiseNotificationUI");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<NoiseNotificationUI>();
            instance.Build();
        }
        instance.Add(position);
    }

    void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000; // above gameplay UI, below the role intro screen

        LobbyNetworkManager manager = NetworkManager.singleton as LobbyNetworkManager;
        icon = manager != null ? manager.noiseNotificationIcon : null;
        if (icon == null)
        {
            Debug.LogWarning("NoiseNotificationUI: no Noise Notification Icon set on the NetworkManager, using a plain dot");
            icon = Texture2D.whiteTexture;
        }

        if (manager != null)
        {
            sound = manager.noiseNotificationSound;
            soundVolume = manager.noiseNotificationVolume;
        }
    }

    void Add(Vector3 position)
    {
        if (alerts.Count >= MaxAlerts) Remove(0);

        RawImage image = new GameObject("Noise", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(transform, false);
        image.texture = icon;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero; // positions are in screen pixels from bottom-left
        rect.pivot = new Vector2(0.5f, 0.5f);

        alerts.Add(new Alert { position = position, shownAt = Time.unscaledTime, image = image });
        PlaySound(position);
    }

    // plays the notification sound AT the noise, so it comes from that direction in your headphones.
    // full 3D panning, but it doesn't fade out with distance the way normal sounds do: far-away noises are only a
    // little quieter, so the alien always hears where something happened even across the map
    void PlaySound(Vector3 position)
    {
        if (sound == null) return;

        GameObject go = new GameObject("NoiseSound");
        go.transform.position = position;
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = sound;
        source.spatialBlend = 1f;            // fully 3D: left/right/behind
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1000f;          // no distance fade...
        source.maxDistance = 1001f;
        source.dopplerLevel = 0f;
        source.spread = 0f;

        // ...we do a gentle one ourselves instead
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        float distance = listener != null ? Vector3.Distance(listener.transform.position, position) : 0f;
        source.volume = soundVolume * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(distance / 80f));

        source.Play();
        Destroy(go, sound.length + 0.1f);
    }

    void Remove(int index)
    {
        if (alerts[index].image != null) Destroy(alerts[index].image.gameObject);
        alerts.RemoveAt(index);
    }

    void LateUpdate()
    {
        // left the game / no longer the alien: clear everything
        if (!NoiseAlerts.IsAlien(NetworkClient.localPlayer))
        {
            for (int i = alerts.Count - 1; i >= 0; i--) Remove(i);
            return;
        }

        Camera cam = FindViewCamera();
        float pixelScale = Screen.height / 1080f;
        float margin = EdgeMargin * pixelScale;
        Vector2 screen = new Vector2(Screen.width, Screen.height);

        for (int i = alerts.Count - 1; i >= 0; i--)
        {
            Alert alert = alerts[i];
            float age = Time.unscaledTime - alert.shownAt;
            if (age >= Lifetime || alert.image == null)
            {
                Remove(i);
                continue;
            }

            // where on screen is the noise?
            bool pinned = true;
            Vector2 point = screen * 0.5f;
            if (cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(alert.position + Vector3.up * HeightAboveNoise);
                bool behind = sp.z < 0f;
                point = new Vector2(sp.x, sp.y);
                if (behind) point = screen - point; // flip so it points the right way when it's behind you

                pinned = behind || point.x < margin || point.x > screen.x - margin || point.y < margin || point.y > screen.y - margin;
                if (pinned) point = PinToEdge(point, screen, margin, behind);
            }

            // fade + pop
            float alpha = Mathf.Min(Mathf.Clamp01(age / FadeIn), Mathf.Clamp01((Lifetime - age) / FadeOut));
            float pop = Mathf.Lerp(1.4f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / PopTime)));
            float size = IconSize * pixelScale * pop * (pinned ? EdgeIconScale : 1f);

            alert.image.rectTransform.anchoredPosition = point;
            alert.image.rectTransform.sizeDelta = new Vector2(size, size);
            alert.image.color = new Color(1f, 1f, 1f, alpha);
        }
    }

    // slide a point that's off screen onto the nearest spot along the screen edge, in the same direction from the center
    static Vector2 PinToEdge(Vector2 point, Vector2 screen, float margin, bool behind)
    {
        Vector2 center = screen * 0.5f;
        Vector2 dir = point - center;
        if (behind && dir.sqrMagnitude < 1f) dir = Vector2.down; // straight behind: show at the bottom
        if (dir.sqrMagnitude < 0.0001f) return center;

        Vector2 half = center - new Vector2(margin, margin);
        float scale = Mathf.Min(
            Mathf.Abs(dir.x) > 0.0001f ? half.x / Mathf.Abs(dir.x) : float.MaxValue,
            Mathf.Abs(dir.y) > 0.0001f ? half.y / Mathf.Abs(dir.y) : float.MaxValue);
        if (!behind) scale = Mathf.Min(scale, 1f);
        return center + dir * scale;
    }

    // the alien's own view camera (cached, refreshed if the local player changes)
    Camera FindViewCamera()
    {
        NetworkIdentity local = NetworkClient.localPlayer;
        if (viewCamera != null && viewCamera.isActiveAndEnabled && cameraOwner == local) return viewCamera;

        viewCamera = null;
        cameraOwner = local;
        if (local != null)
        {
            foreach (Camera cam in local.GetComponentsInChildren<Camera>())
            {
                if (cam.isActiveAndEnabled && cam.targetTexture == null)
                {
                    viewCamera = cam;
                    break;
                }
            }
        }
        if (viewCamera == null) viewCamera = Camera.main;
        return viewCamera;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
