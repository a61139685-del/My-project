using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(450)]
[DisallowMultipleComponent]
public sealed class CourtroomInterfaceStyle : MonoBehaviour
{
    [SerializeField, Range(.60f, 1f)] private float nameplateScale = .74f;

    private static readonly Color Ink = new Color32(17, 26, 34, 252);
    private static readonly Color Recess = new Color32(25, 40, 50, 255);
    private static readonly Color Edge = new Color32(51, 71, 83, 255);
    private static readonly Color Paper = new Color32(249, 244, 233, 255);
    private static readonly Color Muted = new Color32(181, 201, 208, 255);
    private static readonly Color Brass = new Color32(233, 192, 129, 255);
    private static readonly Color Accent = new Color32(41, 94, 93, 255);
    private static readonly Color Shade = new Color32(7, 12, 17, 213);

    private Transform trial, dialogue, arrival, cast, modal, news, epilogue, entry;
    private RectTransform progressFill;
    private TMP_Text progress;
    private Button leftChoice, rightChoice;
    private Texture2D mask;
    private Sprite rounded;
    private int displayedStage;
    private bool multipleChoices;
    private float appliedPlateScale = 1f;
    private float nextOverlaySearch;

    private void Awake()
    {
        const int size = 48;
        const float radius = 12f;

        mask = new Texture2D(size, size, TextureFormat.RGBA32, false);
        mask.name = "Court UI Corners";
        mask.wrapMode = TextureWrapMode.Clamp;
        mask.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        float half = size * .5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - half) - (half - radius));
                float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - half) - (half - radius));
                float alpha = Mathf.Clamp01(radius + .25f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        mask.SetPixels32(pixels);
        mask.Apply(false, true);
        rounded = Sprite.Create(
            mask,
            new Rect(0, 0, size, size),
            new Vector2(.5f, .5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(13, 13, 13, 13));
    }

    private void LateUpdate()
    {
        if (trial == null) trial = transform.Find("Trial UI");

        if (trial != null)
        {
            if (dialogue == null)
            {
                dialogue = trial.Find("Dialogue Panel");
                if (dialogue != null) StyleDialogue();
            }

            Transform current = trial.Find("Case Review Window");
            if (current != modal && current != null) StyleReview(current);
            modal = current;

            current = trial.Find("News Clip");
            if (current != news && current != null) Surface(current, Ink);
            news = current;

            current = trial.Find("Departure Epilogue");
            if (current != entry && current != null)
                StyleButton(current.GetComponent<Button>(), true);
            entry = current;

            if (leftChoice != null && rightChoice != null &&
                rightChoice.gameObject.activeSelf != multipleChoices)
            {
                multipleChoices = rightChoice.gameObject.activeSelf;
                SetButtonColors(leftChoice, !multipleChoices);
            }

            UpdateProgress();
        }

        if (arrival == null)
        {
            arrival = transform.Find("Defendant Arrival UI");
            if (arrival != null)
            {
                StyleHudCard(arrival.Find("Arrival Prompt"), "Text", 25, Paper);
                StyleHudCard(arrival.Find("Seat Marker"), "Text", 21, Brass);
            }
        }

        Transform details = transform.Find("Taiwan Court Details");
        if (details != cast)
        {
            cast = details;
            appliedPlateScale = 1f;
        }

        float scale = Mathf.Clamp(nameplateScale, .60f, 1f);
        if (cast != null && !Mathf.Approximately(scale, appliedPlateScale))
            ResizeNameplates(scale);

        if (epilogue == null && Time.unscaledTime >= nextOverlaySearch &&
            (trial == null || !trial.gameObject.activeInHierarchy))
        {
            nextOverlaySearch = Time.unscaledTime + .12f;
            GameObject overlay = GameObject.Find("Departure Epilogue UI");
            if (overlay != null)
            {
                epilogue = overlay.transform;
                StyleEpilogue();
            }
        }
    }

    private void StyleDialogue()
    {
        Place(dialogue as RectTransform, .075f, .05f, .925f, .36f);
        Surface(dialogue, Ink);
        Surface(dialogue.Find("Gold Edge"), Color.clear);
        Surface(dialogue.Find("Divider"), Color.clear);

        RectTransform badge = Decoration(
            dialogue, "Speaker Badge", .041f, .785f, .315f, .945f, Recess, true);
        badge.SetAsFirstSibling();

        Place(dialogue.Find("Speaker") as RectTransform, .057f, .785f, .303f, .945f);
        StyleText(dialogue.Find("Speaker"), 21, Brass, TextAlignmentOptions.Left);

        Place(dialogue.Find("Progress") as RectTransform, .52f, .782f, .957f, .946f);
        progress = StyleText(dialogue.Find("Progress"), 21, Muted, TextAlignmentOptions.Right);
        displayedStage = 0;

        RectTransform rail = Decoration(
            dialogue, "Progress Rail", .042f, .746f, .958f, .755f, Edge, false);
        progressFill = Decoration(rail, "Progress Fill", 0f, 0f, 0f, 1f, Brass, false);

        Place(dialogue.Find("Dialogue") as RectTransform, .045f, .322f, .955f, .724f);
        StyleText(dialogue.Find("Dialogue"), 35, Paper, TextAlignmentOptions.Left);

        leftChoice = dialogue.Find("Left Choice")?.GetComponent<Button>();
        rightChoice = dialogue.Find("Right Choice")?.GetComponent<Button>();
        multipleChoices = rightChoice != null && rightChoice.gameObject.activeSelf;

        StyleButton(leftChoice, !multipleChoices);
        StyleButton(rightChoice, false);
        StyleButton(dialogue.Find("Taiwan Opening Choice")?.GetComponent<Button>(), true);
        StyleHudCard(trial.Find("Taiwan Court Docket"), "Case and Recording", 19, Muted);

        Transform tools = trial.Find("Case Tools");
        if (tools != null)
        {
            foreach (Button button in tools.GetComponentsInChildren<Button>(true))
                StyleButton(button, false, 21);
        }
    }

    private void UpdateProgress()
    {
        if (progress == null || progressFill == null || string.IsNullOrEmpty(progress.text)) return;

        string stage = progress.text;
        if (stage.Length < 5 || stage[2] != '/' || stage[4] != '6') return;

        int current = stage[0] - '0';
        if (current < 1 || current > 6 || current == displayedStage) return;

        displayedStage = current;
        progressFill.anchorMax = new Vector2(current / 6f, 1f);
    }

    private void StyleReview(Transform window)
    {
        Surface(window, Shade, false);
        Transform card = window.Find("Case Card");
        if (card == null) return;

        Surface(card, Ink);
        StyleText(card.Find("Title"), 37, Paper, TextAlignmentOptions.Left);
        Decoration(card, "Header Rule", .055f, .812f, .945f, .818f, Edge, false);
        StyleText(card.Find("Evidence Facts"), 32, Paper, TextAlignmentOptions.TopLeft);
        StyleText(card.Find("Reconstruction Header"), 23, Brass, TextAlignmentOptions.Left);
        StyleText(card.Find("Record Playback"), 29, Paper, TextAlignmentOptions.Left);

        foreach (Button button in card.GetComponentsInChildren<Button>(true))
        {
            bool selected = button.name.StartsWith("Exhibit ") && button.targetGraphic != null
                && ((Color32)button.targetGraphic.color).Equals(new Color32(107, 78, 48, 255));

            StyleButton(button, selected || button.name == "Replay", 23);
        }
    }

    private void StyleEpilogue()
    {
        StyleHudCard(epilogue.Find("HUD/Clock"), "Clock Text", 24, Brass);
        StyleHudCard(epilogue.Find("HUD/Prompt"), "Prompt Text", 25, Paper);

        Transform layer = epilogue.Find("Phone and ending");
        Transform card = layer != null ? layer.Find("Card") : null;
        if (card == null) return;

        Surface(layer, Shade, false);
        Surface(card, Ink);
        Surface(card.Find("Top Rule"), Color.clear);

        Place(card.Find("Title") as RectTransform, .10f, .79f, .90f, .94f);
        StyleText(card.Find("Title"), 42, Brass, TextAlignmentOptions.Left);

        Place(card.Find("Body") as RectTransform, .10f, .53f, .90f, .772f);
        StyleText(card.Find("Body"), 29, Paper, TextAlignmentOptions.Left);
        Decoration(card, "Header Rule", .10f, .775f, .90f, .781f, Edge, false);

        foreach (Button button in card.GetComponentsInChildren<Button>(true))
        {
            if (button.name == "Back")
                StyleButton(button, false, 21);
            else
                StyleButton(button, true, 26);
        }
    }

    private void ResizeNameplates(float scale)
    {
        float factor = scale / appliedPlateScale;

        foreach (Transform child in cast)
        {
            TextMeshPro label = child.GetComponent<TextMeshPro>();
            if (label == null || label.text == "刑事第一法庭") continue;

            Transform plate = cast.Find(label.text);
            if (plate == null || plate.GetComponent<MeshRenderer>() == null) continue;

            Vector3 size = plate.localScale;
            Vector3 reduced = new Vector3(size.x * factor, size.y * factor, size.z);
            Vector3 change = Vector3.up * ((reduced.y - size.y) * .5f);

            plate.localScale = reduced;
            plate.localPosition += change;
            child.localPosition += change;
            child.localScale *= factor;
        }

        appliedPlateScale = scale;
    }

    private void StyleHudCard(Transform card, string labelPath, float size, Color color)
    {
        if (card == null) return;
        Surface(card, Ink);

        Transform label = card.Find(labelPath);
        TMP_Text text = label != null ? label.GetComponent<TMP_Text>() : null;
        if (text != null)
            StyleText(label, size, color, text.alignment);
    }

    private void StyleButton(Button button, bool primary, float size = 26f)
    {
        if (button == null || !(button.targetGraphic is Image face)) return;

        if (face.transform != button.transform)
            Surface(button.transform, Edge);

        Surface(face.transform, Color.white);
        button.transition = Selectable.Transition.ColorTint;
        SetButtonColors(button, primary);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            StyleText(label.transform, size, Paper, TextAlignmentOptions.Center);
    }

    private static void SetButtonColors(Button button, bool primary)
    {
        ColorBlock colors = button.colors;
        colors.colorMultiplier = 1f;
        colors.normalColor = primary ? Accent : Recess;
        colors.highlightedColor = new Color32(61, 108, 109, 255);
        colors.selectedColor = new Color32(61, 108, 109, 255);
        colors.pressedColor = new Color32(22, 63, 64, 255);
        colors.disabledColor = new Color32(49, 62, 69, 255);
        colors.fadeDuration = .10f;
        button.colors = colors;
    }

    private static TMP_Text StyleText(
        Transform node, float size, Color color, TextAlignmentOptions align)
    {
        TMP_Text text = node != null ? node.GetComponent<TMP_Text>() : null;
        if (text == null) return null;

        text.color = color;
        text.alignment = align;
        text.enableAutoSizing = true;
        text.fontSizeMax = size;
        text.fontSizeMin = size * .65f;
        text.raycastTarget = false;
        return text;
    }

    private void Surface(Transform node, Color color, bool round = true)
    {
        Image image = node != null ? node.GetComponent<Image>() : null;
        if (image == null) return;

        image.color = color;
        if (!round) return;

        image.sprite = rounded;
        image.type = Image.Type.Sliced;
    }

    private RectTransform Decoration(
        Transform parent, string name,
        float x1, float y1, float x2, float y2,
        Color color, bool round)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, x1, y1, x2, y2);

        Image image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        Surface(rect, color, round);
        return rect;
    }

    private static void Place(RectTransform rect, float x1, float y1, float x2, float y2)
    {
        if (rect == null) return;

        rect.anchorMin = new Vector2(x1, y1);
        rect.anchorMax = new Vector2(x2, y2);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        if (rounded != null) Destroy(rounded);
        if (mask != null) Destroy(mask);
    }
}