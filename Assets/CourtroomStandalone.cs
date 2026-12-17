using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.Video;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DisallowMultipleComponent]
public sealed class CourtroomStandalone : MonoBehaviour
{
    [SerializeField] private Font chineseFont;
    [SerializeField] private GameObject judgeModel;
    [SerializeField] private GameObject lawyerModel;
    [SerializeField] private Material woodMaterial;
    [SerializeField] private Material floorMaterial;

    [Header("新聞片段")]
    [SerializeField] private VideoClip familyStatementClip;
    [SerializeField, Range(0f, 1f)] private float familyVideoVolume = .8f;

    [SerializeField, HideInInspector] private Camera trialCamera;
    [SerializeField, HideInInspector] private Transform judge;
    [SerializeField, HideInInspector] private Transform lawyer;

    private readonly Hearing hearing = new Hearing();
    private Font systemFont;
    private TMP_FontAsset courtTextFont;
    private bool chinese;
    private TMP_Text speaker, progress, dialogue, leftText, rightText;
    private Button left, right;
    private Canvas trialCanvas;

    private VideoPlayer familyPlayer;
    private RectTransform videoPanel;
    private RawImage videoPicture;
    private AspectRatioFitter videoAspect;
    private float videoPrepareDeadline;

    private void Start()
    {
        if (trialCamera == null || judge == null || lawyer == null)
        {
            Debug.LogError("請先執行 Tools → Standalone Courtroom → Build Scene。", this);
            return;
        }

        foreach (Camera camera in Camera.allCameras)
        {
            if (camera != trialCamera && camera.targetTexture == null &&
                camera.targetDisplay == trialCamera.targetDisplay)
                camera.enabled = false;
        }

        trialCamera.enabled = true;
        trialCamera.transform.LookAt(judge.TransformPoint(new Vector3(0, 1.63f, 0)));

        ReplaceFigure(judge, judgeModel);
        ReplaceFigure(lawyer, lawyerModel);
        ApplyMaterials();

        Font source = SelectFont();
        courtTextFont = TMP_FontAsset.CreateFontAsset(source, 90, 9,
            GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);

        if (courtTextFont == null)
        {
            Debug.LogError("請匯入 TMP Essential Resources，並設定 Chinese Font。", this);
            return;
        }

        if (!PrepareInput()) return;
        CreateUI();
        Refresh();
    }

    private Font SelectFont()
    {
        Font font = chineseFont;
        if (font == null || !font.HasCharacter('審'))
        {
            string[] installed = Font.GetOSInstalledFontNames();
            string[] candidates = { "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC" };

            foreach (string name in candidates)
            {
                if (System.Array.IndexOf(installed, name) < 0) continue;
                Font candidate = Font.CreateDynamicFontFromOSFont(name, 48);
                if (candidate == null) continue;

                if (candidate.HasCharacter('審'))
                {
                    font = systemFont = candidate;
                    break;
                }

                Destroy(candidate);
            }
        }

        chinese = font != null && font.HasCharacter('審');
        return chinese ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private bool PrepareInput()
    {
        EventSystem input = EventSystem.current;
        if (input == null)
        {
            input = new GameObject("Courtroom Event System", typeof(EventSystem))
                .GetComponent<EventSystem>();
            input.transform.SetParent(transform, false);
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var type = System.Type.GetType(
            "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (type == null)
        {
            Debug.LogError("請先在 Package Manager 安裝 Input System。", this);
            return false;
        }

        var legacy = input.GetComponent<StandaloneInputModule>();
        if (legacy != null) legacy.enabled = false;

        var module = input.GetComponent(type) as Behaviour;
        if (module == null)
        {
            module = (Behaviour)input.gameObject.AddComponent(type);
            type.GetMethod("AssignDefaultActions", System.Type.EmptyTypes)?.Invoke(module, null);
        }

        module.enabled = true;
#else
        if (input.GetComponent<BaseInputModule>() == null)
            input.gameObject.AddComponent<StandaloneInputModule>();
#endif
        return true;
    }

    private void LateUpdate()
    {
        if (dialogue == null) return;

        Transform person = hearing.FocusLawyer ? lawyer : judge;
        Vector3 target = person.TransformPoint(new Vector3(0, 1.63f, 0));
        Quaternion look = Quaternion.LookRotation(target - trialCamera.transform.position);
        trialCamera.transform.rotation = Quaternion.Slerp(
            trialCamera.transform.rotation, look, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
    }

    private void OnDestroy()
    {
        ReleaseVideo();
        if (courtTextFont != null)
        {
            foreach (Texture2D atlas in courtTextFont.atlasTextures)
                if (atlas != null) Destroy(atlas);

            Destroy(courtTextFont.material);
            Destroy(courtTextFont);
        }

        if (systemFont != null) Destroy(systemFont);
    }

    private static void ReplaceFigure(Transform person, GameObject prefab)
    {
        if (prefab == null) return;

        GameObject model = Instantiate(prefab, person, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0, 180, 0);

        Renderer[] parts = model.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0)
        {
            Destroy(model);
            return;
        }

        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);

        if (bounds.size.y > .01f)
        {
            float scale = 1.76f / bounds.size.y;
            model.transform.localScale *= scale;
            model.transform.position += Vector3.up * ((person.position.y - bounds.min.y) * scale);
        }

        Transform figure = person.Find("Default Figure");
        if (figure != null) figure.gameObject.SetActive(false);
    }

    private void ApplyMaterials()
    {
        Renderer floor = transform.Find("Room/Floor")?.GetComponent<Renderer>();
        if (floorMaterial != null && floor != null) floor.sharedMaterial = floorMaterial;

        Transform wood = transform.Find("Woodwork");
        if (woodMaterial != null && wood != null)
        {
            foreach (Renderer surface in wood.GetComponentsInChildren<Renderer>())
                surface.sharedMaterial = woodMaterial;
        }
    }

    private void CreateUI()
    {
        RectTransform root = Area(transform, "Trial UI", 0, 0, 1, 1);
        trialCanvas = root.gameObject.AddComponent<Canvas>();
        trialCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        trialCanvas.sortingOrder = 20;

        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.gameObject.AddComponent<GraphicRaycaster>();

        RectTransform panel = Area(root, "Dialogue Panel", .065f, .045f, .935f, .36f);
        Color gold = new Color32(232, 186, 120, 255);
        Fill(panel, new Color32(21, 24, 31, 247));
        Fill(Area(panel, "Gold Edge", 0, .983f, 1, 1), gold);
        Fill(Area(panel, "Divider", .04f, .75f, .96f, .755f), new Color32(78, 77, 82, 255));

        speaker = Label(Area(panel, "Speaker", .04f, .77f, .65f, .95f),
            26, TextAlignmentOptions.Left);
        speaker.color = gold;
        progress = Label(Area(panel, "Progress", .65f, .77f, .96f, .95f),
            23, TextAlignmentOptions.Right);
        dialogue = Label(Area(panel, "Dialogue", .04f, .33f, .96f, .74f),
            36, TextAlignmentOptions.Left);

        left = CreateButton(panel, "Left Choice", .04f, .49f, out leftText);
        right = CreateButton(panel, "Right Choice", .51f, .96f, out rightText);
        left.onClick.AddListener(() => Choose(0));
        right.onClick.AddListener(() => Choose(1));
    }

    private void Choose(int choice)
    {
        if (TryGetComponent(out CourtroomReview review) && review.isActiveAndEnabled)
        {
            if (review.IsWindowOpen) return;
            if (right.gameObject.activeSelf)
                review.RecordChoice(progress.text, dialogue.text,
                    choice == 0 ? leftText.text : rightText.text);
        }

        if (familyPlayer != null)
        {
            if (choice == 1) FinishVideo(true);
            return;
        }

        if (hearing.IsNews && familyStatementClip != null && choice == 0)
        {
            PlayNews();
            return;
        }

        hearing.Advance(choice);
        Refresh();
    }

    private void PlayNews()
    {
        left.interactable = false;
        rightText.text = chinese ? "跳過新聞片段" : "Skip news clip";
        progress.text = chinese ? "新聞片段準備中" : "Loading news clip";

        if (EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == left.gameObject)
            EventSystem.current.SetSelectedGameObject(right.gameObject);

        videoPanel = Area(trialCanvas.transform, "News Clip", .10f, .39f, .90f, .96f);
        Fill(videoPanel, new Color32(16, 17, 21, 255));
        RectTransform screen = Area(videoPanel, "Video Picture", 0, 0, 1, 1);

        videoAspect = screen.gameObject.AddComponent<AspectRatioFitter>();
        videoAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        videoAspect.aspectRatio = 16f / 9f;

        videoPicture = screen.gameObject.AddComponent<RawImage>();
        videoPicture.raycastTarget = false;
        videoPicture.enabled = false;

        familyPlayer = videoPanel.gameObject.AddComponent<VideoPlayer>();
        familyPlayer.playOnAwake = false;
        familyPlayer.source = VideoSource.VideoClip;
        familyPlayer.clip = familyStatementClip;
        familyPlayer.renderMode = VideoRenderMode.APIOnly;
        familyPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
        familyPlayer.isLooping = false;
        familyPlayer.prepareCompleted += VideoPrepared;
        familyPlayer.loopPointReached += VideoEnded;
        familyPlayer.errorReceived += VideoFailed;
        videoPrepareDeadline = Time.realtimeSinceStartup + 12f;
        familyPlayer.Prepare();
    }

    private void Update()
    {
        if (familyPlayer == null) return;
        if (!familyPlayer.isPrepared && Time.realtimeSinceStartup > videoPrepareDeadline)
        {
            VideoFailed(familyPlayer, "影片準備逾時。");
            return;
        }

        if (!videoPicture.enabled && familyPlayer.texture != null)
        {
            videoPicture.texture = familyPlayer.texture;
            videoPicture.enabled = true;
        }
    }

    private void VideoPrepared(VideoPlayer source)
    {
        if (source.width > 0 && source.height > 0)
            videoAspect.aspectRatio = (float)source.width / source.height;
        if (source.audioTrackCount > 0)
            source.SetDirectAudioVolume(0, familyVideoVolume);

        progress.text = hearing.GetCue(chinese).Progress;
        source.Play();
    }

    private void VideoEnded(VideoPlayer source) => FinishVideo(true);

    private void VideoFailed(VideoPlayer source, string error)
    {
        Debug.LogWarning("庭審影片播放失敗：" + error, this);
        FinishVideo(false);
    }

    private void FinishVideo(bool advance)
    {
        ReleaseVideo();
        left.interactable = true;
        if (advance) hearing.Advance(0);
        Refresh();
        if (!advance) progress.text = chinese ? "影片無法播放" : "Video unavailable";
    }

    private void OnDisable()
    {
        if (familyPlayer == null) return;
        ReleaseVideo();
        if (left == null || right == null) return;
        left.interactable = true;
        Refresh();
    }

    private void ReleaseVideo()
    {
        if (familyPlayer != null)
        {
            familyPlayer.prepareCompleted -= VideoPrepared;
            familyPlayer.loopPointReached -= VideoEnded;
            familyPlayer.errorReceived -= VideoFailed;
            familyPlayer.Stop();
            familyPlayer = null;
        }

        if (videoPanel != null)
        {
            videoPanel.gameObject.SetActive(false);
            Destroy(videoPanel.gameObject);
            videoPanel = null;
        }
    }

    private void Refresh()
    {
        Hearing.Cue cue = hearing.GetCue(chinese);
        speaker.text = cue.Speaker;
        progress.text = cue.Progress;
        dialogue.text = cue.Text;

        bool offerVideo = hearing.IsNews && familyStatementClip != null;
        leftText.text = offerVideo ? (chinese ? "播放新聞片段" : "Play news clip") : cue.Left;
        string second = offerVideo
            ? (chinese ? "直接進入訊問" : "Proceed to questioning")
            : cue.Right;

        bool twoChoices = second != null;
        if (twoChoices) rightText.text = second;
        else if (EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == right.gameObject)
            EventSystem.current.SetSelectedGameObject(left.gameObject);

        right.gameObject.SetActive(twoChoices);
        ((RectTransform)left.transform).anchorMax = new Vector2(twoChoices ? .49f : .96f, .29f);

        if (TryGetComponent(out CourtroomReview review) && review.isActiveAndEnabled)
            dialogue.text = review.OnCue(progress.text, dialogue.text, chinese);
    }

    private Button CreateButton(Transform parent, string name, float min, float max, out TMP_Text text)
    {
        RectTransform edge = Area(parent, name, min, .085f, max, .29f);
        Fill(edge, new Color32(124, 105, 81, 255));

        RectTransform surface = Area(edge, "Surface", 0, 0, 1, 1);
        surface.offsetMin = Vector2.one;
        surface.offsetMax = -Vector2.one;
        Image image = Fill(surface, Color.white);
        image.raycastTarget = true;

        Button button = edge.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(43, 47, 57, 255);
        colors.highlightedColor = colors.selectedColor = new Color32(99, 74, 50, 255);
        colors.pressedColor = new Color32(73, 54, 37, 255);
        button.colors = colors;

        text = Label(Area(surface, "Text", .04f, .02f, .96f, .98f),
            27, TextAlignmentOptions.Center);
        return button;
    }

    private TMP_Text Label(RectTransform rect, float size, TextAlignmentOptions align)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = courtTextFont;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * .70f;
        text.fontSizeMax = size;
        text.alignment = align;
        text.color = new Color32(250, 244, 232, 255);
        text.raycastTarget = false;
        return text;
    }

    private static Image Fill(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RectTransform Area(
        Transform parent, string name, float x1, float y1, float x2, float y2)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x1, y1);
        rect.anchorMax = new Vector2(x2, y2);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private sealed class Hearing
    {
        private enum Phase
        {
            Opening, Charges, Rights, EvidenceChoice, FirstEvidence, SecondEvidence,
            OfficerRecord, News, UseQuestion, UseReply, LaneQuestion, LaneReply,
            RecordQuestion, RecordReply, Impact, Prosecution, Defense,
            Closing, ClosingReply, Reasons, Verdict
        }

        public readonly struct Cue
        {
            public readonly string Speaker, Progress, Text, Left, Right;

            public Cue(string speaker, string progress, string text, string left, string right = null)
            {
                Speaker = speaker;
                Progress = progress;
                Text = text;
                Left = left;
                Right = right;
            }
        }

        private Phase phase;
        private bool reportFirst, answeredUse, noticedLane, requestedReview, madeClosing;
        public bool IsNews => phase == Phase.News;
        public bool FocusLawyer => phase == Phase.Defense;

        public void Advance(int choice)
        {
            switch (phase)
            {
                case Phase.EvidenceChoice: reportFirst = choice == 1; break;
                case Phase.UseQuestion: answeredUse = choice == 0; break;
                case Phase.LaneQuestion: noticedLane = choice == 0; break;
                case Phase.RecordQuestion: requestedReview = choice == 0; break;
                case Phase.Closing: madeClosing = choice == 0; break;
                case Phase.Verdict:
                    phase = Phase.Opening;
                    reportFirst = answeredUse = noticedLane = requestedReview = madeClosing = false;
                    return;
            }

            phase = (Phase)((int)phase + 1);
        }

        public Cue GetCue(bool chinese)
        {
            string L(string zh, string en) => chinese ? zh : en;
            string judge = L("審判長", "Presiding Judge");
            string prosecutor = L("檢察官", "Prosecutor");
            string defense = L("辯護律師", "Defense Lawyer");
            string next = L("繼續", "Continue");
            string opening = L("1 / 6　開庭", "1 / 6  Opening");
            string evidence = L("2 / 6　證據調查", "2 / 6  Evidence");
            string question = L("4 / 6　被告訊問", "4 / 6  Questioning");
            string closing = L("5 / 6　辯論與陳述", "5 / 6  Closing");
            string verdict = L("6 / 6　宣判", "6 / 6  Judgment");

            switch (phase)
            {
                case Phase.Opening:
                    return new Cue(judge, opening,
                        L("現在開庭。本案是不能安全駕駛案件。請檢察官陳述起訴要旨。",
                          "Court is in session. Prosecutor, please summarize the impaired-driving charge."), next);
                case Phase.Charges:
                    return new Cue(prosecutor, opening,
                        L("檢方主張，被告駕車時受毒品影響，多次偏離車道後與另一輛車碰撞。檢方提出行車影像、密錄器及鑑驗報告。",
                          "The prosecution alleges impaired driving, repeated lane departures and a collision. We submit driving footage, a body camera recording and a lab report."), next);
                case Phase.Rights:
                    return new Cue(judge, opening,
                        L("被告，你可以保持緘默、選任辯護人，也可以請求調查對你有利的證據。",
                          "You may remain silent, choose counsel and request the examination of favorable evidence."),
                        L("我明白", "I understand"));
                case Phase.EvidenceChoice:
                    return new Cue(judge, evidence,
                        L("先調查行車影像與鑑驗報告，再核對查獲紀錄。你想先聽哪份摘要？",
                          "Which summary would you like to review first?"),
                        L("先聽行車影像", "Driving footage"), L("先聽鑑驗報告", "Lab report"));
                case Phase.FirstEvidence:
                case Phase.SecondEvidence:
                    bool report = phase == Phase.FirstEvidence ? reportFirst : !reportFirst;
                    return new Cue(judge, evidence, report
                        ? L("證物 B｜20:55 採驗。採樣單、封條與報告的檢體編號一致。報告記載檢出起訴所指物質。",
                            "Exhibit B: The 20:55 sample ID matches the form, seal and report. The lab detected the substance named in the charge.")
                        : L("證物 A｜20:14 行車影像顯示車輛兩度偏離車道後碰撞。影像時間與事故紀錄相符。",
                            "Exhibit A: At 20:14, the vehicle leaves its lane twice before the collision. The timestamp matches the incident record."),
                        phase == Phase.FirstEvidence ? L("聽取另一份證物", "Review other exhibit") : next);
                case Phase.OfficerRecord:
                    return new Cue(judge, evidence,
                        L("證物 C｜20:18 密錄器辨認出駕駛人。員警重複問話後，被告才回答。",
                          "Exhibit C: The 20:18 recording identifies the driver and shows that the officer repeated the question before the reply."), next);
                case Phase.News:
                    return new Cue(L("新聞片段", "News Clip"), L("3 / 6　案件背景", "3 / 6  Case Background"),
                        L("這段新聞呈現事故背景。判決依據是庭上調查的卷證。",
                          "This news clip supplies context. The verdict rests on the evidence examined in court."),
                        L("進入被告訊問", "Proceed to questioning"));
                case Phase.UseQuestion:
                    return new Cue(judge, question,
                        L("出發前，你是否使用過起訴所指的物質？你也可以保持緘默。",
                          "Did you use the substance named in the charge before driving? You may remain silent."),
                        L("出發前有使用", "Yes, before driving"), L("我保持緘默", "I remain silent"));
                case Phase.UseReply:
                    return new Cue(judge, question, answeredUse
                        ? L("書記官，記錄被告的答覆。本庭接著核對行車紀錄。",
                            "Clerk, record the response. The court will review the driving record.")
                        : L("書記官，記錄被告行使緘默權。接下來核對行車紀錄。",
                            "Clerk, record that the defendant remained silent. The court will review the driving record."), next);
                case Phase.LaneQuestion:
                    return new Cue(judge, question,
                        L("證物 A 記載車輛在 20:14 兩度偏離車道。當時你有察覺車身偏移嗎？",
                          "Exhibit A records two lane departures at 20:14. Did you notice the movement?"),
                        L("有，當時有察覺", "Yes, I noticed"), L("當時沒有察覺", "I did not notice"));
                case Phase.LaneReply:
                    return new Cue(judge, question, noticedLane
                        ? L("已記錄你當時察覺偏移。接著核對停車後的紀錄。", "Your awareness is recorded. We will review the stop.")
                        : L("已記錄你當時沒有察覺。本庭仍會審查影像。", "Your answer is recorded. The court will still review the footage."), next);
                case Phase.RecordQuestion:
                    return new Cue(judge, question,
                        L("員警記載同一個問題問了兩次，你才回答。對這段查獲紀錄，你有沒有要補充或請求核對的地方？",
                          "The officer reports repeating a question before you answered. Do you want the court to check that account?"),
                        L("請核對原始密錄器", "Review the original recording"), L("我沒有補充", "I have nothing to add"));
                case Phase.RecordReply:
                    return new Cue(judge, question, requestedReview
                        ? L("本庭已核對原始錄影。時間相符，片段有重複問話及較慢的回答。",
                            "The original recording matches the incident notes and shows a repeated question followed by a delayed reply.")
                        : L("已記錄你的意見。本庭將把影像與查獲紀錄一併審查。",
                            "Your response is recorded. The court will consider the footage alongside the notes."), next);
                case Phase.Impact:
                    return new Cue(L("書記官 · 代讀", "Court Clerk"), closing,
                        L("被害人書面陳述：「碰撞後車子送修，我改搭別的交通工具上班，接送家人也得重新安排。」",
                          "Written statement: After the collision my car needed repairs, changing my commute and my family's arrangements."), next);
                case Phase.Prosecution:
                    return new Cue(prosecutor, closing,
                        L("檢方認為，行車偏移、到場反應和鑑驗結果彼此印證，足以認定被告當時無法安全駕駛。",
                          "The prosecution submits that the driving, the observed responses and lab findings establish impairment together."), next);
                case Phase.Defense:
                    return new Cue(defense, closing,
                        L("請分別審查鑑驗結果與駕駛當下的狀況，並在量刑時審酌事故的實際影響。",
                          "The defense asks the court to consider the lab result separately from the condition at the wheel, and consider the actual impact at sentencing."), next);
                case Phase.Closing:
                    return new Cue(judge, closing,
                        L("在本庭宣示辯論終結前，被告還有最後要陳述的話嗎？",
                          "Before closing the hearing, do you have a final statement?"),
                        L("我理解事故造成的影響", "I understand the impact"), L("沒有其他陳述", "No further statement"));
                case Phase.ClosingReply:
                    return new Cue(judge, closing, madeClosing
                        ? L("書記官已記錄你的陳述。本庭宣示辯論終結。", "Your statement is recorded. The hearing is closed.")
                        : L("書記官已記錄你沒有補充。本庭宣示辯論終結。", "The record reflects that you had nothing to add. The hearing is closed."),
                        L("進入宣判", "Proceed to judgment"));
                case Phase.Reasons:
                    return new Cue(judge, verdict,
                        L("行車影像、密錄器與鑑驗結果互相印證。本庭認定被告駕車時不能安全駕駛。",
                          "The footage, body camera record and lab results corroborate one another. The court finds unsafe driving due to impairment."),
                        L("聽取主文", "Hear the verdict"));
                default:
                    return new Cue(judge, L("6 / 6　虛構判決", "6 / 6  Fictional Judgment"),
                        L("主文：依刑法第 185 條之 3 第 2 項第 2 款，被告犯不能安全駕駛罪，處有期徒刑六月。",
                          "Guilty under the impaired-driving provision. Sentence: six months of imprisonment."),
                        L("重新開始", "Restart"));
            }
        }
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Build Scene")]
    private static void BuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null) return;

        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject item in scene.GetRootGameObjects())
        {
            if (item.GetComponent<CourtroomStandalone>() == null) continue;
            Selection.activeGameObject = item;
            return;
        }

        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        string pipelineName = pipeline == null ? "BuiltIn" : pipeline.GetType().Name;
        bool hdrp = pipelineName == "HDRenderPipelineAsset";
        Shader shader = Shader.Find(pipeline == null ? "Standard" :
            hdrp ? "HDRP/Lit" : "Universal Render Pipeline/Lit");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError("無法載入法庭材質的 Shader。");
            return;
        }

        Material oak = SceneMaterial(shader, pipelineName, "Oak", 153, 95, 58);
        Material walnut = SceneMaterial(shader, pipelineName, "Walnut", 96, 55, 38);
        Material wall = SceneMaterial(shader, pipelineName, "Plaster", 215, 203, 181);
        Material stone = SceneMaterial(shader, pipelineName, "Stone", 160, 147, 127);
        Material red = SceneMaterial(shader, pipelineName, "Carpet", 111, 40, 53);
        Material gold = SceneMaterial(shader, pipelineName, "Brass", 190, 145, 75);
        Material cream = SceneMaterial(shader, pipelineName, "Ivory", 244, 234, 213);
        Material robe = SceneMaterial(shader, pipelineName, "Robe", 35, 35, 43);
        Material suit = SceneMaterial(shader, pipelineName, "Suit", 51, 61, 78);
        Material skin = SceneMaterial(shader, pipelineName, "Skin", 193, 141, 109);

        var root = new GameObject("Standalone Courtroom");
        var trial = root.AddComponent<CourtroomStandalone>();
        Transform room = Group(root.transform, "Room", Vector3.zero);
        Transform wood = Group(root.transform, "Woodwork", Vector3.zero);

        Box(room, "Floor", stone, 0, -.12f, 0, 13, .24f, 16);
        Box(room, "Carpet", red, 0, .015f, -2.35f, 1.7f, .03f, 10.4f);
        Box(room, "Ceiling", wall, 0, 4.85f, 0, 13, .25f, 16);
        Box(room, "Front Wall", wall, 0, 2.4f, 7.9f, 13, 4.8f, .2f);
        Box(room, "Rear Wall", wall, 0, 2.4f, -7.9f, 13, 4.8f, .2f);
        Box(wood, "Front Paneling", walnut, 0, .73f, 7.74f, 12.6f, 1.46f, .15f);
        Box(wood, "Platform", oak, 0, .22f, 5.4f, 8.4f, .44f, 4.2f);
        Box(wood, "Step", oak, 0, .11f, 3.05f, 2.8f, .22f, .5f);
        Box(wood, "Judge Bench", walnut, 0, 1.05f, 5.05f, 5.25f, 1.22f, .72f);
        Box(wood, "Judge Counter", oak, 0, 1.69f, 5.05f, 5.55f, .13f, 1.02f);

        for (int i = -2; i <= 2; i++)
            Box(wood, "Bench Panel", oak, i * 1.01f, 1.04f, 4.66f, .84f, .80f, .07f);

        Box(wood, "Emblem Plaque", walnut, 0, 3.42f, 7.71f, 2.2f, 1.25f, .13f);
        Box(room, "Scales Post", gold, 0, 3.42f, 7.60f, .08f, .83f, .06f);
        Box(room, "Scales Beam", gold, 0, 3.65f, 7.60f, 1.53f, .07f, .06f);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 3.6f;

            Box(room, "Side Wall", wall, side * 6.4f, 2.4f, 0, .2f, 4.8f, 15.8f);
            Box(wood, "Baseboard", walnut, side * 6.26f, .58f, 0, .11f, 1.16f, 15.6f);
            Box(wood, "Ceiling Beam", walnut, side * 3.3f, 4.62f, 0, .18f, .27f, 15.6f);
            Box(room, "Scale Hanger", gold, side * .61f, 3.47f, 7.60f, .04f, .32f, .06f);
            Box(room, "Scale Pan", gold, side * .61f, 3.29f, 7.60f, .44f, .08f, .06f);

            Desk(wood, "Counsel Table", oak, walnut, x, .25f, 2.7f);
            Box(wood, "Gallery Rail", walnut, x, .9f, -2.4f, 4.7f, .14f, .18f);

            for (int i = -2; i <= 2; i++)
                Box(wood, "Rail Post", oak, x + i * 1.08f, .43f, -2.4f, .14f, .86f, .14f);

            for (int row = 0; row < 3; row++)
            {
                float z = -3.5f - row * 1.35f;
                Box(wood, "Bench Seat", oak, x, .46f, z, 4.4f, .13f, .57f);
                Box(wood, "Bench Back", walnut, x, .78f, z - .25f, 4.4f, .55f, .13f);
                Box(wood, "Bench Foot", walnut, x, .20f, z, 3.9f, .40f, .28f);
            }
        }

        Desk(wood, "Witness Stand", oak, walnut, 4.7f, 2.65f, 1.5f);
        Desk(wood, "Clerk Desk", oak, walnut, -4.7f, 2.65f, 1.65f);

        for (int z = -5; z <= 5; z += 5)
        {
            Box(wood, "Cross Beam", walnut, 0, 4.64f, z, 12.5f, .22f, .18f);
            Box(room, "Ceiling Fixture", cream, 0, 4.56f, z + 1.4f, 1.48f, .12f, .61f);
            Light fixture = Group(room, "Ceiling Light", new Vector3(0, 4.38f, z + 1.4f))
                .gameObject.AddComponent<Light>();
            fixture.type = LightType.Point;
            fixture.range = 10f;
            fixture.intensity = hdrp ? 1200f : 2.2f;
            fixture.color = new Color(1, .93f, .84f);
        }

        trial.judge = Figure(root.transform, "Judge", new Vector3(0, .44f, 5.98f), robe, skin, cream);
        trial.lawyer = Figure(root.transform, "Defense Lawyer",
            new Vector3(-2.05f, 0, .95f), suit, skin, cream);
        trial.lawyer.localRotation = Quaternion.Euler(0, -23, 0);

        Spot(room, "Judge Face Light", new Vector3(.5f, 3.15f, 3.25f), trial.judge, hdrp);
        Spot(room, "Lawyer Face Light", new Vector3(-2.1f, 3.05f, -1.75f), trial.lawyer, hdrp);

        Camera camera = Group(root.transform, "Trial Camera", new Vector3(.05f, 2.24f, -3.85f))
            .gameObject.AddComponent<Camera>();
        trial.trialCamera = camera;
        camera.fieldOfView = 47f;
        camera.nearClipPlane = .08f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 24, 30, 255);
        camera.enabled = false;
        camera.transform.LookAt(trial.judge.TransformPoint(new Vector3(0, 1.63f, 0)));

        Undo.RegisterCreatedObjectUndo(root, "Build Standalone Courtroom");
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
    }

    private static void Desk(Transform parent, string name, Material top, Material wood,
        float x, float z, float width)
    {
        Transform desk = Group(parent, name, new Vector3(x, 0, z));
        Box(desk, "Top", top, 0, .84f, 0, width, .12f, .92f);
        Box(desk, "Front", wood, 0, .48f, -.36f, width - .17f, .59f, .11f);

        for (int side = -1; side <= 1; side += 2)
            Box(desk, "Support", wood, side * (width / 2 - .13f),
                .39f, 0, .15f, .78f, .72f);
    }

    private static Transform Figure(Transform parent, string name, Vector3 point,
        Material clothes, Material skin, Material shirt)
    {
        Transform person = Group(parent, name, point);
        Transform mesh = Group(person, "Default Figure", Vector3.zero);

        Box(mesh, "Torso", clothes, 0, 1.13f, 0, .45f, .66f, .27f, PrimitiveType.Sphere);
        Box(mesh, "Shirt", shirt, 0, 1.34f, -.13f, .18f, .21f, .065f, PrimitiveType.Sphere);
        Box(mesh, "Head", skin, 0, 1.62f, -.015f, .225f, .28f, .225f, PrimitiveType.Sphere);
        Box(mesh, "Hair", clothes, 0, 1.72f, .025f, .23f, .15f, .19f, PrimitiveType.Sphere);
        Box(mesh, "Nose", skin, 0, 1.61f, -.124f, .045f, .06f, .05f, PrimitiveType.Sphere);

        for (int side = -1; side <= 1; side += 2)
        {
            Box(mesh, "Eye", clothes, side * .052f, 1.645f, -.11f,
                .023f, .017f, .022f, PrimitiveType.Sphere);
            Box(mesh, "Sleeve", clothes, side * .24f, 1.11f, 0,
                .135f, .26f, .14f, PrimitiveType.Capsule);
            Box(mesh, "Hand", skin, side * .24f, .84f, 0,
                .09f, .13f, .11f, PrimitiveType.Sphere);
            Box(mesh, "Leg", clothes, side * .111f, .42f, 0,
                .17f, .40f, .17f, PrimitiveType.Capsule);
            Box(mesh, "Shoe", clothes, side * .111f, .055f, -.045f,
                .16f, .11f, .25f, PrimitiveType.Sphere);
        }

        return person;
    }

    private static void Spot(Transform parent, string name, Vector3 point, Transform person, bool hdrp)
    {
        Light light = Group(parent, name, point).gameObject.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = 62;
        light.range = 7;
        light.color = new Color(1, .95f, .88f);
        light.intensity = hdrp ? 950f : 3.5f;
        light.shadows = LightShadows.Soft;
        light.transform.LookAt(person.TransformPoint(new Vector3(0, 1.5f, 0)));
    }

    private static Transform Group(Transform parent, string name, Vector3 position)
    {
        Transform item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    private static void Box(Transform parent, string name, Material material,
        float x, float y, float z, float width, float height, float depth,
        PrimitiveType shape = PrimitiveType.Cube)
    {
        GameObject item = GameObject.CreatePrimitive(shape);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = new Vector3(x, y, z);
        item.transform.localScale = new Vector3(width, height, depth);
        item.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material SceneMaterial(Shader shader, string pipeline, string name, byte r, byte g, byte b)
    {
        const string folder = "Assets/StandaloneCourtroomMaterials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "StandaloneCourtroomMaterials");

        string path = folder + "/" + name + "-" + pipeline + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null && material.shader == shader) return material;

        material = new Material(shader) { name = name };
        string color = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
        if (material.HasProperty(color)) material.SetColor(color, new Color32(r, g, b, 255));
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .25f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .25f);
        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(path));
        return material;
    }
#endif
}