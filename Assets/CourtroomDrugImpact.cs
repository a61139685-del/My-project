using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(460)]
[DisallowMultipleComponent]
public sealed class CourtroomDrugImpact : MonoBehaviour
{
    private static readonly Color Panel = new Color32(17, 26, 34, 255);
    private static readonly Color Recess = new Color32(25, 40, 50, 255);
    private static readonly Color Selected = new Color32(41, 94, 93, 255);
    private static readonly Color Gold = new Color32(233, 192, 129, 255);
    private static readonly Color Paper = new Color32(249, 244, 233, 255);
    private static readonly Color Muted = new Color32(181, 201, 208, 255);

    private static readonly string[] Tabs = { "身體", "心理", "法律責任" };

    private static readonly string[] Headings =
    {
        "反應變慢，可能來不及煞車",
        "情緒、注意力與生活都可能受影響",
        "毒駕是公共危險，可能涉及刑責"
    };

    private static readonly string[] Details =
    {
        "有些毒品會讓人嗜睡、反應遲緩或動作不協調，有些會造成心悸、心跳異常。"
        + "嚴重時可能出現意識不清或呼吸受抑制。\n\n"
        + "本案的行車影像拍到車輛偏離車道。方向控制和反應一旦受影響，"
        + "即使是每天走的路，也可能來不及避開行人或來車。",

        "依物質和個人情況，可能出現焦慮、失眠、情緒起伏、注意力下降，"
        + "有些情況甚至會出現幻覺。反覆使用可能形成依賴，影響學習、工作和人際關係。\n\n"
        + "如果發現自己很難停止，可以先告訴信任的人，再請專業人員協助評估。",

        "在台灣，毒駕符合《刑法》第 185 條之 3 的要件時，可能成立公共危險罪。"
        + "即使沒有碰撞，也可能成立。若因而致人重傷或死亡，刑責更重。\n\n"
        + "若造成損害，也可能要負民事賠償責任。施用或持有毒品則依毒品級別與行為分別處理，"
        + "可能涉及刑事責任或行政處分。"
    };

    private Transform layer, originalCard, retry;
    private RectTransform page;
    private Button open;
    private readonly Button[] tabs = new Button[3];
    private TMP_Text heading, details;
    private float nextSearch;

    private void LateUpdate()
    {
        if (layer == null)
        {
            if (Time.unscaledTime < nextSearch) return;

            nextSearch = Time.unscaledTime + .15f;
            if (!Bind()) return;
        }

        bool show = layer.gameObject.activeInHierarchy && retry.gameObject.activeSelf;

        if (!show && page.gameObject.activeSelf)
            Close();

        if (open.gameObject.activeSelf != show)
            open.gameObject.SetActive(show);
    }

    private bool Bind()
    {
        GameObject ui = GameObject.Find("Departure Epilogue UI");
        Transform nextLayer = ui != null ? ui.transform.Find("Phone and ending") : null;
        Transform card = nextLayer != null ? nextLayer.Find("Card") : null;
        Transform retryButton = card != null ? card.Find("Retry") : null;
        TMP_Text endingText = card != null ? card.Find("Body")?.GetComponent<TMP_Text>() : null;

        if (retryButton == null || endingText == null) return false;

        layer = nextLayer;
        originalCard = card;
        retry = retryButton;
        TMP_FontAsset font = endingText.font;

        open = MakeButton(card, "Read Drug Impact", "了解毒品的影響",
            .11f, .18f, .89f, .285f, font, Open);
        open.gameObject.SetActive(false);

        page = Area(layer, "Drug Impact", .12f, .09f, .88f, .91f);
        Paint(page, Panel, true);
        Paint(Area(page, "Top Line", 0f, .992f, 1f, 1f), Gold, false);

        Label(page, "Title", "毒品使用與毒駕的後果",
            .065f, .855f, .935f, .969f, 38, Gold, font);

        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            float x = .065f + .294f * i;

            tabs[i] = MakeButton(page, "Topic " + i, Tabs[i],
                x, .745f, x + .278f, .84f, font, () => SelectTopic(index));
        }

        heading = Label(page, "Heading", "",
            .065f, .616f, .935f, .728f, 32, Paper, font);

        details = Label(page, "Details", "",
            .065f, .245f, .935f, .607f, 28, Paper, font);
        details.alignment = TextAlignmentOptions.TopLeft;
        details.lineSpacing = 7;

        Label(page, "Help", "衛福部毒防諮詢  0800-770-885｜24 小時免付費",
            .065f, .146f, .935f, .231f, 24, Muted, font);

        MakeButton(page, "Close", "返回尾聲",
            .065f, .039f, .39f, .132f, font, Close);

        page.gameObject.SetActive(false);
        return true;
    }

    private void Open()
    {
        originalCard.gameObject.SetActive(false);
        page.gameObject.SetActive(true);
        SelectTopic(0);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(tabs[0].gameObject);
    }

    private void SelectTopic(int index)
    {
        heading.text = Headings[index];
        details.text = Details[index];

        for (int i = 0; i < tabs.Length; i++)
            tabs[i].targetGraphic.color = i == index ? Selected : Recess;
    }

    private void Close()
    {
        page.gameObject.SetActive(false);
        originalCard.gameObject.SetActive(true);

        if (layer.gameObject.activeInHierarchy && open.gameObject.activeInHierarchy &&
            EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(open.gameObject);
        }
    }

    private void OnDisable()
    {
        if (page != null && page.gameObject.activeSelf)
            Close();

        if (open != null)
            open.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (page != null) Destroy(page.gameObject);
        if (open != null) Destroy(open.gameObject);
    }

    private static Button MakeButton(
        Transform parent, string name, string caption,
        float x1, float y1, float x2, float y2, TMP_FontAsset font, Action click)
    {
        RectTransform rect = Area(parent, name, x1, y1, x2, y2);
        Image face = Paint(rect, Recess, true);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = face;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(208, 227, 227, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(164, 187, 187, 255);
        button.colors = colors;
        button.onClick.AddListener(() => click());

        TMP_Text label = Label(rect, "Text", caption,
            .05f, .06f, .95f, .94f, 25, Paper, font);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static TMP_Text Label(
        Transform parent, string name, string value,
        float x1, float y1, float x2, float y2, float size, Color color, TMP_FontAsset font)
    {
        RectTransform rect = Area(parent, name, x1, y1, x2, y2);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = value;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .58f;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }

    private static Image Paint(RectTransform rect, Color color, bool raycast)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static RectTransform Area(
        Transform parent, string name, float x1, float y1, float x2, float y2)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x1, y1);
        rect.anchorMax = new Vector2(x2, y2);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}