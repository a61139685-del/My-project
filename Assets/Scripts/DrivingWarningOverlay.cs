using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class DrivingWarningOverlay : MonoBehaviour
{
    [SerializeField, Range(0.1f, 0.55f)] private float flashOpacity = 0.32f;
    [SerializeField, Min(0.5f)] private float flashPeriod = 0.74f;
    [SerializeField, Range(0.08f, 0.32f)] private float keyHeight = 0.17f;

    private Image flash;
    private RectTransform key;
    private float elapsed;
    private bool visible;

    private void Awake()
    {
        flash = AddImage("Red warning flash", transform, new Color(1f, 0.025f, 0.035f, 0f));
        RectTransform background = flash.rectTransform;
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        background.offsetMin = Vector2.zero;
        background.offsetMax = Vector2.zero;

        key = AddImage("Spacebar keycap", transform, new Color(0.04f, 0.06f, 0.08f, 0.94f)).rectTransform;
        key.anchorMin = key.anchorMax = new Vector2(0.5f, keyHeight);
        key.sizeDelta = new Vector2(138f, 46f);

        Color border = new(0.95f, 0.96f, 0.96f, 1f);
        AddBar("Border top", key, new Vector2(0f, 22f), new Vector2(138f, 2f), border);
        AddBar("Border bottom", key, new Vector2(0f, -22f), new Vector2(138f, 2f), border);
        AddBar("Border left", key, new Vector2(-68f, 0f), new Vector2(2f, 44f), border);
        AddBar("Border right", key, new Vector2(68f, 0f), new Vector2(2f, 44f), border);
        AddBar("Spacebar symbol", key, new Vector2(0f, -6f), new Vector2(72f, 3f), border);
        AddBar("Symbol left", key, new Vector2(-34.5f, -1f), new Vector2(3f, 10f), border);
        AddBar("Symbol right", key, new Vector2(34.5f, -1f), new Vector2(3f, 10f), border);

        flash.gameObject.SetActive(false);
        key.gameObject.SetActive(false);
    }

    public void Present(bool danger)
    {
        if (visible == danger || flash == null)
            return;

        visible = danger;
        elapsed = 0f;
        flash.gameObject.SetActive(danger);
        key.gameObject.SetActive(danger);
        if (danger)
            UpdateFlash();
    }

    private void Update()
    {
        if (!visible)
            return;

        elapsed += Time.unscaledDeltaTime;
        UpdateFlash();
    }

    private void OnDisable() => Present(false);

    private void UpdateFlash()
    {
        Color color = flash.color;
        float pulse = 0.5f + 0.5f * Mathf.Cos(elapsed * 2f * Mathf.PI / flashPeriod);
        color.a = flashOpacity * pulse;
        flash.color = color;
    }

    private static Image AddImage(string objectName, Transform parent, Color color)
    {
        var image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.gameObject.layer = parent.gameObject.layer;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void AddBar(string objectName, RectTransform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform bar = AddImage(objectName, parent, color).rectTransform;
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
        bar.anchoredPosition = position;
        bar.sizeDelta = size;
    }
}
