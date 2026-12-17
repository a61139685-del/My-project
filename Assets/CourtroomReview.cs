using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class CourtroomReview : MonoBehaviour
{
    private static readonly string[] Times = { "20:14", "20:18", "20:55" };
    private static readonly string[] TitlesZh = { "行車影像", "員警密錄器", "採驗與鑑驗" };
    private static readonly string[] TitlesEn = { "Driving Footage", "Body Camera", "Lab Records" };

    private static readonly string[] FactsZh =
    {
        "20:14 的行車影像摘要記載車輛兩度越過車道線，接著發生碰撞。",
        "20:18 的密錄器辨識出駕駛人，並記錄員警重複提問後，被告才回答的情況。",
        "20:55 採驗。採樣單、封條及鑑驗報告使用同一檢體編號，記載檢出起訴所指物質。"
    };

    private static readonly string[] FactsEn =
    {
        "At 20:14 the vehicle crossed lane markings twice before the collision.",
        "At 20:18 the body camera identified the driver. The officer repeated a question before the driver answered.",
        "At 20:55 the sample was collected. The form, seal and report match, and the lab detected the substance named in the charge."
    };

    private readonly List<string> notes = new List<string>();
    private readonly bool[] opened = new bool[3];
    private RectTransform canvas, navigation, overlay;
    private TMP_Text caption, playback;
    private TMP_FontAsset font;
    private Button nextChoice;
    private bool chinese, digestShown;
    private int phase;
    private float replayStarted;
    private string judgment;

    private Transform page, file, notePad;
    private Quaternion pageHome;
    private Arm lawyer, juror;
    private bool lawyerLayered, lawyerWasPointing;
    private string motionKey;
    private float motionStarted;

    public bool IsWindowOpen => overlay != null;

    public void RecordChoice(string stage, string question, string answer)
    {
        if (!stage.StartsWith("2 / 6", StringComparison.Ordinal) &&
            !stage.StartsWith("4 / 6", StringComparison.Ordinal) &&
            !stage.StartsWith("5 / 6", StringComparison.Ordinal)) return;

        notes.Add(question + "\n→ " + answer);

        if (answer == "請核對原始密錄器" || answer == "Review the original recording")
        {
            notes.Add(L("查核結果：密錄器時間與查獲紀錄相符。員警重複提問後，被告才回答。",
                "Review result: the recording matches the notes. The officer repeated the question before the driver answered."));
            OpenEvidence(1);
        }
    }

    public string OnCue(string stage, string text, bool useChinese)
    {
        chinese = useChinese;
        phase = stage.Length > 0 && char.IsDigit(stage[0]) ? stage[0] - '0' : 0;
        if (!Bind()) return text;

        if (phase == 1)
        {
            notes.Clear();
            Array.Clear(opened, 0, opened.Length);
            digestShown = false;
            judgment = null;
        }

        bool isVerdict = stage.Contains("虛構判決") || stage.Contains("Fictional Judgment");
        if (isVerdict && !digestShown)
        {
            digestShown = true;
            judgment = text;
            OpenNotes();
        }

        return phase == 6 && !isVerdict
            ? L("20:14 的行車影像記下偏離車道，20:18 的密錄器記下反應遲緩，20:55 的採驗與鑑驗資料確認檢體及檢出結果。三份紀錄相互印證。",
                "The 20:14 footage shows lane departures. The 20:18 body camera records delayed replies. The 20:55 sample records connect the lab result to the defendant. The records corroborate one another.")
            : text;
    }

    private bool Bind()
    {
        if (canvas != null) return true;

        Transform ui = transform.Find("Trial UI");
        Transform panel = ui != null ? ui.Find("Dialogue Panel") : null;
        if (panel == null) return false;

        caption = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        nextChoice = panel.Find("Left Choice")?.GetComponent<Button>();
        if (caption == null || nextChoice == null) return false;

        canvas = (RectTransform)ui;
        font = caption.font;

        navigation = Area(canvas, "Case Tools", .60f, .895f, .94f, .962f);
        MakeButton(navigation, "Evidence", L("證物時間軸", "Exhibits"),
            0, 0, .50f, 1, () => OpenEvidence(0));
        MakeButton(navigation, "Notes", L("庭審筆錄", "Hearing Notes"),
            .53f, 0, 1, 1, OpenNotes);

        Transform props = transform.Find("Case Review Props");
        page = props != null ? props.Find("Judgment Page") : null;
        file = props != null ? props.Find("Defense File") : null;
        notePad = transform.Find("Courtroom Ensemble/Jury/Juror 1/Juror Notebook");
        if (page != null) pageHome = page.localRotation;

        lawyer = Arm.Create(transform.Find("Defense Lawyer"));
        juror = Arm.Create(transform.Find("Courtroom Ensemble/Jury/Juror 1"));
        return true;
    }

    private void LateUpdate()
    {
        if (!Bind() || caption == null || nextChoice == null) return;

        navigation.gameObject.SetActive(
            phase >= 2 && nextChoice.interactable && overlay == null);

        if (playback != null)
        {
            float elapsed = Time.unscaledTime - replayStarted;
            playback.text = elapsed < 1f ? L("員警第一次問話", "The officer asks a question")
                : elapsed < 2.25f ? L("員警重複同一個問題", "The officer repeats the question")
                : L("被告在重複問話後回答", "The driver replies after the repeated question");
        }

        string role = caption.text;
        string key = phase + "/" + role;
        if (motionKey != key)
        {
            motionKey = key;
            motionStarted = Time.unscaledTime;
        }

        float t = Time.unscaledTime - motionStarted;
        bool judgeSpeaking = role == "審判長" || role == "Presiding Judge";
        bool defenseSpeaking = role == "辯護律師" || role == "Defense Lawyer";
        bool juryShot = role == "陪審席" || role == "Jury Box";

        if (page != null)
        {
            float turn = phase == 6 && judgeSpeaking
                ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.2f))
                : 0f;
            page.localRotation = pageHome * Quaternion.Euler(-132f * turn, 0, 0);
        }

        bool pointing = phase == 5 && defenseSpeaking && file != null && lawyer != null;
        if (pointing)
        {
            if (!lawyerWasPointing)
            {
                CourtroomPerformance performance = GetComponent<CourtroomPerformance>();
                lawyerLayered = performance != null && performance.isActiveAndEnabled
                    && transform.Find("Defense Lawyer/Imported genSuit") != null;
            }

            float reach = .88f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.8f));
            lawyer.Point(file.position + transform.up * .035f, reach, !lawyerLayered);
        }
        else if (lawyerWasPointing && !lawyerLayered)
        {
            lawyer.Restore();
        }

        lawyerWasPointing = pointing;

        if (juror != null)
        {
            if (juryShot && notePad != null)
            {
                Vector3 penPoint = notePad.position + notePad.right * (.06f * Mathf.Sin(t * 18f))
                    + notePad.up * .045f;
                float reach = .82f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .46f));
                juror.Point(penPoint, reach, true);
            }
            else juror.Restore();
        }
    }

    private void OpenEvidence(int index)
    {
        if (!Bind()) return;
        opened[index] = true;
        RectTransform card = OpenWindow(L("證物時間軸", "Evidence Timeline"));

        for (int i = 0; i < Times.Length; i++)
        {
            int selected = i;
            float x = .055f + i * .305f;
            Button tab = MakeButton(card, "Exhibit " + (i + 1), Times[i] + "  " + Title(i),
                x, .68f, x + .278f, .79f, () => OpenEvidence(selected));

            if (i == index) tab.GetComponent<Image>().color = new Color32(107, 78, 48, 255);
        }

        Label(Area(card, "Evidence Facts", .065f, .42f, .935f, .65f),
            chinese ? FactsZh[index] : FactsEn[index], 32, TextAlignmentOptions.TopLeft);

        if (index == 1)
        {
            Label(Area(card, "Reconstruction Header", .065f, .34f, .92f, .41f),
                L("依紀錄重現問答順序", "Question sequence reconstructed from the record"),
                23, TextAlignmentOptions.Left);
            playback = Label(Area(card, "Record Playback", .065f, .22f, .92f, .33f),
                L("員警第一次問話", "The officer asks a question"), 30, TextAlignmentOptions.Left);
            replayStarted = Time.unscaledTime;

            MakeButton(card, "Replay", L("重播紀錄", "Replay sequence"),
                .065f, .075f, .33f, .17f, () => replayStarted = Time.unscaledTime);
        }
    }

    private void OpenNotes()
    {
        if (!Bind()) return;
        string title = judgment == null ? L("庭審筆錄", "Hearing Notes") : L("庭審回顧", "Hearing Review");
        RectTransform card = OpenWindow(title);
        var record = new List<string>();

        if (judgment != null)
        {
            record.Add(judgment);
            record.Add(L("判決依據：20:14 行車影像、20:18 密錄器、20:55 採驗鑑驗資料。",
                "Evidence cited: 20:14 footage, 20:18 body camera and 20:55 lab records."));
        }

        var inspected = new List<string>();
        for (int i = 0; i < Times.Length; i++)
            if (opened[i]) inspected.Add(Times[i] + " " + Title(i));

        if (inspected.Count > 0)
            record.Add(L("已開啟的證物　", "Exhibits opened: ") + string.Join("、", inspected));

        if (notes.Count > 0) record.AddRange(notes);
        else record.Add(L("你在庭上的選擇會顯示在這裡。", "Your choices in court will appear here."));

        RectTransform viewport = Area(card, "Notes Scroll View", .065f, .10f, .94f, .79f);
        viewport.gameObject.AddComponent<Image>().color = new Color32(255, 255, 255, 1);
        viewport.gameObject.AddComponent<RectMask2D>();

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32;

        RectTransform content = Area(viewport, "Notes Content", 0, 1, 1, 1);
        content.pivot = new Vector2(.5f, 1f);
        TMP_Text text = Label(content, string.Join("\n\n", record), 27, TextAlignmentOptions.TopLeft);
        text.enableAutoSizing = false;
        text.overflowMode = TextOverflowModes.Overflow;

        Canvas.ForceUpdateCanvases();
        float height = text.GetPreferredValues(text.text, viewport.rect.width, Mathf.Infinity).y;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 25);
        scroll.content = content;
        scroll.verticalNormalizedPosition = 1f;
    }

    private RectTransform OpenWindow(string title)
    {
        CloseWindow();
        overlay = Area(canvas, "Case Review Window", 0, 0, 1, 1);
        overlay.gameObject.AddComponent<Image>().color = new Color32(7, 8, 11, 210);

        RectTransform card = Area(overlay, "Case Card", .10f, .135f, .90f, .91f);
        card.gameObject.AddComponent<Image>().color = new Color32(26, 29, 38, 255);

        Label(Area(card, "Title", .055f, .83f, .72f, .96f),
            title, 35, TextAlignmentOptions.Left).color = new Color32(232, 190, 129, 255);
        Button close = MakeButton(card, "Close", L("返回法庭", "Back to Court"),
            .75f, .84f, .94f, .945f, CloseWindow);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(close.gameObject);
        return card;
    }

    private void CloseWindow()
    {
        if (overlay != null)
        {
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);

            if (EventSystem.current != null && nextChoice != null &&
                nextChoice.isActiveAndEnabled && nextChoice.interactable)
                EventSystem.current.SetSelectedGameObject(nextChoice.gameObject);
        }

        overlay = null;
        playback = null;
    }

    private void OnDisable()
    {
        CloseWindow();
        if (navigation != null) navigation.gameObject.SetActive(false);
        if (page != null) page.localRotation = pageHome;
        if (lawyerWasPointing && !lawyerLayered) lawyer?.Restore();
        juror?.Restore();
    }

    private string L(string zh, string en) => chinese ? zh : en;
    private string Title(int i) => chinese ? TitlesZh[i] : TitlesEn[i];

    private Button MakeButton(Transform parent, string name, string text,
        float x1, float y1, float x2, float y2, Action click)
    {
        RectTransform rect = Area(parent, name, x1, y1, x2, y2);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(55, 61, 75, 255);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => click());
        Label(Area(rect, "Label", .035f, .05f, .965f, .95f), text, 25, TextAlignmentOptions.Center);
        return button;
    }

    private TMP_Text Label(RectTransform rect, string text, float size, TextAlignmentOptions align)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.fontSizeMin = size * .7f;
        label.fontSizeMax = size;
        label.enableAutoSizing = true;
        label.alignment = align;
        label.color = new Color32(249, 242, 231, 255);
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Area(
        Transform parent, string name, float x1, float y1, float x2, float y2)
    {
        return CourtroomStandalone.Area(parent, name, x1, y1, x2, y2);
    }

    private sealed class Arm
    {
        private readonly Transform upper, elbow, hand;
        private readonly Quaternion upperRest, elbowRest;

        private Arm(Transform upper, Transform elbow, Transform hand)
        {
            this.upper = upper;
            this.elbow = elbow;
            this.hand = hand;
            upperRest = upper.localRotation;
            elbowRest = elbow.localRotation;
        }

        public static Arm Create(Transform actor)
        {
            if (actor == null) return null;
            Transform[] bones = actor.GetComponentsInChildren<Transform>(true);
            Transform upper = Array.Find(bones, part => part.name == "genSuit_RightArm");
            Transform fore = Array.Find(bones, part => part.name == "genSuit_RightForeArm");
            Transform hand = Array.Find(bones, part => part.name == "genSuit_RightHand");
            return upper == null || fore == null || hand == null ? null : new Arm(upper, fore, hand);
        }

        public void Restore()
        {
            if (upper != null) upper.localRotation = upperRest;
            if (elbow != null) elbow.localRotation = elbowRest;
        }

        public void Point(Vector3 target, float alpha, bool startFromRest)
        {
            if (startFromRest) Restore();
            if (alpha <= 0f || upper == null || elbow == null || hand == null) return;

            Vector3 line = target - upper.position;
            float a = Vector3.Distance(upper.position, elbow.position);
            float b = Vector3.Distance(elbow.position, hand.position);
            if (a < .001f || b < .001f || line.sqrMagnitude < .0001f) return;

            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            Vector3 axis = line.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(elbow.position - upper.position, axis);
            if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(Vector3.down, axis);
            if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(Vector3.right, axis);

            float along = (a * a - b * b + d * d) / (2f * d);
            Vector3 elbowTarget = upper.position + axis * along
                + bend.normalized * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));

            Quaternion upperGoal = Quaternion.FromToRotation(
                elbow.position - upper.position, elbowTarget - upper.position) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, upperGoal, alpha);

            Quaternion elbowGoal = Quaternion.FromToRotation(hand.position - elbow.position,
                upper.position + axis * d - elbow.position) * elbow.rotation;
            elbow.rotation = Quaternion.Slerp(elbow.rotation, elbowGoal, alpha);
        }
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Add Evidence and Hearing Review")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null) return;

        Scene scene = SceneManager.GetActiveScene();
        CourtroomStandalone court = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out court)) break;

        if (court == null)
        {
            Debug.LogError("請先開啟含 Standalone Courtroom 的場景。");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Evidence and Hearing Review");

        if (!court.TryGetComponent<CourtroomReview>(out _))
            Undo.AddComponent<CourtroomReview>(court.gameObject);

        Material wood = court.transform.Find("Woodwork/Judge Counter")
            ?.GetComponent<Renderer>()?.sharedMaterial;
        if (wood != null)
        {
            const string path = "Assets/CourtroomReviewPaper.mat";
            Material paper = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (paper == null)
            {
                paper = new Material(wood.shader) { name = "Courtroom Review Paper" };
                string color = paper.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                if (paper.HasProperty(color)) paper.SetColor(color, new Color32(229, 217, 190, 255));
                AssetDatabase.CreateAsset(paper, AssetDatabase.GenerateUniqueAssetPath(path));
            }

            if (court.transform.Find("Case Review Props") == null)
            {
                Transform props = MakeGroup(court.transform, "Case Review Props", Vector3.zero);
                Transform page = MakeGroup(props, "Judgment Page", new Vector3(-.32f, 1.761f, 5.15f));
                MakePaper(page, "Page", paper, new Vector3(0, .003f, .16f), new Vector3(.28f, .006f, .32f));
                MakePaper(props, "Defense File", paper,
                    new Vector3(-2.47f, .907f, .51f), new Vector3(.24f, .015f, .28f));
                Undo.RegisterCreatedObjectUndo(props.gameObject, "Create Legal Papers");
            }

            Transform juror = court.transform.Find("Courtroom Ensemble/Jury/Juror 1");
            if (juror != null && juror.Find("Juror Notebook") == null)
            {
                Transform book = MakePaper(juror, "Juror Notebook", paper,
                    new Vector3(.01f, .58f, -.29f), new Vector3(.21f, .017f, .24f));
                Undo.RegisterCreatedObjectUndo(book.gameObject, "Add Juror Notebook");
            }
        }

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = court.gameObject;
    }

    private static Transform MakeGroup(Transform parent, string name, Vector3 position)
    {
        Transform item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    private static Transform MakePaper(Transform parent, string name, Material material,
        Vector3 position, Vector3 size)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        item.GetComponent<Renderer>().sharedMaterial = material;
        DestroyImmediate(item.GetComponent<Collider>());
        return item.transform;
    }
#endif
}