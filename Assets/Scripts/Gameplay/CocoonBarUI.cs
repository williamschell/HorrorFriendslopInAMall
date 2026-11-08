using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the hold-to-free bar at the bottom center of the screen.
// builds itself the first time it's needed, so there's nothing to set up in the scene
public class CocoonBarUI : MonoBehaviour
{
    static CocoonBarUI instance;

    GameObject panel;
    RectTransform fill;
    TMP_Text label;

    public static void Show(string text, float progress)
    {
        if (instance == null) instance = Create();

        instance.panel.SetActive(true);
        instance.label.text = text;
        instance.fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    public static void Hide()
    {
        if (instance != null) instance.panel.SetActive(false);
    }

    static CocoonBarUI Create()
    {
        GameObject root = new GameObject("CocoonBarUI");
        CocoonBarUI bar = root.AddComponent<CocoonBarUI>();

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        Image background = NewImage("Background", root.transform, new Color(0f, 0f, 0f, 0.7f));
        RectTransform panelRect = background.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 70f);
        panelRect.sizeDelta = new Vector2(500f, 26f);
        bar.panel = background.gameObject;

        Image fillImage = NewImage("Fill", panelRect, new Color(0.55f, 0.85f, 0.35f));
        bar.fill = fillImage.rectTransform;
        bar.fill.anchorMin = Vector2.zero;
        bar.fill.anchorMax = new Vector2(0f, 1f);
        bar.fill.offsetMin = bar.fill.offsetMax = Vector2.zero;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(panelRect, false);
        TextMeshProUGUI text = labelObject.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 24f;
        text.rectTransform.anchorMin = new Vector2(0f, 1f);
        text.rectTransform.anchorMax = new Vector2(1f, 1f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        text.rectTransform.sizeDelta = new Vector2(0f, 32f);
        bar.label = text;

        return bar;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
