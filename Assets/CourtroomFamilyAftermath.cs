using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
#endif

[DisallowMultipleComponent]
public sealed class CourtroomFamilyAftermath : MonoBehaviour
{
    [SerializeField] private Sprite hospitalPhoto;
    [SerializeField] private Sprite workPhoto;
    [SerializeField] private Sprite homePhoto;
    [SerializeField] private AudioClip notificationSound;

    private static readonly Color Ink = new Color32(17, 25, 33, 255);
    private static readonly Color Paper = new Color32(247, 237, 220, 255);
    private static readonly Color Accent = new Color32(228, 187, 124, 255);
    private static readonly Color Quiet = new Color32(170, 186, 197, 255);

    private static readonly string[] Dates =
    {
        "事故後第 2 天 · 06:40",
        "事故後第 14 天 · 12:16",
        "事故後第 35 天 · 18:20"
    };

    private static readonly string[] Places =
    {
        "醫院候診區", "公司茶水間", "回家後的餐桌"
    };

    private static readonly string[] DailyLife =
    {
        "門診還沒叫號，他先打電話調班。回到椅子上時，手機上的早餐訂單已經取消。\n\n「今天我晚一點到。早上要陪家人回診。」",
        "午休時，他把下週的班表拍下來，對照復健時間。這個月第三次換班，他在訊息框寫了又刪。\n\n「謝謝你又幫我代班。星期四我自己處理。」",
        "行事曆排著下次回診和三次復健。晚餐吃到一半，通知聲又響了。他把手機翻過去，問家人要不要再添一碗湯。"
    };

    private static readonly string[] Headlines =
    {
        "事故後當事人已出院",
        "家屬受訪提到已恢復上班",
        "事故報導再次被轉傳"
    };

    private static readonly string[] Details =
    {
        "手機行事曆\n\n07:15　門診報到\n07:30　原上班時間\n13:00　換班後上班",
        "工作群組\n\n我：星期四能幫我換班嗎？\n同事：可以，你先去忙。\n我：謝謝，這週第三次了。",
        "這週的行事曆\n\n週二　復健 17:20\n週四　復健 17:20\n週六　復健 09:30"
    };

    private static readonly string[,] Posts =
    {
        {
            "「已經出院了，應該沒事了吧？」",
            "「這是你家人嗎？」同事傳來報導。",
            "媒體私訊：「今天方便再說幾句嗎？」"
        },
        {
            "「他自己都說回去上班了。」",
            "「那為什麼還一直提這件事？」",
            "群組重新轉傳那段受訪片段。"
        },
        {
            "一段舊訪問被重新貼到群組。",
            "「之前是不是那個接受採訪的家屬？」",
            "有人標註了他，請他再解釋一次。"
        }
    };

    private static readonly float[] ArrivalTimes = { .35f, 1.3f, 2.45f };

    private RectTransform overlay;
    private CanvasGroup trialGroup;
    private bool oldInteractable, oldBlocksRaycasts, oldCursorVisible;
    private CursorLockMode oldCursorLock;
    private GameObject previousSelection;
    private TMP_FontAsset font;
    private TMP_Text title, subhead, description, detailText, switchLabel, nextLabel;
    private TMP_Text[] messages;
    private Image photo;
    private Button muteButton;
    private AudioSource notificationAudio;
    private int day, revealed;
    private bool showingNews, muted;
    private float newsOpenedAt;

    public void Open()
    {
        if (!isActiveAndEnabled || overlay != null) return;

        Transform trial = transform.Find("Trial UI");
        if (trial == null || !trial.gameObject.activeInHierarchy) return;

        Transform speakerObject = trial.Find("Dialogue Panel/Speaker");
        TMP_Text speaker = speakerObject != null
            ? speakerObject.GetComponent<TMP_Text>()
            : null;

        if (speaker == null || speaker.font == null) return;
        font = speaker.font;

        trialGroup = trial.GetComponent<CanvasGroup>();
        if (trialGroup == null)
            trialGroup = trial.gameObject.AddComponent<CanvasGroup>();

        oldInteractable = trialGroup.interactable;
        oldBlocksRaycasts = trialGroup.blocksRaycasts;
        oldCursorLock = Cursor.lockState;
        oldCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        trialGroup.interactable = false;
        trialGroup.blocksRaycasts = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        day = 0;
        muted = false;
        showingNews = false;

        Build(trial);
        RenderDay();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void Build(Transform trial)
    {
        overlay = Area(trial, "Family Aftermath", 0f, 0f, 1f, 1f);

        Canvas canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 105;
        overlay.gameObject.AddComponent<GraphicRaycaster>();

        CanvasGroup ownGroup = overlay.gameObject.AddComponent<CanvasGroup>();
        ownGroup.ignoreParentGroups = true;

        Fill(overlay, new Color32(9, 14, 20, 246), true);

        RectTransform card = Area(overlay, "Aftermath Card", .065f, .08f, .935f, .92f);
        Fill(card, Ink, false);
        Fill(Area(card, "Upper Rule", 0f, .99f, 1f, 1f), Accent, false);

        title = Label(card, "Date", .055f, .85f, .945f, .96f, 38f, Accent);
        subhead = Label(card, "View Title", .055f, .74f, .945f, .85f, 48f, Paper);

        RectTransform photoArea = Area(card, "Photo", .055f, .22f, .45f, .72f);
        photo = Fill(photoArea, Color.white, false);
        photo.preserveAspect = true;

        RectTransform detailCard = Area(card, "Daily Record", .055f, .22f, .45f, .72f);
        Fill(detailCard, new Color32(34, 49, 62, 255), false);
        detailText = Label(detailCard, "Detail", .09f, .08f, .91f, .92f, 32f, Quiet);

        description = Label(card, "Narration", .49f, .23f, .945f, .72f, 34f, Paper);
        description.alignment = TextAlignmentOptions.TopLeft;

        messages = new TMP_Text[3];
        for (int i = 0; i < messages.Length; i++)
        {
            float top = .71f - i * .135f;
            RectTransform item = Area(
                card, "Notification " + (i + 1), .055f, top - .115f, .945f, top);

            Fill(item, new Color32(34, 49, 62, 255), false);
            messages[i] = Label(item, "Message", .032f, .08f, .968f, .92f, 33f, Paper);
        }

        MakeButton(card, "Switch", .055f, .36f, ToggleView, out switchLabel);
        muteButton = MakeButton(
            card, "Mute", .38f, .59f, MuteNotifications, out TMP_Text muteLabel);
        muteLabel.text = "靜音推播";
        MakeButton(card, "Next", .61f, .945f, NextDay, out nextLabel);

        Button exit = MakeButton(overlay, "Exit", .77f, .935f, Close, out TMP_Text exitLabel);
        RectTransform exitRect = (RectTransform)exit.transform;
        exitRect.anchorMin = new Vector2(.77f, .015f);
        exitRect.anchorMax = new Vector2(.935f, .07f);
        exitLabel.text = "回到庭上";

        notificationAudio = overlay.gameObject.AddComponent<AudioSource>();
        notificationAudio.playOnAwake = false;
        notificationAudio.spatialBlend = 0f;
    }

    private void RenderDay()
    {
        Sprite still = day == 0 ? hospitalPhoto : day == 1 ? workPhoto : homePhoto;

        title.text = Dates[day];
        subhead.text = showingNews ? Headlines[day] : Places[day];
        switchLabel.text = showingNews ? "看家屬的日常" : "看報導和留言";
        nextLabel.text = day == Dates.Length - 1 ? "結束並回到庭上" : "看後續";

        bool usePhoto = !showingNews && still != null;
        photo.sprite = still;
        photo.gameObject.SetActive(usePhoto);

        detailText.text = Details[day];
        detailText.transform.parent.gameObject.SetActive(!showingNews && !usePhoto);
        description.text = DailyLife[day];
        description.gameObject.SetActive(!showingNews);

        muteButton.gameObject.SetActive(showingNews);
        muteButton.interactable = !muted;

        foreach (TMP_Text message in messages)
            message.transform.parent.gameObject.SetActive(false);

        revealed = 0;
        newsOpenedAt = Time.unscaledTime;
    }

    private void Update()
    {
        if (overlay == null) return;

        if (!overlay.gameObject.activeInHierarchy)
        {
            Close();
            return;
        }

        if (!showingNews) return;

        float elapsed = Time.unscaledTime - newsOpenedAt;
        while (revealed < messages.Length && elapsed >= ArrivalTimes[revealed])
        {
            TMP_Text message = messages[revealed];
            message.text = Posts[day, revealed];
            message.transform.parent.gameObject.SetActive(true);
            revealed++;

            if (!muted && notificationSound != null)
                notificationAudio.PlayOneShot(notificationSound, .22f);
        }
    }

    private void ToggleView()
    {
        showingNews = !showingNews;
        notificationAudio.Stop();
        RenderDay();
    }

    private void MuteNotifications()
    {
        muted = true;
        notificationAudio.Stop();
        muteButton.interactable = false;
    }

    private void NextDay()
    {
        if (day == Dates.Length - 1)
        {
            Close();
            return;
        }

        day++;
        showingNews = false;
        notificationAudio.Stop();
        RenderDay();
    }

    private void Close()
    {
        if (overlay == null) return;

        overlay.gameObject.SetActive(false);
        Destroy(overlay.gameObject);
        overlay = null;

        if (trialGroup != null)
        {
            trialGroup.interactable = oldInteractable;
            trialGroup.blocksRaycasts = oldBlocksRaycasts;
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                previousSelection != null && previousSelection.activeInHierarchy
                    ? previousSelection
                    : null);
        }

        Cursor.lockState = oldCursorLock;
        Cursor.visible = oldCursorVisible;
    }

    private void OnDisable() => Close();

    private TMP_Text Label(Transform parent, string name,
        float left, float bottom, float right, float top, float size, Color color)
    {
        TMP_Text label = Area(parent, name, left, bottom, right, top)
            .gameObject.AddComponent<TextMeshProUGUI>();

        label.font = font;
        label.fontSize = size;
        label.fontSizeMin = size * .6f;
        label.fontSizeMax = size;
        label.enableAutoSizing = true;
        label.alignment = TextAlignmentOptions.Left;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private Button MakeButton(Transform parent, string name, float left, float right,
        UnityEngine.Events.UnityAction action, out TMP_Text text)
    {
        RectTransform rect = Area(parent, name, left, .06f, right, .17f);
        Image surface = Fill(rect, new Color32(55, 70, 83, 255), true);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.onClick.AddListener(action);

        text = Label(rect, "Text", .05f, .07f, .95f, .93f, 27f, Paper);
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static Image Fill(RectTransform rect, Color color, bool raycast)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static RectTransform Area(Transform parent, string name,
        float left, float bottom, float right, float top)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(CourtroomFamilyAftermath))]
public sealed class CourtroomFamilyAftermathEditor : Editor
{
    private const string PhotoFolderName = "CourtroomAftermathPhotos";
    private const string PhotoFolder = "Assets/" + PhotoFolderName;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("選擇醫院照片…"))
                ImportPhoto("hospitalPhoto", "Hospital", "選擇醫院照片");

            if (GUILayout.Button("選擇工作照片…"))
                ImportPhoto("workPhoto", "Work", "選擇工作照片");
        }
    }

    private void ImportPhoto(string fieldName, string assetName, string title)
    {
        string source = EditorUtility.OpenFilePanelWithFilters(title, "", new[]
        {
            "照片（PNG／JPG）", "png,jpg,jpeg"
        });

        if (string.IsNullOrEmpty(source)) return;

        string extension = Path.GetExtension(source).ToLowerInvariant();
        if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
        {
            EditorUtility.DisplayDialog("不支援的格式", "請選擇 PNG 或 JPG 照片。", "確定");
            return;
        }

        string assetPath = null;
        bool copied = false;
        Sprite sprite;

        try
        {
            if (!AssetDatabase.IsValidFolder(PhotoFolder))
                AssetDatabase.CreateFolder("Assets", PhotoFolderName);

            if (!AssetDatabase.IsValidFolder(PhotoFolder))
                throw new IOException("無法建立照片資料夾。");

            assetPath = AssetDatabase.GenerateUniqueAssetPath(
                PhotoFolder + "/" + assetName + extension);

            string destination = Path.Combine(Application.dataPath,
                assetPath.Substring("Assets/".Length));

            File.Copy(source, destination);
            copied = true;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
                throw new IOException("Unity 無法讀取這張照片。");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();

            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
                throw new IOException("Unity 無法從照片建立 Sprite。");
        }
        catch (Exception error)
        {
            if (copied) AssetDatabase.DeleteAsset(assetPath);
            EditorUtility.DisplayDialog("照片匯入失敗", error.Message, "確定");
            return;
        }

        serializedObject.Update();
        serializedObject.FindProperty(fieldName).objectReferenceValue = sprite;
        serializedObject.ApplyModifiedProperties();
        EditorGUIUtility.PingObject(sprite);
    }
}
#endif