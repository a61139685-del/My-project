using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(140)]
[DisallowMultipleComponent]
public sealed class CourtroomOrderScene : MonoBehaviour
{
    [SerializeField] private AudioClip victimVoice;
    [SerializeField] private AudioClip familyOutburstVoice;
    [SerializeField] private AudioClip victimReplyVoice;
    [SerializeField] private AudioClip familyReplyVoice;
    [SerializeField] private AudioClip judgeOrderVoice;
    [SerializeField] private AudioClip judgeFollowUpVoice;

    private Transform trial, family, victim, judge, props, gavel;
    private Transform hips, focus;
    private Joint chest, head, rightArm, rightElbow, rightHand, leftArm, leftElbow;
    private Joint judgeArm, judgeElbow, judgeHand, judgeHead, judgeChest;
    private Joint victimHead;
    private Leg leftLeg, rightLeg;
    private Vector3 seatedHips, familyBase, seatedChest;
    private float riseHeight;
    private TMP_Text speaker, line, progress;
    private Button next, other;
    private bool playing, played, chinese, nextWasEnabled, otherWasEnabled, holdingGavel;
    private string previousSpeaker, previousLine;
    private Camera shot;
    private AudioSource voice, effects;
    private AudioClip knock, chair;
    private Vector3 strike, park, raised, palmOffset;
    private Quaternion strikeRotation, liftRotation, parkRotation;
    private float wristBlend, cameraHeight, focusWeight;
    private float gripSign;

    private void LateUpdate()
    {
        if (playing)
        {
            if (holdingGavel) AimArm();
            if (shot != null && focus == family)
                FrameFamily();
            return;
        }

        if (trial == null && !Bind()) return;
        if (!trial.gameObject.activeInHierarchy) return;

        string stage = progress.text ?? "";
        if (stage.StartsWith("1 / 6", System.StringComparison.Ordinal))
            played = false;

        string role = speaker.text;
        if (played || !stage.StartsWith("5 / 6", System.StringComparison.Ordinal) ||
            (role != "書記官 · 代讀" && role != "Court Clerk") || !next.interactable)
            return;

        Transform window = trial.Find("Case Review Window");
        if (window != null && window.gameObject.activeInHierarchy) return;

        StartCoroutine(PlayScene());
    }

    private bool Bind()
    {
        Transform ui = transform.Find("Trial UI");
        Transform panel = ui != null ? ui.Find("Dialogue Panel") : null;
        if (panel == null) return false;

        speaker = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        line = panel.Find("Dialogue")?.GetComponent<TMP_Text>();
        progress = panel.Find("Progress")?.GetComponent<TMP_Text>();
        next = panel.Find("Left Choice")?.GetComponent<Button>();
        other = panel.Find("Right Choice")?.GetComponent<Button>();
        family = transform.Find("Courtroom Ensemble/Family Member");
        victim = transform.Find("Courtroom Ensemble/Victim");
        judge = transform.Find("Judge");
        Transform counter = transform.Find("Woodwork/Judge Counter");
        Renderer top = counter != null ? counter.GetComponent<Renderer>() : null;

        if (speaker == null || line == null || progress == null || next == null ||
            family == null || victim == null || judge == null || top == null)
            return false;

        judgeArm = new Joint(judge, "RightArm");
        judgeElbow = new Joint(judge, "RightForeArm");
        judgeHand = new Joint(judge, "RightHand");
        judgeHead = new Joint(judge, "Head");
        judgeChest = new Joint(judge, "Spine1");
        chest = new Joint(family, "Spine1");
        head = new Joint(family, "Head");
        rightArm = new Joint(family, "RightArm");
        rightElbow = new Joint(family, "RightForeArm");
        rightHand = new Joint(family, "RightHand");
        leftArm = new Joint(family, "LeftArm");
        leftElbow = new Joint(family, "LeftForeArm");
        victimHead = new Joint(victim, "Head");

        hips = Bone(family, "Hips");
        leftLeg = new Leg(family, "Left");
        rightLeg = new Leg(family, "Right");

        BuildGavel(counter, top.sharedMaterial);
        voice = AddAudio();
        effects = AddAudio();
        knock = MakeEffect(false);
        chair = MakeEffect(true);
        trial = ui;
        return true;
    }

    private IEnumerator PlayScene()
    {
        playing = played = true;
        previousSpeaker = speaker.text;
        previousLine = line.text;
        chinese = previousSpeaker == "書記官 · 代讀";
        nextWasEnabled = next.interactable;
        otherWasEnabled = other != null && other.interactable;
        next.interactable = false;
        if (other != null) other.interactable = false;

        CaptureFamily();
        victimHead.Capture();
        CreateShot();

        Cut(new Vector3(2.35f, 1.85f, 1.15f), victim.TransformPoint(0f, 1.52f, 0f), 38f);
        SetLine("被害人", "Victim",
            "事故到現在，我還要定期回診。我想自己把那天發生的事說完。",
            "I still have follow-up appointments after the incident. I want to tell the court what happened in my own words.");
        yield return Hold(victimVoice, 3.8f);

        effects.PlayOneShot(chair, .5f);
        FocusFamily(37f);
        SetLine("被害人家屬", "Victim's Family",
            "從那天開始，他每次回診，我都得想辦法換班。你知道我們現在怎麼過日子嗎？",
            "Since that day, every follow-up appointment means rearranging my shifts. Do you know what our days are like now?");
        PlayVoice(familyOutburstVoice);
        yield return AnimateFamily(Duration(familyOutburstVoice, 3.8f), true);

        Cut(new Vector3(2.35f, 1.85f, 1.15f), victim.TransformPoint(0f, 1.52f, 0f), 38f);
        SetLine("被害人", "Victim",
            "我知道你很生氣。可是我就在這裡，我想自己把話說完！",
            "I know you're angry. But I'm here and I want to finish in my own words!");
        victimHead.Pose(1f, 16f, 0f);
        yield return Hold(victimReplyVoice, 3.3f);
        victimHead.Reset();

        FocusFamily(35f);
        SetLine("被害人家屬", "Victim's Family",
            "我就是怕沒人聽見！難道要等到有人回不了家，才算嚴重嗎？",
            "I'm afraid no one's listening! Does someone have to die before this is taken seriously?");
        PlayVoice(familyReplyVoice);
        yield return AnimateFamily(Duration(familyReplyVoice, 3.5f), false);

        Cut(new Vector3(.72f, 2.20f, 3.46f),
            transform.TransformPoint(0f, 1.99f, 5.66f), 38f);
        speaker.text = chinese ? "審判長" : "Presiding Judge";
        line.text = "";
        StopVoice();
        yield return Swing();

        effects.PlayOneShot(knock, .8f);
        SetLine("審判長", "Presiding Judge", "肅靜！", "Order!");
        PlayVoice(judgeOrderVoice);
        yield return MoveGavel(strike + Vector3.up * .025f, liftRotation, 1f, .12f);
        yield return new WaitForSecondsRealtime(Duration(judgeOrderVoice, .81f) - .12f);

        SetLine("審判長", "Presiding Judge",
            "請家屬先坐下。書記官，請記錄方才的情形。接下來請各方依序發言。",
            "Please be seated. Clerk, note the interruption. The parties will speak in turn.");
        PlayVoice(judgeFollowUpVoice);
        yield return MoveGavel(park + Vector3.up * .06f, parkRotation, 1f, .36f);
        yield return MoveGavel(park, parkRotation, 1f, .26f);
        yield return MoveGavel(park, parkRotation, 0f, .31f);
        ReleaseGavel();

        FocusFamily(38f);
        yield return Tween(.78f,
            t => FamilyPose(1f - Ease(t), 9f * Mathf.Sin(Mathf.PI * t), 0f, 0f, 9f));
        ResetFamily();

        Cut(new Vector3(.72f, 2.20f, 3.46f),
            transform.TransformPoint(0f, 1.99f, 5.66f), 38f);
        yield return new WaitForSecondsRealtime(Duration(judgeFollowUpVoice, 4f) - 1.71f);

        EndScene(false);
        GetComponent<CourtroomFamilyAftermath>()?.Open();
    }

    private IEnumerator AnimateFamily(float duration, bool rise)
    {
        if (rise)
        {
            yield return Tween(.78f, t => FamilyPose(
                Ease((t - .20f) / .80f), 16f * Mathf.Sin(Mathf.PI * t), 0f, 0f, 5f * Ease(t)));
            duration -= .78f;
        }

        yield return Tween(duration, t =>
        {
            float first = Pulse(t, .04f, .35f, .65f);
            float second = Pulse(t, .49f, .76f, .98f);
            float right = rise ? .80f * first + .56f * second : .48f * first + .82f * second;
            float left = rise ? .24f * second : .54f * second + .32f * first;
            FamilyPose(1f, 4f * right + 5f * left, right, left, 5f + (rise ? 8f : -10f) * right);
        });
    }

    private void CaptureFamily()
    {
        familyBase = family.localPosition;
        if (hips != null) seatedHips = hips.localPosition;

        seatedChest = family.InverseTransformPoint(chest.Bone != null
            ? chest.Bone.position : family.TransformPoint(0f, 1.18f, 0f));

        foreach (Joint part in new[] { chest, head, rightArm, rightElbow, rightHand, leftArm, leftElbow })
            part.Capture();

        if (hips != null && leftLeg.Ready && rightLeg.Ready)
        {
            float roomToRise = Mathf.Min(leftLeg.Capture(), rightLeg.Capture());
            riseHeight = Mathf.Clamp(roomToRise, .02f, .58f * family.lossyScale.y);
        }
    }

    private void FamilyPose(float standing, float lean, float right, float left, float glance)
    {
        focusWeight = standing;
        if (hips != null && leftLeg.Ready && rightLeg.Ready)
        {
            hips.localPosition = seatedHips;
            float crouch = Mathf.Sin(Mathf.PI * standing);
            hips.position += family.up * (riseHeight * standing - .035f * crouch);
            hips.position -= family.forward * (.10f * crouch + .24f * standing);

            if (standing > 0f)
            {
                leftLeg.Plant();
                rightLeg.Plant();
            }
            else
            {
                leftLeg.Reset();
                rightLeg.Reset();
            }
        }
        else
        {
            family.localPosition = familyBase + Vector3.up * (.13f * standing);
        }

        chest.Pose(-lean, -8f * right + 9f * left, 3f * left - 3f * right);
        head.Pose(lean * .52f - 2f * right, glance, -3f * right);
        rightArm.Pose(34f * right, 11f * right, -10f * right);
        rightElbow.Pose(49f * right, 10f * right, 0f);
        rightHand.Pose(10f * right, 0f, 7f * right);
        leftArm.Pose(25f * left, -12f * left, 11f * left);
        leftElbow.Pose(45f * left, -7f * left, 0f);
    }

    private void ResetFamily()
    {
        FamilyPose(0f, 0f, 0f, 0f, 0f);
    }

    private void FocusFamily(float fov)
    {
        Cut(new Vector3(.85f, 1.78f, -1.20f),
            family.TransformPoint(0f, 1.35f, 0f), fov);
        focus = family;
        cameraHeight = CurrentFamilyHeight();
        FrameFamily();
    }

    private float CurrentFamilyHeight()
    {
        if (head.Bone != null)
            return family.InverseTransformPoint(head.Bone.position).y - .13f;

        return seatedChest.y + .13f + .18f * focusWeight;
    }

    private void FrameFamily()
    {
        cameraHeight = Mathf.Lerp(cameraHeight, CurrentFamilyHeight(),
            1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        shot.transform.LookAt(family.TransformPoint(0f, cameraHeight, 0f), transform.up);
        shot.transform.Rotate(4f, 0f, 0f, Space.Self);
    }

    private void BuildGavel(Transform counter, Material wood)
    {
        props = NewChild(transform, "Judge Gavel Props");

        Vector3 surface = transform.InverseTransformPoint(counter.TransformPoint(0f, .5f, .39f));
        float shoulder = judgeArm.Bone != null
            ? transform.InverseTransformPoint(judgeArm.Bone.position).x : .23f;
        gripSign = shoulder >= 0f ? 1f : -1f;
        surface.x = shoulder - .10f * gripSign;

        Cylinder(props, "Sound Block", wood, surface + Vector3.up * .0225f,
            new Vector3(.25f, .0225f, .25f), Quaternion.identity);

        strike = surface + new Vector3(.16f * gripSign, .096f, 0f);
        park = strike + new Vector3(.13f * gripSign, -.054f, .035f);
        raised = strike + new Vector3(-.035f * gripSign, .24f, .05f);

        strikeRotation = Quaternion.Euler(0f, 90f * gripSign, 0f);
        parkRotation = strikeRotation * Quaternion.Euler(0f, 0f, 90f);
        liftRotation = strikeRotation * Quaternion.Euler(24f, 0f, 0f);

        gavel = NewChild(props, "Gavel");
        gavel.SetLocalPositionAndRotation(park, parkRotation);
        Cylinder(gavel, "Handle", wood, new Vector3(0f, 0f, -.049f),
            new Vector3(.035f, .106f, .035f), Quaternion.Euler(90f, 0f, 0f));
        Cylinder(gavel, "Head", wood, new Vector3(0f, 0f, -.16f),
            new Vector3(.084f, .051f, .084f), Quaternion.identity);
    }

    private IEnumerator Swing()
    {
        judgeArm.Capture();
        judgeElbow.Capture();
        judgeHand.Capture();
        judgeHead.Capture();
        judgeChest.Capture();
        wristBlend = 0f;

        if (judgeHand.Bone != null)
        {
            Transform middle = Bone(judge, "RightHandMiddle1");
            palmOffset = middle != null
                ? judgeHand.Bone.InverseTransformPoint(middle.position) * .64f
                : Vector3.zero;
        }

        holdingGavel = true;
        yield return MoveGavel(park, parkRotation, 1f, .31f);
        yield return MoveGavel(raised, liftRotation, 1f, .43f);
        yield return MoveGavel(strike, strikeRotation, 1f, .13f, true);
    }

    private IEnumerator MoveGavel(
        Vector3 to, Quaternion rotation, float grip, float time, bool strikeFast = false)
    {
        Vector3 start = gavel.localPosition;
        Quaternion startRot = gavel.localRotation;
        float startGrip = wristBlend;

        yield return Tween(time, t =>
        {
            float k = strikeFast ? t * t : Ease(t);
            gavel.SetLocalPositionAndRotation(Vector3.Lerp(start, to, k),
                Quaternion.Slerp(startRot, rotation, k));
            wristBlend = Mathf.Lerp(startGrip, grip, k);
        });
    }

    private void AimArm()
    {
        if (judgeArm.Bone == null || judgeElbow.Bone == null || judgeHand.Bone == null) return;

        judgeArm.Reset();
        judgeElbow.Reset();
        judgeHand.Reset();
        judgeChest.Pose(-11f * wristBlend, 2f * wristBlend * gripSign, 0f);

        Transform wrist = judgeHand.Bone;
        Quaternion idleRotation = wrist.rotation;
        Vector3 palm = wrist.TransformVector(palmOffset);
        Vector3 handForward = -transform.forward - .24f * transform.up;
        Quaternion guided = palm.sqrMagnitude > .000001f
            ? Quaternion.FromToRotation(palm, handForward) * idleRotation : idleRotation;

        Vector3 target = gavel.position - guided * Vector3.Scale(wrist.lossyScale, palmOffset);
        Vector3 handTarget = Vector3.Lerp(wrist.position, target, wristBlend);

        Solve(judgeArm.Bone, judgeElbow.Bone, wrist, handTarget,
            -judge.up + transform.right * (.65f * gripSign));

        wrist.rotation = Quaternion.Slerp(wrist.rotation, guided, wristBlend);
        judgeHead.Pose(1.5f * wristBlend, -7f * wristBlend, 0f);
    }

    private void ReleaseGavel()
    {
        if (!holdingGavel) return;

        holdingGavel = false;
        judgeArm.Reset();
        judgeElbow.Reset();
        judgeHand.Reset();
        judgeHead.Reset();
        judgeChest.Reset();
    }

    private static void Solve(
        Transform top, Transform middle, Transform end, Vector3 target, Vector3 pole)
    {
        Vector3 start = top.position;
        Vector3 delta = target - start;
        float a = Vector3.Distance(start, middle.position);
        float b = Vector3.Distance(middle.position, end.position);

        if (a < .005f || b < .005f || delta.sqrMagnitude < .000001f) return;

        Vector3 direction = delta.normalized;
        float reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;

        if (bend.sqrMagnitude < .001f)
            bend = Vector3.ProjectOnPlane(middle.position - start, direction).normalized;

        float along = (a * a + reach * reach - b * b) / (2f * reach);
        Vector3 elbow = start + direction * along
            + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));

        top.rotation = Quaternion.FromToRotation(middle.position - start, elbow - start)
            * top.rotation;
        middle.rotation = Quaternion.FromToRotation(end.position - middle.position,
            start + reach * direction - middle.position) * middle.rotation;
    }

    private static IEnumerator Tween(float seconds, System.Action<float> sample)
    {
        float start = Time.unscaledTime;
        for (float t = 0f; t < 1f; t = (Time.unscaledTime - start) / seconds)
        {
            sample(t);
            yield return null;
        }

        sample(1f);
    }

    private static float Ease(float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }

    private static float Pulse(float t, float start, float peak, float end)
    {
        return Ease((t - start) / (peak - start)) * (1f - Ease((t - peak) / (end - peak)));
    }

    private void CreateShot()
    {
        Camera source = transform.Find("Defendant Player/Defendant Camera")?.GetComponent<Camera>();
        if (source == null || !source.isActiveAndEnabled)
            source = transform.Find("Trial Camera")?.GetComponent<Camera>();

        float depth = source != null ? source.depth : 0f;
        int display = source != null ? source.targetDisplay : 0;

        foreach (Camera view in Camera.allCameras)
        {
            if (view.targetDisplay == display && view.targetTexture == null)
                depth = Mathf.Max(depth, view.depth);
        }

        shot = NewChild(transform, "Court Order Shot").gameObject.AddComponent<Camera>();
        if (source != null) shot.CopyFrom(source);

        shot.enabled = true;
        shot.depth = depth + 10f;
        shot.targetDisplay = display;
        shot.targetTexture = null;
        shot.clearFlags = CameraClearFlags.SolidColor;
        shot.backgroundColor = new Color32(17, 24, 32, 255);
        shot.nearClipPlane = .05f;
    }

    private void Cut(Vector3 localPosition, Vector3 target, float fov)
    {
        focus = null;
        shot.transform.position = transform.TransformPoint(localPosition);
        shot.transform.LookAt(target, transform.up);
        shot.transform.Rotate(4f, 0f, 0f, Space.Self);
        shot.fieldOfView = fov;
    }

    private void SetLine(string zhRole, string enRole, string zh, string en)
    {
        speaker.text = chinese ? zhRole : enRole;
        line.text = chinese ? zh : en;
    }

    private IEnumerator Hold(AudioClip clip, float seconds)
    {
        PlayVoice(clip);
        yield return new WaitForSecondsRealtime(Duration(clip, seconds));
    }

    private void PlayVoice(AudioClip clip)
    {
        StopVoice();
        if (clip != null) voice.PlayOneShot(clip);
    }

    private void StopVoice()
    {
        if (voice != null) voice.Stop();
    }

    private static float Duration(AudioClip clip, float fallback)
    {
        return clip != null ? Mathf.Max(fallback, clip.length + .12f) : fallback;
    }

    private AudioSource AddAudio()
    {
        AudioSource source = props.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    private static AudioClip MakeEffect(bool scrape)
    {
        const int rate = 24000;
        var samples = new float[rate / 3];
        var random = new System.Random(scrape ? 32 : 53);

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            float edge = Mathf.Clamp01(i / 35f) * Mathf.Clamp01((samples.Length - i) / 600f);

            if (scrape)
            {
                samples[i] = edge * Mathf.Exp(-9f * t)
                    * (.19f * noise + .10f * Mathf.Sin(2f * Mathf.PI * (141f * t - 87f * t * t)));
            }
            else
            {
                samples[i] = edge * (.20f * noise * Mathf.Exp(-180f * t)
                    + .44f * Mathf.Sin(2f * Mathf.PI * 155f * t) * Mathf.Exp(-34f * t)
                    + .16f * Mathf.Sin(2f * Mathf.PI * 424f * t) * Mathf.Exp(-52f * t));
            }
        }

        AudioClip clip = AudioClip.Create(scrape ? "Chair Scrape" : "Gavel Strike",
            samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static Transform Bone(Transform actor, string name)
    {
        foreach (Transform part in actor.GetComponentsInChildren<Transform>())
            if (part.name == "genSuit_" + name || part.name == name)
                return part;

        return null;
    }

    private sealed class Joint
    {
        public Transform Bone { get; }
        private readonly Transform actor;
        private Quaternion rest;

        public Joint(Transform actor, string name)
        {
            this.actor = actor;
            Bone = CourtroomOrderScene.Bone(actor, name);
        }

        public void Capture()
        {
            if (Bone != null) rest = Bone.localRotation;
        }

        public void Reset()
        {
            if (Bone != null) Bone.localRotation = rest;
        }

        public void Pose(float pitch, float yaw, float roll)
        {
            if (Bone == null) return;

            Quaternion offset = Quaternion.Euler(pitch, yaw, roll);
            Quaternion basis = Quaternion.Inverse(Bone.parent.rotation) * actor.rotation;
            Bone.localRotation = basis * offset * Quaternion.Inverse(basis) * rest;
        }
    }

    private sealed class Leg
    {
        private readonly Transform actor, thigh, shin, foot;
        private Quaternion thighRest, shinRest, footRest, shoeRotation;
        private Vector3 shoePosition;

        public bool Ready => thigh != null && shin != null && foot != null;

        public Leg(Transform actor, string side)
        {
            this.actor = actor;
            thigh = Bone(actor, side + "UpLeg");
            shin = Bone(actor, side + "Leg");
            foot = Bone(actor, side + "Foot");
        }

        public float Capture()
        {
            thighRest = thigh.localRotation;
            shinRest = shin.localRotation;
            footRest = foot.localRotation;
            shoePosition = foot.position;
            shoeRotation = foot.rotation;

            float length = Vector3.Distance(thigh.position, shin.position)
                + Vector3.Distance(shin.position, foot.position);
            Vector3 relative = thigh.position - shoePosition - actor.forward * .24f;
            Vector3 flat = Vector3.ProjectOnPlane(relative, actor.up);
            float usable = length * .97f;

            return Mathf.Sqrt(Mathf.Max(0f, usable * usable - flat.sqrMagnitude))
                - Vector3.Dot(relative, actor.up);
        }

        public void Plant()
        {
            Reset();
            Solve(thigh, shin, foot, shoePosition, -actor.forward);
            foot.rotation = shoeRotation;
        }

        public void Reset()
        {
            thigh.localRotation = thighRest;
            shin.localRotation = shinRest;
            foot.localRotation = footRest;
        }
    }

    private void EndScene(bool interrupted)
    {
        if (!playing) return;

        playing = false;
        ReleaseGavel();
        StopVoice();
        if (effects != null) effects.Stop();
        ResetFamily();
        victimHead.Reset();

        if (gavel != null)
            gavel.SetLocalPositionAndRotation(park, parkRotation);

        if (shot != null)
        {
            shot.enabled = false;
            Destroy(shot.gameObject);
        }

        if (interrupted && speaker != null && line != null)
        {
            speaker.text = previousSpeaker;
            line.text = previousLine;
        }

        if (next != null) next.interactable = nextWasEnabled;
        if (other != null) other.interactable = otherWasEnabled;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndScene(true);
    }

    private void OnDestroy()
    {
        if (props != null) Destroy(props.gameObject);
        if (knock != null) Destroy(knock);
        if (chair != null) Destroy(chair);
    }

    private static Transform NewChild(Transform parent, string name)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static void Cylinder(Transform parent, string name, Material material,
        Vector3 position, Vector3 size, Quaternion rotation)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.transform.localRotation = rotation;
        part.GetComponent<Renderer>().sharedMaterial = material;
        part.GetComponent<Collider>().enabled = false;
    }
}