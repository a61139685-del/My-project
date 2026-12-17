using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(350)]
[DisallowMultipleComponent]
public sealed class CourtroomSpeakerCamera : MonoBehaviour
{
    [Header("選填：拖入場景中的角色物件")]
    [SerializeField] private Transform prosecutor;
    [SerializeField] private Transform clerk;

    [Header("轉頭看向被告")]
    [SerializeField] private bool lookAtDefendant = true;
    [SerializeField, Range(15f, 75f)] private float maxHeadYaw = 60f;

    private const string CourtroomCast = "Courtroom Ensemble/";

    private Transform trialUI;
    private TMP_Text speaker;
    private Camera eyeCamera;
    private float seatedFov;

    private Transform judge, lawyer, victim, family, jury;
    private Transform prosecutorDesk, clerkDesk;
    private Transform targetActor, targetHead, targetDesk;
    private Transform[] jurorHeads;
    private string lastSpeaker;
    private bool groupShot;

    private HeadLook currentLook, judgeLook, victimLook, familyLook;
    private readonly List<HeadLook> headLooks = new List<HeadLook>();

    private void Update()
    {
        // 在其他動畫更新之前，撤掉上一幀加上的轉頭角度。
        foreach (HeadLook look in headLooks)
            look.Restore();
    }

    private void LateUpdate()
    {
        if ((trialUI == null || eyeCamera == null || speaker == null) && !Bind())
            return;

        float dt = Time.unscaledDeltaTime;

        if (!trialUI.gameObject.activeInHierarchy || !eyeCamera.isActiveAndEnabled ||
            ModalIsOpen())
        {
            UpdateHeadLooks(null, dt);
            return;
        }

        string role = (speaker.text ?? "").Trim();
        if (role != lastSpeaker)
        {
            lastSpeaker = role;
            SelectSpeaker(role);
        }

        if (transform.Find("Court Order Shot") is Transform orderShot &&
            orderShot.TryGetComponent(out Camera cinematic) &&
            cinematic.isActiveAndEnabled)
        {
            // 保留爭吵橋段的鏡頭，讓正在被拍攝的角色看向被告席。
            UpdateHeadLooks(FocusInOrderShot(cinematic), dt);
            return;
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            eyeCamera.fieldOfView = Mathf.MoveTowards(
                eyeCamera.fieldOfView, seatedFov, 150f * dt);
            UpdateHeadLooks(null, dt);
            return;
        }

        if (!TryGetFocus(out Vector3 focus))
        {
            UpdateHeadLooks(null, dt);
            return;
        }

        Transform eye = eyeCamera.transform;
        Vector3 direction = focus - eye.position;
        float distance = direction.magnitude;

        if (distance < .15f)
        {
            UpdateHeadLooks(null, dt);
            return;
        }

        float height = groupShot ? 2.15f : 1.60f;
        float width = groupShot ? 3.35f : 1.30f;
        float frameHeight = Mathf.Max(height, width / Mathf.Max(.30f, eyeCamera.aspect));
        float targetFov = Mathf.Clamp(
            2f * Mathf.Atan(frameHeight / (2f * distance)) * Mathf.Rad2Deg,
            14f, seatedFov);

        // 稍微抬高人物在畫面中的位置，避開下方對話框。
        float tilt = Mathf.Atan(.26f * Mathf.Tan(targetFov * .5f * Mathf.Deg2Rad))
            * Mathf.Rad2Deg;
        Quaternion aim = Quaternion.LookRotation(direction, transform.up)
            * Quaternion.Euler(tilt, 0f, 0f);

        eye.rotation = Quaternion.RotateTowards(eye.rotation, aim, 260f * dt);

        float angleLeft = Quaternion.Angle(eye.rotation, aim);
        float lens = angleLeft > 12f ? seatedFov : targetFov;
        eyeCamera.fieldOfView = Mathf.MoveTowards(eyeCamera.fieldOfView, lens, 110f * dt);

        UpdateHeadLooks(currentLook, dt);
    }

    private bool Bind()
    {
        Transform ui = transform.Find("Trial UI");
        Transform eye = transform.Find("Defendant Player/Defendant Camera");

        TMP_Text label = ui != null
            ? ui.Find("Dialogue Panel/Speaker")?.GetComponent<TMP_Text>()
            : null;
        Camera camera = eye != null ? eye.GetComponent<Camera>() : null;
        if (label == null || camera == null) return false;

        eyeCamera = camera;
        seatedFov = camera.fieldOfView;
        speaker = label;
        trialUI = ui;

        judge = transform.Find("Judge");
        lawyer = transform.Find("Defense Lawyer");
        victim = transform.Find(CourtroomCast + "Victim");
        family = transform.Find(CourtroomCast + "Family Member");
        jury = transform.Find(CourtroomCast + "Jury");

        judgeLook = GetLook(judge, FindHead(judge));
        victimLook = GetLook(victim, FindHead(victim));
        familyLook = GetLook(family, FindHead(family));

        if (prosecutor == null) prosecutor = transform.Find("Prosecutor");
        if (clerk == null) clerk = transform.Find("Court Clerk");
        if (clerk == null) clerk = transform.Find("Clerk");

        clerkDesk = transform.Find("Woodwork/Clerk Desk");
        Transform woodwork = transform.Find("Woodwork");
        if (woodwork != null)
        {
            foreach (Transform item in woodwork)
            {
                if (item.name != "Counsel Table" || item.localPosition.x <= 0f)
                    continue;

                prosecutorDesk = item;
                break;
            }
        }

        if (jury != null)
        {
            jurorHeads = new Transform[jury.childCount];
            for (int i = 0; i < jurorHeads.Length; i++)
                jurorHeads[i] = FindHead(jury.GetChild(i));
        }

        lastSpeaker = null;
        return true;
    }

    private void SelectSpeaker(string role)
    {
        targetActor = null;
        targetDesk = null;
        groupShot = false;

        switch (role)
        {
            case "審判長":
            case "法官":
            case "Presiding Judge":
                targetActor = judge;
                break;

            case "辯護律師":
            case "Defense Lawyer":
                targetActor = lawyer;
                break;

            case "檢察官":
            case "Prosecutor":
                targetActor = prosecutor;
                targetDesk = prosecutorDesk;
                break;

            case "書記官 · 代讀":
            case "書記官":
            case "Court Clerk":
                targetActor = clerk;
                targetDesk = clerkDesk;
                break;

            case "被害人":
            case "Victim":
                targetActor = victim;
                break;

            case "被害人家屬":
            case "Victim's Family":
                targetActor = family;
                break;

            case "陪審席":
            case "陪審團":
            case "旁聽席":
            case "Jury Box":
            case "Public Gallery":
                targetActor = jury;
                groupShot = true;
                break;
        }

        targetHead = groupShot ? null : FindHead(targetActor);
        currentLook = GetLook(targetActor, targetHead);
    }

    private HeadLook GetLook(Transform actor, Transform head)
    {
        if (head == null) return null;

        foreach (HeadLook look in headLooks)
        {
            if (look.Head == head) return look;
        }

        var result = new HeadLook(actor, head);
        headLooks.Add(result);
        return result;
    }

    private HeadLook FocusInOrderShot(Camera camera)
    {
        if (IsFramed(camera, currentLook)) return currentLook;
        if (IsFramed(camera, familyLook)) return familyLook;
        if (IsFramed(camera, victimLook)) return victimLook;

        return IsFramed(camera, judgeLook) ? judgeLook : null;
    }

    private static bool IsFramed(Camera camera, HeadLook look)
    {
        if (look == null || look.Head == null) return false;

        Vector3 at = camera.WorldToViewportPoint(look.Head.position);
        return at.z > camera.nearClipPlane && at.x > .12f && at.x < .88f &&
            at.y > .32f && at.y < .97f;
    }

    private void UpdateHeadLooks(HeadLook active, float dt)
    {
        Vector3 defendantEye = eyeCamera.transform.position;

        foreach (HeadLook look in headLooks)
            look.Apply(defendantEye, lookAtDefendant && look == active, maxHeadYaw, dt);
    }

    private bool TryGetFocus(out Vector3 focus)
    {
        if (targetActor != null && targetActor.gameObject.activeInHierarchy)
        {
            if (groupShot)
            {
                Vector3 total = Vector3.zero;
                int count = 0;

                foreach (Transform head in jurorHeads)
                {
                    if (head == null || !head.gameObject.activeInHierarchy) continue;
                    total += head.position;
                    count++;
                }

                focus = count > 0
                    ? total / count
                    : targetActor.TransformPoint(.35f, 1.25f, 0f);
                focus -= transform.up * .14f;
            }
            else
            {
                Vector3 head = targetHead != null
                    ? targetHead.position
                    : targetActor.TransformPoint(0f, 1.6f, 0f);

                focus = head - transform.up * (targetActor == judge ? .10f : .21f);
            }

            return true;
        }

        if (targetDesk != null)
        {
            focus = targetDesk.TransformPoint(0f, .99f, 0f);
            return true;
        }

        focus = default;
        return false;
    }

    private bool ModalIsOpen()
    {
        return IsOpen("Case Review Window") || IsOpen("News Clip") ||
            IsOpen("Family Statement Video");
    }

    private bool IsOpen(string childName)
    {
        Transform panel = trialUI.Find(childName);
        return panel != null && panel.gameObject.activeInHierarchy;
    }

    private static Transform FindHead(Transform actor)
    {
        if (actor == null) return null;

        Animator animator = actor.GetComponentInChildren<Animator>();
        if (animator != null && animator.avatar != null &&
            animator.avatar.isValid && animator.isHuman)
        {
            Transform humanoidHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (humanoidHead != null) return humanoidHead;
        }

        Transform fallback = null;
        foreach (Transform part in actor.GetComponentsInChildren<Transform>())
        {
            if (part.name == "genSuit_Head") return part;
            if (part.name == "Head" && fallback == null) fallback = part;
        }

        return fallback;
    }

    private void OnDisable()
    {
        if (eyeCamera != null) eyeCamera.fieldOfView = seatedFov;

        foreach (HeadLook look in headLooks)
            look.Restore();
    }

    private sealed class HeadLook
    {
        private readonly Transform actor;
        public Transform Head { get; }

        private float yaw, pitch;
        private Quaternion animatedPose, appliedPose;
        private bool applied;

        public HeadLook(Transform actor, Transform head)
        {
            this.actor = actor;
            Head = head;
        }

        public void Restore()
        {
            if (!applied || Head == null) return;

            if (Quaternion.Angle(Head.localRotation, appliedPose) < .05f)
                Head.localRotation = animatedPose;

            applied = false;
        }

        public void Apply(Vector3 eye, bool active, float limit, float dt)
        {
            if (Head == null || !Head.gameObject.activeInHierarchy) return;
            Restore();

            // 現有法庭角色和 genSuit 都以角色根物件的 -Z 為正面。
            Quaternion facing = Quaternion.LookRotation(-actor.forward, actor.up);
            Vector3 direction = Quaternion.Inverse(facing) * (eye - Head.position);
            float flatDistance = new Vector2(direction.x, direction.z).magnitude;
            bool canLook = active && direction.sqrMagnitude > .01f;

            float desiredYaw = canLook
                ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg
                : 0f;
            float desiredPitch = canLook
                ? -Mathf.Atan2(direction.y, flatDistance) * Mathf.Rad2Deg
                : 0f;

            float smoothing = 1f - Mathf.Exp(-8f * dt);
            yaw = Mathf.Lerp(yaw, Mathf.Clamp(desiredYaw, -limit, limit), smoothing);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(desiredPitch, -22f, 22f), smoothing);

            if (Mathf.Abs(yaw) + Mathf.Abs(pitch) < .03f) return;

            Quaternion turn = facing * Quaternion.Euler(pitch, yaw, 0f)
                * Quaternion.Inverse(facing);

            animatedPose = Head.localRotation;
            Head.rotation = turn * Head.rotation;
            appliedPose = Head.localRotation;
            applied = true;
        }
    }
}