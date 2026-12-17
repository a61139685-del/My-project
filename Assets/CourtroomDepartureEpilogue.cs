using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(400)]
[DisallowMultipleComponent]
public sealed class CourtroomDepartureEpilogue : MonoBehaviour
{
    private enum Phase { Court, Transition, Explore, Phone, Waiting, Act, Ending }
    private enum Route { Taxi, Friend, Stay }

    private static readonly Vector3 Cabinet = new Vector3(-1.65f, 0, 1.05f);
    private static readonly Vector3 Door = new Vector3(1.15f, 0, 2.20f);
    private static readonly Vector3 Bench = new Vector3(2.10f, 0, -.98f);
    private static readonly Vector3 StartPosition = new Vector3(0, .06f, -1.48f);
    private static readonly Color Gold = new Color32(246, 206, 148, 255);
    private static readonly Color Cream = new Color32(249, 243, 231, 255);
    private static readonly Color Ink = new Color32(20, 27, 34, 247);

    [SerializeField, Range(0f, 1f)] private float soundVolume = .65f;
    [SerializeField] private AudioClip nightAmbience;

    private readonly List<Camera> courtCameras = new List<Camera>();
    private readonly List<AudioSource> courtAudio = new List<AudioSource>();
    private readonly List<Material> roomMaterials = new List<Material>();

    private Phase phase;
    private Route route;
    private Transform trial, room, pawn, keys, doorLeaf;
    private Camera eye;
    private CharacterController motor;
    private TMP_Text progress, ctaText, clock, hint, title, body;
    private TMP_FontAsset font;
    private RectTransform overlay, launch, hud, panel;
    private Button[] phoneButtons;
    private Button again, back;
    private Image veil;
    private AudioSource sound;
    private AudioClip tap;
    private Light arrival;
    private float yaw, pitch, falling, roomStarted, replyAt;
    private bool suspended, previousCursorVisible, choosingSupport;
    private CursorLockMode previousLock;

    private void LateUpdate()
    {
        if (phase != Phase.Court) return;
        if (progress == null && !Bind()) return;

        string stage = progress.text;
        bool verdict = stage.Contains("虛構判決") || stage.Contains("Fictional Judgment");
        bool canLaunch = verdict && trial.gameObject.activeInHierarchy && !IsOpen("Case Review Window");

        if (launch.gameObject.activeSelf != canLaunch)
            launch.gameObject.SetActive(canLaunch);

        if (canLaunch)
            ctaText.text = stage.Contains("虛構判決")
                ? "回到出發前的三十秒"
                : "The thirty seconds before departure";
    }

    private bool Bind()
    {
        trial = transform.Find("Trial UI");
        Transform dialogue = trial != null ? trial.Find("Dialogue Panel") : null;
        progress = dialogue != null ? dialogue.Find("Progress")?.GetComponent<TMP_Text>() : null;
        if (progress == null) return false;

        font = progress.font;
        Button button = ActionButton(trial, "Departure Epilogue", "回到出發前的三十秒",
            .28f, .385f, .72f, .457f, Begin, out ctaText);
        launch = (RectTransform)button.transform;
        return true;
    }

    private bool IsOpen(string name)
    {
        Transform item = trial.Find(name);
        return item != null && item.gameObject.activeInHierarchy;
    }

    private void Begin()
    {
        if (phase != Phase.Court || !launch.gameObject.activeInHierarchy || IsOpen("Case Review Window"))
            return;

        Material reference = transform.Find("Woodwork/Judge Bench")?.GetComponent<Renderer>()?.sharedMaterial;
        Shader shader = reference != null ? reference.shader : RoomShader();
        if (shader == null)
        {
            Debug.LogError("無法建立尾聲材質。請確認法庭的法官桌材質或專案使用的 Lit Shader。", this);
            return;
        }

        Camera source = transform.Find("Defendant Player/Defendant Camera")?.GetComponent<Camera>();
        if (source == null) source = transform.Find("Trial Camera")?.GetComponent<Camera>();

        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        BuildOverlay(source != null ? source.targetDisplay : 0);
        StartCoroutine(Enter(shader, source));
    }

    private IEnumerator Enter(Shader shader, Camera source)
    {
        phase = Phase.Transition;
        CursorLocked(false);
        ClearSelection();
        yield return Fade(1f, .65f);

        trial.gameObject.SetActive(false);
        int display = source != null ? source.targetDisplay : 0;
        foreach (Camera camera in Camera.allCameras)
        {
            if (camera.targetDisplay != display || camera.targetTexture != null) continue;
            courtCameras.Add(camera);
            camera.enabled = false;
        }

        foreach (AudioSource audio in GetComponentsInChildren<AudioSource>())
        {
            if (!audio.isPlaying) continue;
            courtAudio.Add(audio);
            audio.Pause();
        }

        suspended = true;
        BuildRoom(shader, source, display);
        ResetRoom();
        yield return Fade(0f, .75f);
        phase = Phase.Explore;
        CursorLocked(true);
    }

    private void Update()
    {
        if (phase == Phase.Phone && EscapePressed())
        {
            phase = Phase.Explore;
            panel.gameObject.SetActive(false);
            hud.gameObject.SetActive(true);
            ClearSelection();
            CursorLocked(true);
            return;
        }

        if (phase == Phase.Waiting && Time.unscaledTime >= replyAt)
        {
            phase = Phase.Act;
            if (arrival != null && route == Route.Taxi) arrival.enabled = true;
            Ping(.65f);
        }

        if (phase != Phase.Explore && phase != Phase.Waiting && phase != Phase.Act) return;

        int second = Mathf.Clamp((int)(Time.unscaledTime - roomStarted), 0, 30);
        string timeText = second < 30
            ? $"出發前的三十秒   ·   20:13:{30 + second:00}"
            : "出發前的三十秒   ·   20:14:00";
        if (clock.text != timeText) clock.text = timeText;

        if (EscapePressed()) CursorLocked(false);
        if (ClickPressed() && Cursor.lockState != CursorLockMode.Locked) CursorLocked(true);
        if (Cursor.lockState == CursorLockMode.Locked) Move();

        if (phase == Phase.Explore)
        {
            bool close = Near(Cabinet, 1.14f);
            hint.text = close ? "E  查看手機" : "WASD 移動   ·   走到玄關櫃旁查看手機";
            if (close && InteractPressed()) OpenPhone();
        }
        else if (phase == Phase.Waiting)
        {
            hint.text = route == Route.Taxi
                ? "已送出叫車，正在確認上車位置……"
                : "訊息已送出，等朋友回覆……";
        }
        else
        {
            Vector3 target = route == Route.Taxi ? Door : route == Route.Friend ? Cabinet : Bench;
            bool close = Near(target, 1.10f);

            hint.text = route == Route.Taxi
                ? (close ? "車已到巷口   ·   E 開門前往上車點" : "車已到巷口   ·   前往玄關門")
                : route == Route.Friend
                    ? (close ? "朋友回覆「我來接你」   ·   E 放下車鑰匙" : "朋友已回覆   ·   回玄關櫃放下車鑰匙")
                    : (close ? "E 坐在長椅上等待" : "留在室內   ·   到右側長椅坐下");

            if (close && InteractPressed()) StartCoroutine(Finish());
        }
    }

    private bool Near(Vector3 position, float range)
    {
        Vector3 delta = pawn.localPosition - position;
        delta.y = 0;
        return delta.sqrMagnitude <= range * range;
    }

    private void Move()
    {
        Vector2 mouse = MouseMove();
        yaw += mouse.x;
        pitch = Mathf.Clamp(pitch - mouse.y, -63, 63);
        pawn.localRotation = Quaternion.Euler(0, yaw, 0);
        eye.transform.localRotation = Quaternion.Euler(pitch, 0, 0);

        Vector2 input = Movement();
        Vector3 delta = pawn.forward * input.y + pawn.right * input.x;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        if (motor.isGrounded) falling = -1.5f;
        falling += Physics.gravity.y * dt;
        motor.Move((delta * 2.35f + Vector3.up * falling) * dt);
    }

    private void OpenPhone()
    {
        choosingSupport = false;
        phase = Phase.Phone;
        CursorLocked(false);
        ClearSelection();

        hud.gameObject.SetActive(false);
        panel.gameObject.SetActive(true);
        ShowPhoneChoices("叫車，車留在原地", "請朋友接送", "取消行程，留在原地");
        again.gameObject.SetActive(false);
        back.gameObject.SetActive(true);

        title.text = "20:13   毒駕可以在上路前阻止";
        body.text = "你已經施用毒品，反應變慢，但車鑰匙就在手邊。\n"
            + "開車或騎車可能危及其他用路人的生命。現在，把車留在原地。";
        Ping(.45f);
    }

    private void Choose(Route choice)
    {
        if (phase == Phase.Ending && choosingSupport)
        {
            FinishSupport((int)choice);
            return;
        }

        if (phase != Phase.Phone) return;

        route = choice;
        phase = route == Route.Stay ? Phase.Act : Phase.Waiting;
        replyAt = Time.unscaledTime + 2.25f;

        panel.gameObject.SetActive(false);
        hud.gameObject.SetActive(true);
        ClearSelection();
        CursorLocked(true);
        Ping(.60f);
    }

    private IEnumerator Finish()
    {
        phase = Phase.Transition;
        hud.gameObject.SetActive(false);
        CursorLocked(false);

        float t = 0f;
        Vector3 viewStart = eye.transform.localPosition;
        Vector3 keysStart = keys.localPosition;
        Quaternion lookStart = eye.transform.rotation;

        Vector3 detail = route == Route.Taxi ? Door + Vector3.up * 1.28f
            : route == Route.Friend ? Cabinet + Vector3.up * .95f
            : Bench + new Vector3(-1.35f, 1.33f, .36f);

        Vector3 targetDirection = room.TransformPoint(detail) - eye.transform.position;
        Quaternion lookEnd = targetDirection.sqrMagnitude > .01f
            ? Quaternion.LookRotation(targetDirection)
            : lookStart;

        Vector3 sitPosition = Bench + new Vector3(-.15f, .03f, 0f);
        Vector3 standPosition = pawn.localPosition;

        if (route == Route.Stay)
            motor.enabled = false;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / .70f;
            float amount = Mathf.SmoothStep(0f, 1f, t);
            eye.transform.rotation = Quaternion.Slerp(lookStart, lookEnd, amount);

            if (route == Route.Taxi)
            {
                doorLeaf.localRotation = Quaternion.Euler(0f, -72f * amount, 0f);
            }
            else if (route == Route.Friend)
            {
                Vector3 tray = Cabinet + new Vector3(.25f, .945f, .10f);
                keys.localPosition = Vector3.Lerp(keysStart, tray, amount);
            }
            else
            {
                pawn.localPosition = Vector3.Lerp(standPosition, sitPosition, amount);
                eye.transform.localPosition = Vector3.Lerp(viewStart, Vector3.up * 1.12f, amount);
            }

            yield return null;
        }

        yield return Fade(1f, .50f);
        ShowSupportChoices();
        panel.gameObject.SetActive(true);
        yield return Fade(0f, .55f);
        phase = Phase.Ending;
    }

    private void ShowSupportChoices()
    {
        title.text = "車留在原地。接下來，開口求助";

        string action;
        switch (route)
        {
            case Route.Taxi:
                action = "你把鑰匙留在玄關，改搭計程車。";
                break;

            case Route.Friend:
                action = "你把鑰匙放進托盤，請朋友接送。";
                break;

            default:
                action = "你取消行程，留在室內。";
                break;
        }

        body.text = action + "\n你擔心下次還會使用毒品。選一個練習求助的方式。";
        choosingSupport = true;
        ShowPhoneChoices("請信任的大人陪同", "模擬向毒防中心諮詢", "模擬向醫療院所詢問");

        again.gameObject.SetActive(false);
        back.gameObject.SetActive(true);
        ClearSelection();
    }

    private void FinishSupport(int option)
    {
        choosingSupport = false;

        foreach (Button button in phoneButtons)
            button.gameObject.SetActive(false);

        switch (option)
        {
            case 0:
                title.text = "請信任的大人陪同";
                body.text = "「我用了毒品，擔心還會再用。"
                    + "你可以先聽我說，陪我找專業協助嗎？」";
                break;

            case 1:
                title.text = "模擬諮詢 · 毒品危害防制中心";
                body.text = "「我想了解怎麼開始求助，"
                    + "可以告訴我所在地有哪些諮詢或戒癮資源嗎？」";
                break;

            default:
                title.text = "模擬就醫 · 評估與戒癮治療";
                body.text = "「我用過毒品，也差點開車上路。"
                    + "我想請醫療人員評估，了解戒癮治療與後續支持。」";
                break;
        }

        body.text += "\n\n<color=#F6CE94>衛福部毒防諮詢｜0800-770-885</color>"
            + "\n本段為事故前的模擬情境。";

        again.gameObject.SetActive(true);
        ClearSelection();
    }

    private void ShowPhoneChoices(string first, string second, string third)
    {
        SetPhoneChoice(phoneButtons[0], first);
        SetPhoneChoice(phoneButtons[1], second);
        SetPhoneChoice(phoneButtons[2], third);
    }

    private static void SetPhoneChoice(Button button, string caption)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = caption;

        button.gameObject.SetActive(true);
    }

    private void OnBack()
    {
        if (phase == Phase.Phone || phase == Phase.Ending)
            StartCoroutine(Leave());
    }

    private void Retry()
    {
        if (phase == Phase.Ending) StartCoroutine(RetryRoom());
    }

    private IEnumerator RetryRoom()
    {
        phase = Phase.Transition;
        yield return Fade(1f, .35f);
        ResetRoom();
        yield return Fade(0f, .50f);
        phase = Phase.Explore;
        CursorLocked(true);
    }

    private void ResetRoom()
    {
        motor.enabled = false;
        pawn.localPosition = StartPosition;
        pawn.localRotation = Quaternion.identity;
        motor.enabled = true;

        eye.transform.localPosition = Vector3.up * 1.63f;
        eye.transform.localRotation = Quaternion.identity;
        yaw = pitch = falling = 0;

        keys.localPosition = Cabinet + new Vector3(-.26f, .95f, -.12f);
        doorLeaf.localRotation = Quaternion.identity;
        arrival.enabled = false;
        roomStarted = Time.unscaledTime;

        panel.gameObject.SetActive(false);
        hud.gameObject.SetActive(true);
        clock.text = "出發前的三十秒   ·   20:13:30";
        hint.text = "WASD 移動   ·   走到玄關櫃旁查看手機";
        ClearSelection();
    }

    private IEnumerator Leave()
    {
        phase = Phase.Transition;
        yield return Fade(1f, .55f);
        hud.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        RestoreCourt();

        yield return Fade(0f, .55f);
        Destroy(overlay.gameObject);
        phase = Phase.Court;
    }

    private void RestoreCourt()
    {
        if (room != null)
        {
            room.gameObject.SetActive(false);
            Destroy(room.gameObject);
            room = null;
        }

        foreach (Material material in roomMaterials) Destroy(material);
        roomMaterials.Clear();

        if (tap != null) Destroy(tap);
        tap = null;

        if (!suspended) return;
        suspended = false;

        if (trial != null) trial.gameObject.SetActive(true);
        foreach (Camera camera in courtCameras)
            if (camera != null) camera.enabled = true;
        foreach (AudioSource audio in courtAudio)
            if (audio != null) audio.UnPause();

        courtCameras.Clear();
        courtAudio.Clear();
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
        ClearSelection();
    }

    private void BuildRoom(Shader shader, Camera source, int display)
    {
        room = Child(null, "Departure · Night Foyer", transform.position + Vector3.right * 52f);
        Material plaster = Mat(shader, 105, 115, 126);
        Material wood = Mat(shader, 84, 57, 41);
        Material stone = Mat(shader, 65, 72, 78);
        Material trim = Mat(shader, 40, 45, 49);
        Material brass = Mat(shader, 204, 155, 86);
        Material glass = Mat(shader, 34, 63, 91);
        Material linen = Mat(shader, 57, 101, 101);
        Material screen = Mat(shader, 98, 166, 172);

        Box(room, "Floor", stone, 0, -.11f, 0, 5.6f, .22f, 5);
        Box(room, "Ceiling", plaster, 0, 2.80f, 0, 5.6f, .14f, 5);
        Box(room, "Rear Wall", plaster, 0, 1.4f, -2.46f, 5.6f, 2.8f, .15f);
        Box(room, "Left Wall", plaster, -2.73f, 1.4f, 0, .15f, 2.8f, 5);
        Box(room, "Right Wall", plaster, 2.73f, 1.4f, 0, .15f, 2.8f, 5);
        Box(room, "Door Wall Left", plaster, -.97f, 1.4f, 2.45f, 3.66f, 2.8f, .16f);
        Box(room, "Door Wall Right", plaster, 2.28f, 1.4f, 2.45f, 1.04f, 2.8f, .16f);
        Box(room, "Door Lintel", plaster, 1.30f, 2.52f, 2.45f, .88f, .56f, .16f);
        Box(room, "Hall Beyond Door", trim, 1.30f, 1.4f, 2.94f, 2.30f, 2.8f, .13f);

        doorLeaf = Child(room, "Door Hinge", new Vector3(.86f, 0, 2.43f));
        Box(doorLeaf, "Timber Door", wood, .435f, 1.10f, 0, .87f, 2.20f, .075f);
        Box(doorLeaf, "Brass Lever", brass, .76f, 1.03f, -.062f, .12f, .045f, .068f, false);
        Box(room, "Entry Mat", linen, 1.29f, .014f, 1.91f, 1.16f, .028f, .66f, false);

        Box(room, "Entry Cabinet", wood, Cabinet.x, .43f, Cabinet.z, .88f, .86f, .55f);
        Box(room, "Cabinet Top", stone, Cabinet.x, .88f, Cabinet.z, .95f, .064f, .60f);
        for (int i = 0; i < 3; i++)
        {
            Box(room, "Drawer Pull", brass, Cabinet.x, .22f + i * .23f, Cabinet.z - .286f,
                .22f, .025f, .024f, false);
        }

        Box(room, "Phone", trim, Cabinet.x + .04f, .933f, Cabinet.z - .075f,
            .11f, .027f, .19f, false);
        Box(room, "Phone Display", screen, Cabinet.x + .04f, .948f, Cabinet.z - .075f,
            .095f, .006f, .163f, false);
        Box(room, "Key Tray", linen, Cabinet.x + .25f, .932f, Cabinet.z + .10f,
            .22f, .030f, .21f, false);

        keys = Child(room, "Car Keys", Vector3.zero);
        keys.localRotation = Quaternion.Euler(0, -27, 0);
        Box(keys, "Key Fob", trim, 0, 0, 0, .067f, .025f, .099f, false);
        Box(keys, "Key Blade", brass, 0, 0, .061f, .027f, .012f, .065f, false);

        Box(room, "Bench Base", wood, Bench.x, .22f, Bench.z, .60f, .43f, 1.27f);
        Box(room, "Bench Cushion", linen, Bench.x, .47f, Bench.z, .61f, .10f, 1.30f);
        Box(room, "Window Frame", trim, 2.632f, 1.75f, -.86f, .08f, 1.25f, 1.80f, false);
        Box(room, "Blue Night Window", glass, 2.575f, 1.75f, -.86f, .038f, 1.12f, 1.67f, false);
        Box(room, "Window Mullion", trim, 2.55f, 1.75f, -.86f, .042f, 1.14f, .045f, false);
        Box(room, "Window Sill", wood, 2.53f, 1.13f, -.86f, .28f, .09f, 1.87f, false);
        Box(room, "Ceiling Fixture", brass, -.75f, 2.66f, .78f, .61f, .12f, .34f, false);

        Lamp(new Color(1f, .77f, .52f), new Vector3(-1.0f, 2.48f, .83f), 6f, 3.5f);
        Lamp(new Color(.45f, .65f, 1f), new Vector3(2.38f, 1.57f, -.9f), 5.1f, 2.3f);
        arrival = Lamp(new Color(1f, .83f, .56f), new Vector3(1.25f, 1.15f, 2.73f), 3.6f, 3.1f);

        pawn = Child(room, "Epilogue Player", StartPosition);
        motor = pawn.gameObject.AddComponent<CharacterController>();
        motor.height = 1.72f;
        motor.radius = .24f;
        motor.center = Vector3.up * .86f;
        motor.stepOffset = .20f;

        eye = Child(pawn, "Epilogue View", Vector3.up * 1.63f).gameObject.AddComponent<Camera>();
        if (source != null) eye.CopyFrom(source);
        eye.targetDisplay = display;
        eye.targetTexture = null;
        eye.cullingMask = ~0;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = new Color32(14, 20, 29, 255);
        eye.fieldOfView = 64;
        eye.nearClipPlane = .035f;
        eye.farClipPlane = 24f;
        eye.enabled = true;

        bool listener = false;
        foreach (AudioListener item in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            listener |= item.isActiveAndEnabled;
        if (!listener) eye.gameObject.AddComponent<AudioListener>();

        sound = room.gameObject.AddComponent<AudioSource>();
        sound.spatialBlend = 0;
        sound.playOnAwake = false;

        if (nightAmbience != null)
        {
            AudioSource ambience = room.gameObject.AddComponent<AudioSource>();
            ambience.playOnAwake = false;
            ambience.spatialBlend = 0;
            ambience.clip = nightAmbience;
            ambience.loop = true;
            ambience.volume = soundVolume * .32f;
            ambience.Play();
        }

        tap = AudioClip.Create("Phone reply", 7200, 1, 24000, false);
        float[] samples = new float[7200];

        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / 24000f;
            float tone = time < .12f ? 659f : 880f;
            float attack = Mathf.Min(1, (time % .12f) * 180f);
            samples[i] = .23f * Mathf.Sin(2f * Mathf.PI * tone * time) * attack * Mathf.Exp(-time * 11f);
        }

        tap.SetData(samples, 0);
    }

    private void BuildOverlay(int display)
    {
        overlay = new GameObject("Departure Epilogue UI", typeof(RectTransform)).GetComponent<RectTransform>();
        Canvas canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;
        canvas.targetDisplay = display;

        CanvasScaler scaler = overlay.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        overlay.gameObject.AddComponent<GraphicRaycaster>();

        hud = Area(overlay, "HUD", 0, 0, 1, 1);
        RectTransform clockPlate = Area(hud, "Clock", .25f, .88f, .75f, .96f);
        Paint(clockPlate, Ink, false);
        clock = Label(Area(clockPlate, "Clock Text", .04f, .06f, .96f, .94f), "", 30, Gold);

        RectTransform prompt = Area(hud, "Prompt", .10f, .061f, .90f, .14f);
        Paint(prompt, Ink, false);
        hint = Label(Area(prompt, "Prompt Text", .04f, .06f, .96f, .94f), "", 30, Cream);

        panel = Area(overlay, "Phone and ending", 0, 0, 1, 1);
        Paint(panel, new Color32(9, 14, 20, 204), true);
        RectTransform card = Area(panel, "Card", .22f, .10f, .78f, .90f);
        Paint(card, Ink, true);
        Paint(Area(card, "Top Rule", 0, .988f, 1, 1), Gold, false);
        title = Label(Area(card, "Title", .08f, .77f, .92f, .93f), "", 48, Gold);
        body = Label(Area(card, "Body", .08f, .52f, .92f, .77f), "", 34, Cream);

        phoneButtons = new[]
        {
            ActionButton(card, "Taxi", "叫車", .11f, .402f, .89f, .51f, () => Choose(Route.Taxi), out _),
            ActionButton(card, "Friend", "請朋友接送", .11f, .275f, .89f, .383f, () => Choose(Route.Friend), out _),
            ActionButton(card, "Wait", "留在原地等待", .11f, .148f, .89f, .256f, () => Choose(Route.Stay), out _)
        };

        again = ActionButton(card, "Retry", "試試另一種選擇", .11f, .325f, .89f, .445f, Retry, out _);
        back = ActionButton(card, "Back", "返回判決", .17f, .033f, .83f, .132f, OnBack, out _);

        hud.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        veil = Paint(Area(overlay, "Fade", 0, 0, 1, 1), new Color(0, 0, 0, 0), true);
    }

    private IEnumerator Fade(float target, float seconds)
    {
        veil.gameObject.SetActive(true);
        float start = veil.color.a;
        float t = 0;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / seconds;
            veil.color = new Color(0, 0, 0, Mathf.SmoothStep(start, target, t));
            yield return null;
        }

        veil.gameObject.SetActive(target > 0);
    }

    private Button ActionButton(Transform parent, string name, string text,
        float x1, float y1, float x2, float y2,
        UnityEngine.Events.UnityAction action, out TMP_Text label)
    {
        RectTransform rect = Area(parent, name, x1, y1, x2, y2);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = Paint(rect, new Color32(55, 72, 82, 255), true);

        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(206, 220, 227, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(166, 190, 199, 255);
        button.colors = colors;

        label = Label(Area(rect, "Text", .04f, .06f, .96f, .94f), text, 30, Cream);
        button.onClick.AddListener(action);
        return button;
    }

    private TMP_Text Label(RectTransform rect, string text, float size, Color color)
    {
        TMP_Text label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .53f;
        label.color = color;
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

    private static RectTransform Area(Transform parent, string name, float x1, float y1, float x2, float y2)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(x1, y1);
        rect.anchorMax = new Vector2(x2, y2);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private Light Lamp(Color color, Vector3 position, float range, float intensity)
    {
        Light light = Child(room, "Foyer Lamp", position).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;

        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        bool hdrp = pipeline != null && pipeline.GetType().Name.Contains("HDRender");
        light.intensity = hdrp ? intensity * 260f : intensity;
        return light;
    }

    private Material Mat(Shader shader, byte r, byte g, byte b)
    {
        var material = new Material(shader);
        Color tint = new Color32(r, g, b, 255);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
        if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .25f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .25f);
        roomMaterials.Add(material);
        return material;
    }

    private static Shader RoomShader()
    {
        RenderPipelineAsset pipe = GraphicsSettings.currentRenderPipeline;
        string name = pipe != null ? pipe.GetType().Name : "";
        if (name.Contains("HDRender")) return Shader.Find("HDRP/Lit");
        if (name.Contains("Universal")) return Shader.Find("Universal Render Pipeline/Lit");
        return Shader.Find("Standard");
    }

    private static void Box(Transform parent, string name, Material mat, float x, float y, float z,
        float width, float height, float depth, bool solid = true)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = new Vector3(x, y, z);
        item.transform.localScale = new Vector3(width, height, depth);
        item.GetComponent<Renderer>().sharedMaterial = mat;
        item.GetComponent<Collider>().enabled = solid;
    }

    private static Transform Child(Transform parent, string name, Vector3 position)
    {
        Transform item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    private void Ping(float volume) => sound.PlayOneShot(tap, soundVolume * volume);

    private static void CursorLocked(bool value)
    {
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDisable()
    {
        if (phase != Phase.Court)
        {
            StopAllCoroutines();
            RestoreCourt();
            if (overlay != null) Destroy(overlay.gameObject);
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursorVisible;
            phase = Phase.Court;
        }

        if (launch != null) launch.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (launch != null) Destroy(launch.gameObject);
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    private static bool EscapePressed() => Keyboard.current?.escapeKey.wasPressedThisFrame == true;
    private static bool InteractPressed() => Keyboard.current?.eKey.wasPressedThisFrame == true;
    private static bool ClickPressed() => Mouse.current?.leftButton.wasPressedThisFrame == true;

    private static Vector2 MouseMove()
    {
        return Mouse.current != null ? Mouse.current.delta.ReadValue() * .12f : Vector2.zero;
    }

    private static Vector2 Movement()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return Vector2.zero;

        var input = new Vector2(
            (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
        return Vector2.ClampMagnitude(input, 1);
    }
#else
    private static bool EscapePressed() => Input.GetKeyDown(KeyCode.Escape);
    private static bool InteractPressed() => Input.GetKeyDown(KeyCode.E);
    private static bool ClickPressed() => Input.GetMouseButtonDown(0);

    private static Vector2 MouseMove()
    {
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.1f;
    }

    private static Vector2 Movement()
    {
        var input = new Vector2(
            (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
            (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
        return Vector2.ClampMagnitude(input, 1);
    }
#endif
}