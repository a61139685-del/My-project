using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DefaultExecutionOrder(349)]
[DisallowMultipleComponent]
public sealed class CourtroomFirstPerson : MonoBehaviour
{
    [SerializeField, Range(1f, 5f)] private float walkSpeed = 2.5f;
    [SerializeField, Range(.4f, 2f)] private float mouseSensitivity = 1f;
    [SerializeField, Range(1.35f, 1.53f)] private float walkingEyeHeight = 1.49f;

    private const string PlayerName = "Defendant Player";
    private const string CameraName = "Defendant Camera";
    private const string CapsulePreviewName = "Capsule Preview";
    private const float SeatedEye = 1.22f;
    private const float SitRange = 1.10f;
    private const float SitDuration = .65f;
    private static readonly Vector3 Spawn = new Vector3(0f, .08f, -6.85f);

    private enum State { Walking, Sitting, Hearing }

    private State state;
    private Transform seat, player;
    private CharacterController controller;
    private CourtroomCollision collision;
    private Camera trialCamera, playerCamera;
    private Transform trialUI;
    private TMP_Text originalSpeaker, instructions;
    private string openingSpeaker;
    private RectTransform hud, marker;

    private readonly List<Collider> ignoredSeatParts = new List<Collider>();
    private bool ready, chinese, trialWasEnabled, lookingFromSeat, runtimePlayer;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private float verticalSpeed, yaw, pitch;
    private float sitStarted, sitBlend, seatRetryUntil;
    private float fromYaw, fromPitch, seatYaw, seatPitch;
    private Vector3 fromPosition, toPosition;

    private void Start()
    {
        seat = transform.Find("Defendant Seat");
        trialCamera = transform.Find("Trial Camera")?.GetComponent<Camera>();
        trialUI = transform.Find("Trial UI");

        originalSpeaker = trialUI != null
            ? trialUI.Find("Dialogue Panel/Speaker")?.GetComponent<TMP_Text>()
            : null;

        if (seat == null || trialCamera == null || originalSpeaker == null)
        {
            Debug.LogWarning(
                "請先執行 Add First-Person Defendant，並確認庭審 UI 可以啟動。", this);
            return;
        }

        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        player = transform.Find(PlayerName);
        runtimePlayer = player == null;
        if (runtimePlayer) player = CreatePlayer(transform);

        controller = player.GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = player.gameObject.AddComponent<CharacterController>();
            ConfigureCapsule(controller);
        }

        if (player.TryGetComponent(out CapsuleCollider primitiveCollider))
            primitiveCollider.enabled = false;

        if (player.TryGetComponent(out MeshRenderer primitiveMesh))
            primitiveMesh.enabled = false;

        Transform preview = player.Find(CapsulePreviewName);
        if (preview != null) preview.gameObject.SetActive(false);

        if (!TryGetComponent(out collision))
            collision = gameObject.AddComponent<CourtroomCollision>();

        yaw = player.localEulerAngles.y;
        player.localRotation = Quaternion.Euler(0f, yaw, 0f);
        controller.enabled = true;
        controller.detectCollisions = true;

        Transform eye = player.Find(CameraName);
        if (eye == null) eye = CreateEye(player);

        playerCamera = eye.GetComponent<Camera>();
        if (playerCamera == null)
            playerCamera = eye.gameObject.AddComponent<Camera>();

        playerCamera.CopyFrom(trialCamera);
        playerCamera.fieldOfView = 67f;
        playerCamera.nearClipPlane = .035f;
        playerCamera.depth = trialCamera.depth + 5f;
        eye.SetLocalPositionAndRotation(
            Vector3.up * walkingEyeHeight, Quaternion.identity);

        trialWasEnabled = trialCamera.enabled;
        trialCamera.enabled = false;
        playerCamera.enabled = true;

        openingSpeaker = originalSpeaker.text;
        chinese = openingSpeaker == "審判長";
        originalSpeaker.text = string.Empty;
        trialUI.gameObject.SetActive(false);

        BuildHud();
        SetCursor(true);
        ready = true;
    }

    private void Update()
    {
        if (!ready) return;

        switch (state)
        {
            case State.Walking:
                Walk();
                break;
            case State.Sitting:
                Sit();
                break;
            case State.Hearing:
                LookFromSeat();
                break;
        }
    }

    private void LateUpdate()
    {
        if (!ready) return;

        float capsuleTop = controller.center.y + controller.height * .5f;
        float eyeHeight = Mathf.Min(
            Mathf.Lerp(walkingEyeHeight, SeatedEye, sitBlend), capsuleTop - .07f);
        playerCamera.transform.localPosition = Vector3.up * eyeHeight;

        if (trialCamera.enabled) trialCamera.enabled = false;

        Camera reaction = transform.Find("Courtroom Reaction Camera")?.GetComponent<Camera>();
        if (reaction != null) reaction.enabled = false;

        if (state == State.Walking) PlaceMarker();
    }

    private void Walk()
    {
        if (EscapePressed())
            SetCursor(false);
        else if (ClickPressed() && Cursor.lockState != CursorLockMode.Locked)
            SetCursor(true);

        if (Cursor.lockState == CursorLockMode.Locked)
            ApplyLook(MouseDelta(), false);

        Vector2 input = MoveInput();
        Vector3 flat = player.right * input.x + player.forward * input.y;
        float seconds = Mathf.Min(Time.deltaTime, .05f);
        MoveBody(flat * (walkSpeed * seconds), seconds);

        Vector3 difference = transform.InverseTransformPoint(seat.position)
            - transform.InverseTransformPoint(player.position);
        float flatDistance = new Vector2(difference.x, difference.z).magnitude;
        bool reached = flatDistance <= SitRange && Mathf.Abs(difference.y) <= .50f;

        if (reached && collision != null)
            reached = collision.CanReachSeat(controller, seat);

        if (Time.unscaledTime < seatRetryUntil)
        {
            instructions.text = L(
                "入座路線受阻，請從被告席旁的空位靠近",
                "The way to the seat is blocked. Approach from the open side.");
        }
        else if (reached)
        {
            instructions.text = L("已到被告席　按 E 入座", "Defendant's seat · Press E to sit");
            if (SeatPressed()) BeginSit();
        }
        else if (Cursor.lockState != CursorLockMode.Locked)
        {
            instructions.text = L(
                "點一下畫面轉頭　WASD 移動", "Click to look around · WASD to move");
        }
        else
        {
            instructions.text = L(
                "WASD 沿中央走道前進　前方右側是被告席",
                "Use WASD to walk down the aisle. Your seat is on the right.");
        }
    }

    private void MoveBody(Vector3 flatDisplacement, float seconds)
    {
        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -1.5f;

        verticalSpeed = Mathf.Max(-14f, verticalSpeed + Physics.gravity.y * seconds);
        controller.Move(flatDisplacement + Vector3.up * (verticalSpeed * seconds));
    }

    private void BeginSit()
    {
        state = State.Sitting;
        sitStarted = Time.unscaledTime;
        fromPosition = player.position;
        toPosition = seat.position;
        fromYaw = yaw;
        fromPitch = pitch;
        marker.gameObject.SetActive(false);

        foreach (Collider part in seat.GetComponentsInChildren<Collider>())
        {
            if (!part.enabled || part.isTrigger || Physics.GetIgnoreCollision(controller, part))
                continue;

            Physics.IgnoreCollision(controller, part, true);
            ignoredSeatParts.Add(part);
        }

        Transform judge = transform.Find("Judge");
        Vector3 focus = judge != null
            ? judge.TransformPoint(new Vector3(0f, 1.56f, 0f))
            : transform.TransformPoint(new Vector3(0f, 2f, 6f));
        Vector3 forward = transform.InverseTransformDirection(
            focus - (seat.position + transform.up * SeatedEye));

        seatYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        float horizontal = new Vector2(forward.x, forward.z).magnitude;
        seatPitch = -Mathf.Atan2(forward.y, horizontal) * Mathf.Rad2Deg;
        instructions.text = L("正在入座", "Taking your seat");
    }

    private void Sit()
    {
        float amount = Mathf.Clamp01((Time.unscaledTime - sitStarted) / SitDuration);
        sitBlend = Mathf.SmoothStep(0f, 1f, amount);

        Vector3 target = Vector3.Lerp(fromPosition, toPosition, sitBlend);
        Vector3 displacement = Vector3.ProjectOnPlane(target - player.position, Vector3.up);
        MoveBody(displacement, Mathf.Min(Time.unscaledDeltaTime, .05f));

        yaw = Mathf.LerpAngle(fromYaw, seatYaw, sitBlend);
        pitch = Mathf.Lerp(fromPitch, seatPitch, sitBlend);
        ApplyRotation();

        if (amount < 1f) return;

        Vector3 remaining = Vector3.ProjectOnPlane(toPosition - player.position, Vector3.up);
        if (remaining.sqrMagnitude > .09f * .09f)
        {
            RestoreSeatCollisions();
            state = State.Walking;
            sitBlend = 0f;
            seatRetryUntil = Time.unscaledTime + 1.5f;
            return;
        }

        state = State.Hearing;
        RevealHearing();
        SetCursor(false);
    }

    private void RevealHearing()
    {
        if (originalSpeaker != null) originalSpeaker.text = openingSpeaker;
        if (trialUI != null) trialUI.gameObject.SetActive(true);
        if (hud != null) hud.gameObject.SetActive(false);
    }

    private void LookFromSeat()
    {
        bool inspect = RightHeld() && !IsOpen("Case Review Window") &&
            !IsOpen("News Clip") && !IsOpen("Family Statement Video") &&
            !IsOpen("Family Aftermath");

        if (EscapePressed()) inspect = false;

        if (inspect != lookingFromSeat)
        {
            lookingFromSeat = inspect;
            SetCursor(inspect);
        }

        if (inspect) ApplyLook(MouseDelta(), true);
    }

    private bool IsOpen(string name)
    {
        Transform item = trialUI.Find(name);
        return item != null && item.gameObject.activeInHierarchy;
    }

    private void ApplyLook(Vector2 movement, bool seated)
    {
        yaw += movement.x * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - movement.y * mouseSensitivity, -65f, 65f);

        if (seated)
            yaw = seatYaw + Mathf.Clamp(Mathf.DeltaAngle(seatYaw, yaw), -150f, 150f);

        ApplyRotation();
    }

    private void ApplyRotation()
    {
        player.localRotation = Quaternion.Euler(0f, yaw, 0f);
        playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void PlaceMarker()
    {
        Vector3 point = playerCamera.WorldToViewportPoint(
            seat.TransformPoint(new Vector3(0f, 1.35f, 0f)));

        bool visible = point.z > 0f && point.x > .04f && point.x < .96f &&
            point.y > .18f && point.y < .93f;

        marker.gameObject.SetActive(visible);

        if (visible)
        {
            Vector2 anchor = new Vector2(point.x, point.y);
            marker.anchorMin = marker.anchorMax = anchor;
        }
    }

    private void BuildHud()
    {
        hud = MakeRect(transform, "Defendant Arrival UI", Vector2.zero, Vector2.one);
        Canvas canvas = hud.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.targetDisplay = trialCamera.targetDisplay;
        canvas.sortingOrder = 30;

        CanvasScaler scaler = hud.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform bar = MakeRect(
            hud, "Arrival Prompt", new Vector2(.18f, .055f), new Vector2(.82f, .14f));
        AddBackground(bar);
        instructions = AddText(bar, "", 27f);

        marker = MakeRect(hud, "Seat Marker", Vector2.zero, Vector2.zero);
        marker.sizeDelta = new Vector2(158, 48);
        AddBackground(marker);
        AddText(marker, L("被告席", "Defendant's Seat"), 24f);
    }

    private TMP_Text AddText(RectTransform parent, string text, float size)
    {
        RectTransform inner = MakeRect(
            parent, "Text", new Vector2(.04f, .08f), new Vector2(.96f, .92f));

        TMP_Text label = inner.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = originalSpeaker.font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .65f;
        label.fontSizeMax = size;
        label.color = new Color32(250, 230, 189, 255);
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static void AddBackground(RectTransform rect)
    {
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(22, 24, 31, 235);
        background.raycastTarget = false;
    }

    private static RectTransform MakeRect(
        Transform parent, string name, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private string L(string zh, string en) => chinese ? zh : en;

    private static void SetCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && ready)
        {
            lookingFromSeat = false;
            SetCursor(false);
        }
    }

    private void OnDisable()
    {
        if (!ready) return;
        ready = false;

        RestoreSeatCollisions();
        if (state != State.Hearing) RevealHearing();
        if (playerCamera != null) playerCamera.enabled = false;
        if (trialCamera != null) trialCamera.enabled = trialWasEnabled;
        if (runtimePlayer && player != null) Destroy(player.gameObject);
        if (hud != null) Destroy(hud.gameObject);

        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
    }

    private void RestoreSeatCollisions()
    {
        if (controller != null)
        {
            foreach (Collider part in ignoredSeatParts)
                if (part != null) Physics.IgnoreCollision(controller, part, false);
        }

        ignoredSeatParts.Clear();
    }

    private static Transform CreatePlayer(Transform court)
    {
        var body = new GameObject(PlayerName, typeof(CharacterController));
        body.transform.SetParent(court, false);
        body.transform.localPosition = Spawn;
        ConfigureCapsule(body.GetComponent<CharacterController>());
        return body.transform;
    }

    private static void ConfigureCapsule(CharacterController body)
    {
        body.height = 1.64f;
        body.radius = .29f;
        body.center = Vector3.up * (body.height * .5f);
        body.stepOffset = .18f;
        body.skinWidth = .03f;
        body.minMoveDistance = 0f;
        body.detectCollisions = true;
    }

    private static Transform CreateEye(Transform body)
    {
        var eye = new GameObject(CameraName, typeof(Camera));
        eye.transform.SetParent(body, false);
        eye.transform.localPosition = Vector3.up * 1.49f;
        eye.GetComponent<Camera>().enabled = false;
        return eye.transform;
    }

    private static Vector2 MoveInput()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        Keyboard keys = Keyboard.current;
        if (keys == null) return Vector2.zero;

        float x = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
        float y = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
#else
        float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
#endif

        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
    }

    private static Vector2 MouseDelta()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue() * .12f;
#else
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.1f;
#endif
    }

    private static bool SeatPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    private static bool ClickPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private static bool RightHeld()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
        return Input.GetMouseButton(1);
#endif
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Add First-Person Defendant")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        CourtroomStandalone court = null;

        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out court)) break;

        if (court == null)
        {
            EditorUtility.DisplayDialog(
                "找不到法庭",
                "請先開啟 Hierarchy 裡有 Standalone Courtroom 的場景。",
                "確定");
            return;
        }

        Material wood = court.transform.Find("Woodwork/Judge Bench")
            ?.GetComponent<Renderer>()?.sharedMaterial;

        if (wood == null)
        {
            Debug.LogError(
                "找不到法官桌材質，請確認目前開的是原本的法庭場景。", court);
            return;
        }

        Undo.IncrementCurrentGroup();
        int step = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add First-Person Defendant");

        if (!court.TryGetComponent<CourtroomFirstPerson>(out _))
            Undo.AddComponent<CourtroomFirstPerson>(court.gameObject);

        if (!court.TryGetComponent<CourtroomCollision>(out _))
            Undo.AddComponent<CourtroomCollision>(court.gameObject);

        Transform body = court.transform.Find(PlayerName);

        if (body == null)
        {
            body = CreatePlayer(court.transform);

            Transform preview = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform;
            preview.name = CapsulePreviewName;
            DestroyImmediate(preview.GetComponent<CapsuleCollider>());
            preview.SetParent(body, false);
            preview.localPosition = Vector3.up * .82f;
            preview.localScale = new Vector3(.58f, .82f, .58f);

            Undo.RegisterCreatedObjectUndo(body.gameObject, "Create Defendant Capsule");
        }
        else if (!body.TryGetComponent<CharacterController>(out _))
        {
            ConfigureCapsule(Undo.AddComponent<CharacterController>(body.gameObject));
        }

        if (body.Find(CameraName) == null)
            Undo.RegisterCreatedObjectUndo(CreateEye(body).gameObject, "Create Defendant Camera");

        if (court.transform.Find("Defendant Seat") == null)
        {
            Transform chair = new GameObject("Defendant Seat").transform;
            chair.SetParent(court.transform, false);
            chair.localPosition = new Vector3(.96f, 0f, -.78f);

            Material gold = court.transform.Find("Room/Scales Post")
                ?.GetComponent<Renderer>()?.sharedMaterial;

            SeatPart(chair, "Seat", wood,
                new Vector3(0f, .47f, 0f), new Vector3(.54f, .08f, .53f));
            SeatPart(chair, "Chair Back", wood,
                new Vector3(0f, .76f, -.235f), new Vector3(.54f, .54f, .08f));

            for (int side = -1; side <= 1; side += 2)
            {
                for (int end = -1; end <= 1; end += 2)
                {
                    SeatPart(chair, "Chair Leg", wood,
                        new Vector3(side * .21f, .22f, end * .20f),
                        new Vector3(.065f, .44f, .065f));
                }
            }

            GameObject strip = SeatPart(
                chair, "Seat Approach Marker", gold != null ? gold : wood,
                new Vector3(0f, .022f, .59f), new Vector3(.78f, .012f, .048f));

            DestroyImmediate(strip.GetComponent<Collider>());
            Undo.RegisterCreatedObjectUndo(chair.gameObject, "Place Defendant Seat");
        }

        Undo.CollapseUndoOperations(step);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = body.gameObject;
    }

    private static GameObject SeatPart(
        Transform parent, string name, Material material, Vector3 position, Vector3 size)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        item.GetComponent<Renderer>().sharedMaterial = material;
        return item;
    }
#endif
}