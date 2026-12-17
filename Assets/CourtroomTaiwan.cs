using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(325)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CourtroomStandalone))]
public sealed class CourtroomTaiwan : MonoBehaviour
{
    [SerializeField] private string caseNumber = "115 年度交易字第 014 號";
    [SerializeField] private string defendantName = "林承安";

    private Transform trialUI, decor, clerkDesk;
    private TMP_Text speaker, dialogue, progress, docket;
    private Button originalButton, introButton;
    private TMP_Text introButtonText;
    private Material bronze, charcoal, paper;
    private DeskRole prosecutor, clerk;
    private bool introPlayed, chinese, ready;
    private int intro;
    private float nextIntroAt;
    private string openingSpeaker, openingLine;
    private string lastSpeaker, lastLine;
    private float cueStarted, originalTextAlpha;
    private Vector3 previousClerkDesk;
    private Transform audience;
    private Vector3[] originalAudiencePositions;
    private Quaternion[] originalAudienceRotations;
    private GameObject[] hiddenFurniture;

    private void Start()
    {
        trialUI = transform.Find("Trial UI");
        Transform panel = trialUI != null ? trialUI.Find("Dialogue Panel") : null;
        if (panel == null) return;

        speaker = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        dialogue = panel.Find("Dialogue")?.GetComponent<TMP_Text>();
        progress = panel.Find("Progress")?.GetComponent<TMP_Text>();
        originalButton = panel.Find("Left Choice")?.GetComponent<Button>();
        if (speaker == null || dialogue == null || progress == null || originalButton == null) return;

        originalTextAlpha = dialogue.alpha;
        Material wood = transform.Find("Woodwork/Judge Bench")?.GetComponent<Renderer>()?.sharedMaterial;
        if (wood != null)
            BuildCourtDetails(wood);

        introButton = Instantiate(originalButton, panel, false);
        introButton.name = "Taiwan Opening Choice";
        introButtonText = introButton.GetComponentInChildren<TMP_Text>();
        introButton.onClick = new Button.ButtonClickedEvent();
        introButton.onClick.AddListener(AdvanceIntro);
        introButton.gameObject.SetActive(false);

        MoveAudience();
        docket = MakeDocket();
        ready = true;
    }

    private void LateUpdate()
    {
        if (!ready || !trialUI.gameObject.activeInHierarchy) return;

        bool opening = progress.text.StartsWith("1 / 6", StringComparison.Ordinal);
        if (!opening) introPlayed = false;

        if (opening && !introPlayed && IsJudge(speaker.text))
            BeginIntro();

        if (intro == 0)
            LocalizeCurrentCue();

        RefreshDocket();
        AnimateCue();
    }

    private void BeginIntro()
    {
        introPlayed = true;
        intro = 1;
        openingSpeaker = speaker.text;
        openingLine = dialogue.text;
        chinese = openingSpeaker == "審判長";

        originalButton.gameObject.SetActive(false);
        introButton.gameObject.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        speaker.text = L("書記官", "Court Clerk");
        dialogue.text = L(
            $"現在審理 {caseNumber}，案由為公共危險。被告 {defendantName} 到庭。",
            $"Calling the simulated impaired-driving case. The defendant, {defendantName}, is present.");
        introButtonText.text = L("聽取身分確認", "Continue to identity check");
        nextIntroAt = Time.unscaledTime + .25f;
    }

    private void AdvanceIntro()
    {
        if (Time.unscaledTime < nextIntroAt) return;

        if (intro == 1)
        {
            intro = 2;
            speaker.text = openingSpeaker;
            dialogue.text = L(
                $"被告，請確認本案的被告姓名為 {defendantName}。確認你的角色身分後，本庭請檢察官陳述起訴要旨。",
                "Defendant, please confirm the identity of your character. The prosecution will then summarize the charge.");
            introButtonText.text = L("確認角色身分", "Confirm character identity");
            nextIntroAt = Time.unscaledTime + .25f;
            return;
        }

        if (intro == 2)
        {
            EndIntro();
            originalButton.onClick.Invoke();
        }
    }

    private void EndIntro()
    {
        if (intro == 0) return;

        intro = 0;
        speaker.text = openingSpeaker;
        dialogue.text = openingLine;
        introButton.gameObject.SetActive(false);
        originalButton.gameObject.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void LocalizeCurrentCue()
    {
        if (speaker.text == "陪審席" || speaker.text == "Jury Box")
        {
            speaker.text = L("旁聽席", "Public Gallery");
            dialogue.text = L(
                "旁聽席安靜下來，家屬慢慢坐回座位。",
                "The gallery falls quiet as the family member returns to their seat.");
        }

        if (IsJudge(speaker.text) && progress.text.StartsWith("1 / 6", StringComparison.Ordinal) &&
            (dialogue.text.StartsWith("被告，你可以保持緘默", StringComparison.Ordinal) ||
             dialogue.text.StartsWith("You may remain silent", StringComparison.Ordinal)))
        {
            dialogue.text = L(
                "檢方起訴的罪名是不能安全駕駛罪。你可以保持緘默、選任辯護人，並請求調查有利的證據。符合法定資格時，也可以請求法律扶助。",
                "The charge is driving while unable to drive safely. You may remain silent, retain counsel and request evidence in your favor. If eligible, you may apply for legal aid.");
        }
    }

    private TMP_Text MakeDocket()
    {
        var rect = new GameObject("Taiwan Court Docket", typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(trialUI, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = new Vector2(.065f, .895f);
        rect.anchorMax = new Vector2(.57f, .965f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(23, 27, 34, 232);
        background.raycastTarget = false;

        var inner = new GameObject("Case and Recording", typeof(RectTransform)).GetComponent<RectTransform>();
        inner.SetParent(rect, false);
        inner.anchorMin = new Vector2(.035f, .10f);
        inner.anchorMax = new Vector2(.965f, .90f);
        inner.offsetMin = inner.offsetMax = Vector2.zero;

        var text = inner.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = speaker.font;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = new Color32(249, 229, 196, 255);
        text.enableAutoSizing = true;
        text.fontSizeMin = 13;
        text.fontSizeMax = 22;
        text.raycastTarget = false;
        return text;
    }

    private void RefreshDocket()
    {
        if (docket == null) return;

        string stage = progress.text;
        bool backgroundClip = stage.Contains("案件背景") || stage.Contains("新聞片段") ||
            stage.Contains("Case Background") || stage.Contains("news clip");
        bool judgment = stage.Contains("虛構判決") || stage.Contains("Fictional Judgment");

        string status = backgroundClip ? L("案件背景", "Case background")
            : judgment ? L("判決主文", "Judgment")
            : L("庭審錄音中", "Court recording");
        string text = L($"刑事法庭（模擬）  {caseNumber}\n{status}", $"Mock criminal court\n{status}");

        if (docket.text != text) docket.text = text;
    }

    private void BuildCourtDetails(Material wood)
    {
        decor = new GameObject("Taiwan Court Details").transform;
        decor.SetParent(transform, false);

        bronze = Tinted(wood, new Color32(112, 83, 53, 255));
        charcoal = Tinted(wood, new Color32(35, 41, 46, 255));
        paper = Tinted(wood, new Color32(229, 221, 199, 255));

        clerkDesk = transform.Find("Woodwork/Clerk Desk");
        if (clerkDesk != null)
        {
            previousClerkDesk = clerkDesk.localPosition;
            clerkDesk.localPosition = new Vector3(-1.95f, 0f, 2.32f);
        }

        Nameplate("審判長", new Vector3(0f, 1.84f, 4.60f), .77f, .18f);
        Nameplate("檢察官席", new Vector3(3.6f, 1.00f, 2.35f), .88f, .19f);
        Nameplate("辯護人席", new Vector3(-3.6f, 1.00f, 2.35f), .88f, .19f);
        Nameplate("書記官席", new Vector3(-1.95f, 1.00f, 2.02f), .88f, .19f);

        Transform seat = transform.Find("Defendant Seat");
        if (seat != null)
        {
            Vector3 marker = transform.InverseTransformPoint(seat.TransformPoint(0f, .88f, -.292f));
            Nameplate("被告席", marker, .48f, .14f);
        }

        Nameplate("旁聽席", new Vector3(3.6f, .96f, -2.51f), .87f, .19f);
        Nameplate("刑事第一法庭", new Vector3(0f, 2.70f, -7.66f), 1.72f, .32f, true);

        AddDeskProps(new Vector3(3.6f, .90f, 2.65f));
        AddDeskProps(new Vector3(-3.60f, .90f, 2.65f));
        AddDeskProps(new Vector3(-1.95f, .90f, 2.30f));

        Transform template = transform.Find("Defense Lawyer");
        prosecutor = CreateRole("Prosecutor", template, new Vector3(3.6f, 0f, 3.32f), 25f);
        clerk = CreateRole("Court Clerk", template, new Vector3(-1.95f, 0f, 2.94f), -23f);
    }

    private void Nameplate(string words, Vector3 center, float width, float height, bool reverse = false)
    {
        Piece(words, PrimitiveType.Cube, decor, bronze, center, new Vector3(width, height, .042f));

        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.transform.SetParent(decor, false);
        label.transform.localPosition = center + new Vector3(0f, 0f, reverse ? .023f : -.023f);
        if (reverse) label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        label.transform.localScale = Vector3.one * .15f;
        label.rectTransform.sizeDelta = new Vector2(width * .92f, height * .88f) / .15f;
        label.font = speaker.font;
        label.fontSize = 10f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 3f;
        label.fontSizeMax = 13f;
        label.alignment = TextAlignmentOptions.Center;
        label.text = words;
        label.color = new Color32(255, 239, 204, 255);
    }

    private void AddDeskProps(Vector3 top)
    {
        Vector3 mic = top + new Vector3(-.25f, 0f, .05f);
        Piece("Microphone Base", PrimitiveType.Cube, decor, charcoal, mic + Vector3.up * .016f,
            new Vector3(.15f, .032f, .13f));

        Transform stem = Piece("Microphone Stem", PrimitiveType.Cylinder, decor, charcoal,
            mic + new Vector3(0f, .15f, .04f), new Vector3(.019f, .14f, .019f));
        stem.localRotation = Quaternion.Euler(18f, 0f, 0f);

        Piece("Microphone Head", PrimitiveType.Sphere, decor, charcoal,
            mic + new Vector3(0f, .285f, .082f), new Vector3(.045f, .036f, .065f));

        Vector3 file = top + new Vector3(.23f, .041f, .02f);
        Piece("Case Folder", PrimitiveType.Cube, decor, bronze, file - Vector3.up * .022f,
            new Vector3(.32f, .032f, .25f));
        Piece("Case Papers", PrimitiveType.Cube, decor, paper, file,
            new Vector3(.30f, .020f, .23f));
    }

    private DeskRole CreateRole(string role, Transform template, Vector3 position, float yaw)
    {
        if (template == null || transform.Find(role) != null ||
            (role == "Court Clerk" && transform.Find("Clerk") != null)) return null;

        Transform actor = Instantiate(template, transform, false);
        actor.name = role;
        actor.localPosition = position;
        actor.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return new DeskRole(actor);
    }

    private void AnimateCue()
    {
        string role = speaker.text;
        if (role != lastSpeaker || dialogue.text != lastLine)
        {
            lastSpeaker = role;
            lastLine = dialogue.text;
            cueStarted = Time.unscaledTime;
        }

        float t = Time.unscaledTime - cueStarted;
        dialogue.alpha = originalTextAlpha * Mathf.Lerp(.82f, 1f, Mathf.Clamp01(t / .16f));
        prosecutor?.Pose(t, role == "檢察官" || role == "Prosecutor");
        clerk?.Pose(t, role == "書記官" || role == "書記官 · 代讀" || role == "Court Clerk");
    }

    private void MoveAudience()
    {
        Transform cast = transform.Find("Courtroom Ensemble");
        audience = cast != null ? cast.Find("Jury") : null;
        if (audience == null) return;

        originalAudiencePositions = new Vector3[audience.childCount];
        originalAudienceRotations = new Quaternion[audience.childCount];

        for (int i = 0; i < audience.childCount; i++)
        {
            Transform member = audience.GetChild(i);
            originalAudiencePositions[i] = member.localPosition;
            originalAudienceRotations[i] = member.localRotation;

            Vector3 spot = new Vector3(2.08f + (i % 3) * 1.14f, 0f, -3.5f - (i / 3) * 1.35f);
            member.position = transform.TransformPoint(spot);
            member.rotation = transform.rotation * Quaternion.Euler(0f, 180f, 0f);
        }

        var furniture = new System.Collections.Generic.List<GameObject>();
        foreach (Transform item in cast)
        {
            if (item.name.StartsWith("Jury ", StringComparison.Ordinal) && item.gameObject.activeSelf)
            {
                furniture.Add(item.gameObject);
                item.gameObject.SetActive(false);
            }
        }

        hiddenFurniture = furniture.ToArray();
    }

    private void OnDisable()
    {
        if (!ready) return;

        EndIntro();
        if (dialogue != null) dialogue.alpha = originalTextAlpha;
        if (docket != null) docket.transform.parent.gameObject.SetActive(false);
        if (decor != null) decor.gameObject.SetActive(false);
        prosecutor?.SetVisible(false);
        clerk?.SetVisible(false);

        if (clerkDesk != null) clerkDesk.localPosition = previousClerkDesk;
        if (audience != null)
        {
            int count = Mathf.Min(audience.childCount, originalAudiencePositions.Length);
            for (int i = 0; i < count; i++)
            {
                Transform member = audience.GetChild(i);
                member.localPosition = originalAudiencePositions[i];
                member.localRotation = originalAudienceRotations[i];
            }
        }

        if (hiddenFurniture == null) return;
        foreach (GameObject item in hiddenFurniture)
            if (item != null) item.SetActive(true);
    }

    private void OnEnable()
    {
        if (!ready) return;

        if (docket != null) docket.transform.parent.gameObject.SetActive(true);
        if (decor != null) decor.gameObject.SetActive(true);
        prosecutor?.SetVisible(true);
        clerk?.SetVisible(true);

        if (clerkDesk != null) clerkDesk.localPosition = new Vector3(-1.95f, 0f, 2.32f);
        MoveAudience();
    }

    private void OnDestroy()
    {
        if (bronze != null) Destroy(bronze);
        if (charcoal != null) Destroy(charcoal);
        if (paper != null) Destroy(paper);
        if (introButton != null) Destroy(introButton.gameObject);
        if (docket != null) Destroy(docket.transform.parent.gameObject);
        if (decor != null) Destroy(decor.gameObject);
        prosecutor?.Dispose();
        clerk?.Dispose();
    }

    private static Material Tinted(Material source, Color color)
    {
        var material = new Material(source);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", null);
        if (material.HasProperty("_BaseColorMap")) material.SetTexture("_BaseColorMap", null);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", null);
        material.color = color;
        return material;
    }

    private static Transform Piece(string title, PrimitiveType shape, Transform parent,
        Material material, Vector3 center, Vector3 scale)
    {
        GameObject item = GameObject.CreatePrimitive(shape);
        item.name = title;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = center;
        item.transform.localScale = scale;
        item.GetComponent<Renderer>().sharedMaterial = material;

        Collider collider = item.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;

        return item.transform;
    }

    private string L(string zh, string en) => chinese ? zh : en;

    private static bool IsJudge(string role) => role == "審判長" || role == "Presiding Judge";

    private sealed class DeskRole
    {
        private readonly Transform actor, head, forearm;
        private readonly Quaternion headRest, armRest;

        public DeskRole(Transform actor)
        {
            this.actor = actor;
            foreach (Transform part in actor.GetComponentsInChildren<Transform>())
            {
                if (part.name == "genSuit_Head" || part.name == "Head") head = part;
                if (part.name == "genSuit_RightForeArm") forearm = part;
            }

            if (head != null) headRest = head.localRotation;
            if (forearm != null) armRest = forearm.localRotation;
        }

        public void Pose(float t, bool speaking)
        {
            if (actor == null) return;

            float gesture = speaking ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.1f)) : 0f;
            Turn(head, headRest, gesture * (3f + Mathf.Sin(t * 6f) * 2f));
            Turn(forearm, armRest, gesture * 18f);
        }

        private void Turn(Transform bone, Quaternion rest, float angle)
        {
            if (bone == null) return;

            Vector3 axis = bone.parent.InverseTransformDirection(actor.right);
            bone.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
        }

        public void SetVisible(bool enabled)
        {
            if (actor != null) actor.gameObject.SetActive(enabled);
        }

        public void Dispose()
        {
            if (actor != null) UnityEngine.Object.Destroy(actor.gameObject);
        }
    }
}