using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class CourtroomEnsemble : MonoBehaviour
{
    [SerializeField] private AudioClip courtroomAmbience;
    [SerializeField] private AudioClip familyVoice;
    [SerializeField] private AudioClip judgeVoice;
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = .32f;

    private const string GroupName = "Courtroom Ensemble";
    private enum Beat { Waiting, Victim, Family, Jury, Judge }

    private ChairPose familyPose;
    private Transform victim, family, jury;
    private Transform victimHead, familyHead, familyElbow;
    private Quaternion victimHeadRest, familyHeadRest, familyElbowRest;
    private Transform[] jurorHeads;
    private Quaternion[] jurorRest;

    private TMP_Text speaker, dialogue, progress;
    private Button next, other;
    private bool nextEnabled, otherEnabled;
    private bool chinese, played, ready, chairCuePlayed;
    private Beat beat;
    private float started;

    private Camera mainCamera, insertCamera;
    private bool mainWasEnabled;
    private AudioSource bed, effect;
    private AudioListener addedListener;
    private AudioClip generatedRoom, generatedChair;

    private void LateUpdate()
    {
        if (!ready && !Bind()) return;
        if (speaker == null || progress == null || dialogue == null) return;

        if (bed != null)
        {
            float gain = beat != Beat.Waiting && chairCuePlayed ? .35f : 1f;
            bed.volume = Mathf.MoveTowards(
                bed.volume, ambienceVolume * gain, 1.2f * Time.unscaledDeltaTime);
        }

        if (beat == Beat.Waiting)
        {
            chairCuePlayed = false;
            if (progress.text.StartsWith("1 / 6", StringComparison.Ordinal))
                played = false;

            bool clerk = speaker.text == "書記官 · 代讀" || speaker.text == "Court Clerk";
            if (!played && clerk && progress.text.StartsWith("5 / 6", StringComparison.Ordinal))
                Begin();
            return;
        }

        float elapsed = Time.unscaledTime - started;
        switch (beat)
        {
            case Beat.Victim:
                if (elapsed >= .6f && dialogue.text == "……")
                {
                    dialogue.text = chinese
                        ? "事故後，車子送修。我每天得提早出門，家裡接送的安排也全都變了。"
                        : "After the crash my car went in for repairs. I leave early now, and my family had to rearrange their rides.";
                }

                RotateBone(victimHead, victimHeadRest, victim.right, 3f * Mathf.Sin(elapsed * 3f));

                if (!chairCuePlayed && elapsed >= 2.90f)
                {
                    chairCuePlayed = true;
                    effect.PlayOneShot(generatedChair, .42f);
                }

                if (elapsed >= 3.2f) ShowFamily();
                break;

            case Beat.Family:
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .65f));
                familyPose?.Apply(1f - rise);
                RotateBone(familyHead, familyHeadRest, family.right, 6f * Mathf.Sin(elapsed * 6f));
                float emphasis = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / 3.8f));
                RotateBone(familyElbow, familyElbowRest, family.right, 42f * emphasis);

                if (insertCamera != null)
                    insertCamera.transform.LookAt(family.TransformPoint(
                        new Vector3(0, Mathf.Lerp(1.25f, 1.60f, rise), 0)));

                if (elapsed >= Duration(familyVoice, 4.5f)) ShowJury();
                break;

            case Beat.Jury:
                familyPose?.Apply(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 1.1f)));
                TurnJurors(28f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .7f)));
                if (elapsed >= 1.4f) ShowJudge();
                break;

            case Beat.Judge:
                if (elapsed >= Duration(judgeVoice, 2.4f)) Finish();
                break;
        }
    }

    private bool Bind()
    {
        Transform panel = transform.Find("Trial UI/Dialogue Panel");
        Transform cast = transform.Find(GroupName);
        if (panel == null || cast == null) return false;

        speaker = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        dialogue = panel.Find("Dialogue")?.GetComponent<TMP_Text>();
        progress = panel.Find("Progress")?.GetComponent<TMP_Text>();
        next = panel.Find("Left Choice")?.GetComponent<Button>();
        other = panel.Find("Right Choice")?.GetComponent<Button>();
        mainCamera = transform.Find("Trial Camera")?.GetComponent<Camera>();

        victim = cast.Find("Victim");
        family = cast.Find("Family Member");
        jury = cast.Find("Jury");

        if (speaker == null || dialogue == null || progress == null || next == null ||
            mainCamera == null || victim == null || family == null || jury == null)
            return false;

        victimHead = FindBone(victim, "Head");
        familyHead = FindBone(family, "Head");
        familyElbow = FindBone(family, "RightForeArm");

        if (victimHead != null) victimHeadRest = victimHead.localRotation;
        if (familyHead != null) familyHeadRest = familyHead.localRotation;
        if (familyElbow != null) familyElbowRest = familyElbow.localRotation;

        familyPose = ChairPose.Create(family);
        familyPose?.Apply(1f);
        jurorHeads = new Transform[jury.childCount];
        jurorRest = new Quaternion[jury.childCount];

        for (int i = 0; i < jurorHeads.Length; i++)
        {
            Transform member = jury.GetChild(i);
            ChairPose.Create(member)?.Apply(1f);
            jurorHeads[i] = FindBone(member, "Head");
            if (jurorHeads[i] != null) jurorRest[i] = jurorHeads[i].localRotation;
        }

        SetupAudio();
        ready = true;
        return true;
    }

    private void Begin()
    {
        played = true;
        chinese = speaker.text == "書記官 · 代讀";
        nextEnabled = next.interactable;
        otherEnabled = other != null && other.interactable;
        next.interactable = false;
        if (other != null) other.interactable = false;

        var cameraObject = new GameObject("Courtroom Reaction Camera");
        cameraObject.transform.SetParent(transform, false);
        insertCamera = cameraObject.AddComponent<Camera>();
        insertCamera.CopyFrom(mainCamera);
        insertCamera.fieldOfView = 37f;
        insertCamera.clearFlags = CameraClearFlags.SolidColor;
        insertCamera.enabled = true;
        mainWasEnabled = mainCamera.enabled;
        mainCamera.enabled = false;

        SetBeat(Beat.Victim, "被害人", "Victim", "……", "……");
        AimCamera(victim.TransformPoint(new Vector3(-2.65f, 1.63f, -2.95f)),
            victim.TransformPoint(new Vector3(0, 1.40f, 0)));
    }

    private void ShowFamily()
    {
        SetBeat(Beat.Family, "被害人家屬", "Victim's Family",
            "等一下！你知道那天以後我們怎麼過嗎？你不能把這當成一件小事！",
            "Wait! Do you know what our lives have been like since then? You can't treat this like it was nothing!");

        AimCamera(family.TransformPoint(new Vector3(-2.15f, 1.69f, -2.85f)),
            family.TransformPoint(new Vector3(0, 1.25f, 0)));
        if (familyVoice != null) effect.PlayOneShot(familyVoice, .82f);
    }

    private void ShowJury()
    {
        SetBeat(Beat.Jury, "陪審席", "Jury Box",
            "席間安靜下來。陪審席轉向審判長，等候指示。",
            "The room goes quiet. The jury turns toward the bench and waits.");

        AimCamera(jury.TransformPoint(new Vector3(-3f, 1.85f, -2.5f)),
            jury.TransformPoint(new Vector3(.55f, 1.16f, 0)));
    }

    private void ShowJudge()
    {
        CloseCamera();
        SetBeat(Beat.Judge, "審判長", "Presiding Judge",
            "請家屬先坐下。書記官，記錄庭上情形。接下來，請各方依程序陳述。",
            "Please take your seat. Clerk, note the interruption. We will hear the parties in order.");
        if (judgeVoice != null) effect.PlayOneShot(judgeVoice, .80f);
    }

    private void SetBeat(Beat value, string zhName, string enName, string zh, string en)
    {
        beat = value;
        started = Time.unscaledTime;
        speaker.text = chinese ? zhName : enName;
        dialogue.text = chinese ? zh : en;
    }

    private void AimCamera(Vector3 position, Vector3 target)
    {
        if (insertCamera == null) return;
        insertCamera.transform.position = position;
        insertCamera.transform.LookAt(target, transform.up);
    }

    private void CloseCamera()
    {
        if (insertCamera == null) return;
        insertCamera.enabled = false;
        Destroy(insertCamera.gameObject);
        insertCamera = null;
        if (mainCamera != null) mainCamera.enabled = mainWasEnabled;
    }

    private void Finish()
    {
        CloseCamera();
        familyPose?.Apply(1f);
        if (victimHead != null) victimHead.localRotation = victimHeadRest;
        if (familyHead != null) familyHead.localRotation = familyHeadRest;
        if (familyElbow != null) familyElbow.localRotation = familyElbowRest;
        TurnJurors(0f);
        if (next != null) next.interactable = nextEnabled;
        if (other != null) other.interactable = otherEnabled;
        beat = Beat.Waiting;
    }

    private void TurnJurors(float angle)
    {
        for (int i = 0; i < jurorHeads.Length; i++)
            RotateBone(jurorHeads[i], jurorRest[i], transform.up, angle);
    }

    private static float Duration(AudioClip clip, float fallback)
    {
        return clip == null ? fallback : Mathf.Max(fallback, clip.length + .2f);
    }

    private static void RotateBone(Transform bone, Quaternion rest, Vector3 axis, float degrees)
    {
        if (bone == null) return;
        bone.localRotation = Quaternion.AngleAxis(
            degrees, bone.parent.InverseTransformDirection(axis)) * rest;
    }

    private void SetupAudio()
    {
        bool listenerPresent = false;
        foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (!listener.isActiveAndEnabled) continue;
            listenerPresent = true;
            break;
        }

        if (!listenerPresent)
            addedListener = gameObject.AddComponent<AudioListener>();

        bed = gameObject.AddComponent<AudioSource>();
        bed.playOnAwake = false;
        bed.loop = true;
        bed.spatialBlend = 0f;
        if (courtroomAmbience == null) generatedRoom = MakeSound(false);
        bed.clip = courtroomAmbience != null ? courtroomAmbience : generatedRoom;
        bed.volume = ambienceVolume;
        bed.Play();

        effect = gameObject.AddComponent<AudioSource>();
        effect.playOnAwake = false;
        effect.spatialBlend = 0f;
        generatedChair = MakeSound(true);
    }

    private static AudioClip MakeSound(bool chair)
    {
        const int rate = 24000;
        int length = chair ? rate / 3 : rate * 10;
        var samples = new float[length];
        var random = new System.Random(chair ? 52 : 96);
        float air = 0f;
        float low = 0f;

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            air = Mathf.Lerp(air, noise, chair ? .18f : .10f);
            low = Mathf.Lerp(low, noise, .009f);
            float edge = Mathf.Clamp01(Mathf.Min(i, length - 1 - i) / (chair ? 280f : 7000f));

            if (chair)
            {
                samples[i] = edge * Mathf.Exp(-8f * t) *
                    (.29f * air + .11f * Mathf.Sin(2 * Mathf.PI * 99f * t));
            }
            else
            {
                float rustle = Mathf.Exp(-Mathf.Pow((t - 6.4f) * 9f, 2f));
                samples[i] = edge * (.085f * air + .17f * low
                    + .031f * Mathf.Sin(2 * Mathf.PI * 47f * t)
                    + .080f * rustle * (noise - air));
            }
        }

        AudioClip clip = AudioClip.Create(chair ? "Chair Movement" : "Courtroom Room Tone",
            samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnEnable()
    {
        if (bed != null) bed.Play();
    }

    private void OnDisable()
    {
        if (beat != Beat.Waiting) Finish();
        if (bed != null) bed.Stop();
        if (effect != null) effect.Stop();
    }

    private void OnDestroy()
    {
        if (bed != null) Destroy(bed);
        if (effect != null) Destroy(effect);
        if (addedListener != null) Destroy(addedListener);
        if (generatedRoom != null) Destroy(generatedRoom);
        if (generatedChair != null) Destroy(generatedChair);
    }

    private static Transform FindBone(Transform actor, string name)
    {
        foreach (Transform child in actor.GetComponentsInChildren<Transform>(true))
            if (child.name == "genSuit_" + name) return child;

        return null;
    }

    private sealed class ChairPose
    {
        private readonly Transform root, hips;
        private readonly Vector3 hipsRest;
        private readonly Leg left, right;

        private ChairPose(Transform root, Transform hips, Leg left, Leg right)
        {
            this.root = root;
            this.hips = hips;
            hipsRest = hips.localPosition;
            this.left = left;
            this.right = right;
        }

        public static ChairPose Create(Transform actor)
        {
            Transform hip = FindBone(actor, "Hips");
            Leg left = Leg.Create(actor, "Left");
            Leg right = Leg.Create(actor, "Right");
            return hip == null || left == null || right == null
                ? null : new ChairPose(actor, hip, left, right);
        }

        public void Apply(float seated)
        {
            hips.localPosition = hipsRest;
            left.Apply(root, seated);
            right.Apply(root, seated);
            float correction = (left.VerticalChange(root.up) + right.VerticalChange(root.up)) * .5f;
            hips.position -= root.up * correction;
        }

        private sealed class Leg
        {
            private readonly Transform thigh, shin, foot;
            private readonly Quaternion thighRest, shinRest, footRest, uprightFoot;
            private readonly Vector3 originalFoot;

            private Leg(Transform thigh, Transform shin, Transform foot)
            {
                this.thigh = thigh;
                this.shin = shin;
                this.foot = foot;
                thighRest = thigh.localRotation;
                shinRest = shin.localRotation;
                footRest = foot.localRotation;
                originalFoot = foot.position;
                uprightFoot = foot.rotation;
            }

            public static Leg Create(Transform actor, string side)
            {
                Transform thigh = FindBone(actor, side + "UpLeg");
                Transform shin = FindBone(actor, side + "Leg");
                Transform foot = FindBone(actor, side + "Foot");
                return thigh == null || shin == null || foot == null
                    ? null : new Leg(thigh, shin, foot);
            }

            public void Apply(Transform actor, float weight)
            {
                thigh.localRotation = thighRest;
                shin.localRotation = shinRest;
                foot.localRotation = footRest;

                Vector3 standing = (shin.position - thigh.position).normalized;
                Vector3 seated = (-actor.forward - .13f * actor.up).normalized;
                Aim(thigh, shin, Vector3.Slerp(standing, seated, weight));
                Aim(shin, foot, -actor.up);
                foot.rotation = uprightFoot;
            }

            public float VerticalChange(Vector3 up) => Vector3.Dot(foot.position - originalFoot, up);

            private static void Aim(Transform bone, Transform target, Vector3 direction)
            {
                bone.rotation = Quaternion.FromToRotation(
                    target.position - bone.position, direction) * bone.rotation;
            }
        }
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Add Victim, Jury and Audio")]
    private static void BuildCast()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null) return;

        Scene scene = SceneManager.GetActiveScene();
        CourtroomStandalone trial = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out trial)) break;

        if (trial == null)
        {
            EditorUtility.DisplayDialog("找不到法庭", "請開啟含 Standalone Courtroom 的場景。", "確定");
            return;
        }

        Transform court = trial.transform;
        Transform template = court.Find("Defense Lawyer/Imported genSuit");
        Renderer bench = court.Find("Woodwork/Judge Bench")?.GetComponent<Renderer>();
        if (template == null || bench == null || bench.sharedMaterial == null)
        {
            Debug.LogError("請先執行 Install Uploaded Assets 以加入 genSuit。", trial);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Courtroom Cast");

        if (!trial.TryGetComponent<CourtroomEnsemble>(out _))
            Undo.AddComponent<CourtroomEnsemble>(trial.gameObject);

        if (court.Find(GroupName) == null)
        {
            Transform cast = Group(court, GroupName, Vector3.zero);
            Material dark = bench.sharedMaterial;
            Spawn(template, cast, "Victim", new Vector3(4.73f, 0, 3.22f), 12f, .96f, 0);
            Spawn(template, cast, "Family Member", new Vector3(-2.12f, 0, -3.5f), 170f, 1.02f, 1);
            Transform jury = Group(cast, "Jury", new Vector3(5.24f, 0, .25f));

            for (int row = 0; row < 2; row++)
            {
                float x = row * .73f;
                Box(cast, "Jury Bench Seat", dark, new Vector3(5.24f + x, .485f, .25f),
                    new Vector3(.56f, .10f, 3.19f));
                Box(cast, "Jury Bench Back", dark, new Vector3(5.50f + x, .72f, .25f),
                    new Vector3(.10f, .54f, 3.19f));

                for (int column = 0; column < 3; column++)
                {
                    int index = row * 3 + column;
                    Spawn(template, jury, "Juror " + (index + 1), new Vector3(x, 0, (column - 1) * 1.08f),
                        90f + (column - 1) * 5f, .93f + .025f * column, index);
                }
            }

            Box(cast, "Jury Rail", dark, new Vector3(4.99f, .85f, .25f),
                new Vector3(.08f, .14f, 3.30f));
            for (int i = -1; i <= 1; i++)
                Box(cast, "Jury Rail Post", dark, new Vector3(4.99f, .42f, .25f + i * 1.55f),
                    new Vector3(.10f, .84f, .10f));

            Undo.RegisterCreatedObjectUndo(cast.gameObject, "Create Courtroom Cast");
        }

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = trial.gameObject;
    }

    private static void Spawn(Transform template, Transform parent, string name,
        Vector3 position, float facing, float size, int outfit)
    {
        Transform actor = Group(parent, name, position);
        actor.localRotation = Quaternion.Euler(0, facing, 0);
        actor.localScale = Vector3.one * size;

        Transform model = Instantiate(template, actor, false);
        model.name = "genSuit";

        foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (renderer.enabled && renderer.sharedMaterial != null)
                renderer.sharedMaterial = Outfit(renderer.sharedMaterial, outfit);
    }

    private static Material Outfit(Material source, int outfit)
    {
        const string folder = "Assets/CourtroomCastMaterials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "CourtroomCastMaterials");

        string[] styles = { "Beige", "Dark Blue", "Black", "Blue", "Striped" };
        string style = styles[outfit % styles.Length];
        string prefix = "Assets/genSuit/Textures/" + style + "/genSuit_" + style.Replace(" ", "");
        Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_D.tif");
        if (color == null) return source;

        string path = folder + "/" + style + "-" + source.shader.name.Replace("/", "-") + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(source) { name = "Courtroom " + style };
        string map = material.HasProperty("_BaseMap") ? "_BaseMap" :
            material.HasProperty("_BaseColorMap") ? "_BaseColorMap" : "_MainTex";
        if (material.HasProperty(map)) material.SetTexture(map, color);

        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_NM.tif");
        string normalMap = material.HasProperty("_BumpMap") ? "_BumpMap" : "_NormalMap";
        if (normal != null && material.HasProperty(normalMap))
            material.SetTexture(normalMap, normal);

        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(path));
        return material;
    }

    private static Transform Group(Transform parent, string name, Vector3 position)
    {
        Transform item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    private static void Box(Transform parent, string name, Material material, Vector3 position, Vector3 size)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        item.GetComponent<Renderer>().sharedMaterial = material;
    }
#endif
}