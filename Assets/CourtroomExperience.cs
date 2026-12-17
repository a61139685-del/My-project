using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(345)]
[DisallowMultipleComponent]
public sealed class CourtroomExperience : MonoBehaviour
{
    private static readonly Color Ink = new Color32(17, 26, 34, 248);
    private static readonly Color Paper = new Color32(249, 244, 233, 255);

    private Transform trial, eye, judge, lawyer, prosecutor, clerk, family, victim;
    private TMP_Text speaker, line, progress, asideText;
    private Button asideButton;
    private GameObject asideCard;
    private string nextAside, lastRole, lastLine;
    private float cueStarted, asideUntil, nextEpilogueCheck;

    private TMP_Text phoneTitle, phoneBody;
    private string replyText;
    private float replyAt;

    private readonly List<HeadTurn> heads = new List<HeadTurn>();

    private void Update()
    {
        foreach (HeadTurn turn in heads)
            turn.Restore();
    }

    private void LateUpdate()
    {
        RefreshEpilogue();

        if (trial == null && !Bind()) return;
        if (eye == null)
            eye = transform.Find("Defendant Player/Defendant Camera");

        bool available = trial.gameObject.activeInHierarchy &&
            !IsOpen("Case Review Window") &&
            !IsOpen("News Clip") &&
            !IsOpen("Family Statement Video");

        bool cutscene = transform.Find("Court Order Shot")?.GetComponent<Camera>()
            is Camera camera && camera.isActiveAndEnabled;

        if (available && !cutscene)
            RespondToChoice();

        string currentRole = speaker.text ?? "";
        string currentLine = line.text ?? "";

        if (currentRole != lastRole || currentLine != lastLine)
        {
            lastRole = currentRole;
            lastLine = currentLine;
            cueStarted = Time.unscaledTime;
            asideUntil = 0f;
            nextAside = FindAside(currentLine);
        }

        bool showAside = available && !cutscene && nextAside != null;
        if (asideButton.gameObject.activeSelf != showAside)
            asideButton.gameObject.SetActive(showAside);

        bool showCard = showAside && Time.unscaledTime < asideUntil;
        if (asideCard.activeSelf != showCard)
            asideCard.SetActive(showCard);

        UpdateGaze(available && !cutscene && eye != null &&
            Cursor.lockState != CursorLockMode.Locked);
    }

    private bool Bind()
    {
        Transform ui = transform.Find("Trial UI");
        Transform panel = ui != null ? ui.Find("Dialogue Panel") : null;
        if (panel == null) return false;

        speaker = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        line = panel.Find("Dialogue")?.GetComponent<TMP_Text>();
        progress = panel.Find("Progress")?.GetComponent<TMP_Text>();
        if (speaker == null || line == null || progress == null) return false;

        judge = transform.Find("Judge");
        lawyer = transform.Find("Defense Lawyer");
        prosecutor = transform.Find("Prosecutor");
        clerk = transform.Find("Court Clerk");
        if (clerk == null) clerk = transform.Find("Clerk");

        family = transform.Find("Courtroom Ensemble/Family Member");
        victim = transform.Find("Courtroom Ensemble/Victim");

        foreach (Transform actor in new[] { judge, lawyer, prosecutor, clerk, family, victim })
        {
            Transform head = FindHead(actor);
            if (head != null)
                heads.Add(new HeadTurn(actor, head));
        }

        BuildAside(ui);
        trial = ui;
        return true;
    }

    private void RespondToChoice()
    {
        string text = line.text ?? "";
        string stage = progress.text ?? "";

        if (stage.StartsWith("4 / 6", System.StringComparison.Ordinal))
        {
            if (text.StartsWith("書記官，記錄被告的答覆", System.StringComparison.Ordinal))
            {
                line.text = "你剛說出發前有使用。書記官，記下來。接著看車子開出去後發生了什麼。";
            }
            else if (text.StartsWith("書記官，記錄被告行使緘默權", System.StringComparison.Ordinal))
            {
                line.text = "可以，這題先到這裡。書記官，記下被告行使緘默權。接著看行車影像。";
            }
            else if (text.StartsWith("紀錄已註明你當時察覺偏移", System.StringComparison.Ordinal))
            {
                speaker.text = "檢察官";
                line.text = "你說當時有察覺。比對行車影像，車輪第一次越線之後，又偏了一次。";
            }
            else if (text.StartsWith("紀錄已註明你當時沒有察覺", System.StringComparison.Ordinal))
            {
                speaker.text = "辯護律師";
                line.text = "請記下他的原話：「當時沒有察覺。」他說的是自己當時的感受。車有沒有偏，還是看影像。";
            }
            else if (text.StartsWith("本庭已回看原始錄影", System.StringComparison.Ordinal))
            {
                speaker.text = "辯護律師";
                line.text = "密錄器裡，員警問了兩次，第二次他才回答。請書記官把這個順序寫進去。";
            }
        }
        else if (stage.StartsWith("5 / 6", System.StringComparison.Ordinal) &&
                 text.StartsWith("雙方辯論完畢", System.StringComparison.Ordinal))
        {
            line.text = "辯論到這裡。現在輪到你。你還有最後的話想讓本庭聽見嗎？";
        }
    }

    private static string FindAside(string text)
    {
        if (text.StartsWith("本庭會先調查", System.StringComparison.Ordinal))
            return "兩份都會看。你可以挑先想看的，我會陪你一起看。";

        if (text.StartsWith("請就你記得的情況", System.StringComparison.Ordinal))
            return "慢慢來。你可以回答記得的部分，也可以維持緘默。";

        if (text.StartsWith("證物 A 記載", System.StringComparison.Ordinal))
            return "他問的是你當時有沒有察覺。只回答你當時知道的事。";

        if (text.StartsWith("員警記載", System.StringComparison.Ordinal))
            return "想核對員警問話的順序，就選原始密錄器。我們可以一起看。";

        if (text.StartsWith("辯論到這裡", System.StringComparison.Ordinal))
            return "這是你自己的話。想說就說，現在也可以直接結束陳述。";

        return null;
    }

    private void BuildAside(Transform ui)
    {
        RectTransform buttonRect = Area(ui, "Ask Defense", .74f, .82f, .94f, .88f);
        Fill(buttonRect, new Color32(38, 78, 80, 255), true);

        asideButton = buttonRect.gameObject.AddComponent<Button>();
        asideButton.targetGraphic = buttonRect.GetComponent<Image>();
        MakeText(buttonRect, "問一下律師", 24).alignment = TextAlignmentOptions.Center;

        asideButton.onClick.AddListener(() =>
        {
            asideText.text = "<color=#E9C081>辯護律師 · 低聲</color>\n" + nextAside;
            asideUntil = Time.unscaledTime + 5f;
        });

        RectTransform card = Area(ui, "Defense Aside", .58f, .66f, .94f, .81f);
        Fill(card, Ink, false);
        asideText = MakeText(card, "", 24);
        asideCard = card.gameObject;

        asideCard.SetActive(false);
        asideButton.gameObject.SetActive(false);
    }

    private void RefreshEpilogue()
    {
        if (phoneTitle == null || phoneBody == null)
        {
            if (Time.unscaledTime < nextEpilogueCheck || trial == null ||
                trial.gameObject.activeInHierarchy) return;

            nextEpilogueCheck = Time.unscaledTime + .15f;
            GameObject ui = GameObject.Find("Departure Epilogue UI");
            Transform card = ui != null ? ui.transform.Find("Phone and ending/Card") : null;
            if (card == null) return;

            phoneTitle = card.Find("Title")?.GetComponent<TMP_Text>();
            phoneBody = card.Find("Body")?.GetComponent<TMP_Text>();
            replyText = null;
        }

        if (phoneTitle == null || phoneBody == null || !phoneTitle.gameObject.activeInHierarchy)
            return;

        switch (phoneTitle.text)
        {
            case "20:13   毒駕可以在上路前阻止":
            case "20:13   出門前的決定":
                phoneTitle.text = "20:13｜朋友傳來一則訊息";
                phoneBody.text = "朋友：「你到哪了？我在樓下。」\n"
                    + "你今晚用了毒品，伸手拿手機時差點沒拿穩。車鑰匙就在旁邊。";
                replyText = null;
                break;

            case "車留在原地。接下來，開口求助":
                {
                    phoneTitle.text = "手機還在手上";
                    string content = phoneBody.text ?? "";
                    int end = content.IndexOf('\n');
                    string action = end >= 0 ? content.Substring(0, end) : content;
                    phoneBody.text = action + "\n你打開聯絡人，想找人談談今晚的事。";
                    break;
                }

            case "請信任的大人陪同":
                BeginPhoneReply(
                    "你：「我今晚用了毒品。我想找人陪我談談。」",
                    "對方：「我在。你先待在那裡，我們一起找人幫忙。」");
                break;

            case "模擬諮詢 · 毒品危害防制中心":
                BeginPhoneReply(
                    "你：「我想問，第一次求助要從哪裡開始？」",
                    "諮詢人員：「可以先談你現在的情況，再一起找附近的資源。」");
                break;

            case "模擬就醫 · 評估與戒癮治療":
                BeginPhoneReply(
                    "你：「我想約個時間，跟醫師談談用毒品這件事。」",
                    "院所：「可以先安排評估，到時和醫療人員談適合你的方式。」");
                break;

            case "模擬訊息｜等待回覆":
                if (replyText == null || Time.unscaledTime < replyAt) break;

                phoneTitle.text = "收到回覆";
                phoneBody.text += "\n" + replyText
                    + "\n\n<color=#E9C081>毒防諮詢 0800-770-885</color>";
                replyText = null;
                break;
        }
    }

    private void BeginPhoneReply(string sent, string reply)
    {
        phoneTitle.text = "模擬訊息｜等待回覆";
        phoneBody.text = sent;
        replyText = reply;
        replyAt = Time.unscaledTime + 1.05f;
    }

    private bool IsOpen(string name)
    {
        Transform panel = trial.Find(name);
        return panel != null && panel.gameObject.activeInHierarchy;
    }

    private void UpdateGaze(bool available)
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime - cueStarted;
        Transform actor = available ? RoleActor(lastRole) : null;
        Vector3? focus = null;

        if (actor != null)
        {
            if ((actor == judge || actor == lawyer) && t >= .2f && t < 1f)
                focus = eye.position;
            else if (actor == judge || actor == prosecutor || actor == clerk)
                focus = actor.TransformPoint(0f, 1.04f, -.58f);
            else if (judge != null)
                focus = judge.TransformPoint(0f, 1.50f, 0f);
        }

        foreach (HeadTurn turn in heads)
            turn.Apply(turn.Actor == actor ? focus : null, dt);
    }

    private Transform RoleActor(string role)
    {
        switch (role)
        {
            case "審判長":
            case "法官":
            case "Presiding Judge":
                return judge;

            case "辯護律師":
            case "Defense Lawyer":
                return lawyer;

            case "檢察官":
            case "Prosecutor":
                return prosecutor;

            case "書記官":
            case "書記官 · 代讀":
            case "Court Clerk":
                return clerk;

            case "被害人":
            case "Victim":
                return victim;

            case "被害人家屬":
            case "Victim's Family":
                return family;

            default:
                return null;
        }
    }

    private static Transform FindHead(Transform actor)
    {
        if (actor == null) return null;

        Transform fallback = null;
        foreach (Transform child in actor.GetComponentsInChildren<Transform>())
        {
            if (child.name == "genSuit_Head") return child;

            if (child.name == "Head" && fallback == null)
                fallback = child;
        }

        return fallback;
    }

    private sealed class HeadTurn
    {
        public Transform Actor { get; }
        private readonly Transform head;
        private Quaternion baseRotation, appliedRotation;
        private bool applied;
        private float yaw, pitch;

        public HeadTurn(Transform actor, Transform head)
        {
            Actor = actor;
            this.head = head;
        }

        public void Restore()
        {
            if (!applied || head == null) return;

            if (Quaternion.Angle(head.localRotation, appliedRotation) < .05f)
                head.localRotation = baseRotation;

            applied = false;
        }

        public void Apply(Vector3? focus, float dt)
        {
            if (head == null || !head.gameObject.activeInHierarchy) return;

            Quaternion front = Quaternion.LookRotation(-Actor.forward, Actor.up);
            float newYaw = 0f;
            float newPitch = 0f;

            if (focus.HasValue)
            {
                Vector3 delta = Quaternion.Inverse(front) * (focus.Value - head.position);
                float flat = new Vector2(delta.x, delta.z).magnitude;
                newYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                newPitch = -Mathf.Atan2(delta.y, flat) * Mathf.Rad2Deg;
            }

            float weight = 1f - Mathf.Exp(-7f * dt);
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(newYaw, -30f, 30f), weight);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(newPitch, -14f, 14f), weight);

            if (Mathf.Abs(yaw) + Mathf.Abs(pitch) < .05f) return;

            baseRotation = head.localRotation;
            Quaternion turn = front * Quaternion.Euler(pitch, yaw, 0f)
                * Quaternion.Inverse(front);

            head.rotation = turn * head.rotation;
            appliedRotation = head.localRotation;
            applied = true;
        }
    }

    private TMP_Text MakeText(RectTransform parent, string value, float size)
    {
        var label = Area(parent, "Text", .055f, .08f, .945f, .92f)
            .gameObject.AddComponent<TextMeshProUGUI>();

        label.font = speaker.font;
        label.text = value;
        label.color = Paper;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .62f;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }

    private static void Fill(RectTransform rect, Color color, bool raycast)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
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

    private void OnDisable()
    {
        foreach (HeadTurn turn in heads)
            turn.Restore();

        if (asideCard != null) asideCard.SetActive(false);
        if (asideButton != null) asideButton.gameObject.SetActive(false);
        asideUntil = 0f;
    }

    private void OnDestroy()
    {
        if (asideCard != null) Destroy(asideCard);
        if (asideButton != null) Destroy(asideButton.gameObject);
    }
}