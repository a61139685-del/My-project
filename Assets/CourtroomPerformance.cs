using System;
using TMPro;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class CourtroomPerformance : MonoBehaviour
{
    [SerializeField, Range(.65f, 1.15f)] private float gestureStrength = 1f;
    [SerializeField] private bool cinematicShots = true;

    private TMP_Text speaker;
    private TMP_Text dialogue;
    private string lastSpeaker;
    private string lastLine;
    private float cueStarted;
    private Rig judge;
    private Rig lawyer;
    private Transform judgeAnchor;
    private Transform lawyerAnchor;
    private bool bound;

    private Camera camera;
    private Vector3 widePosition;
    private Quaternion wideRotation;
    private float wideFov;
    private Vector3 shotPosition;
    private Quaternion shotRotation;
    private float shotFov;
    private bool cameraControlled;

    private void LateUpdate()
    {
        if (!bound && !Bind())
            return;

        if (speaker == null || dialogue == null)
            return;

        string name = speaker.text;
        string text = dialogue.text;
        float now = Time.unscaledTime;

        if (name != lastSpeaker || text != lastLine)
        {
            lastSpeaker = name;
            lastLine = text;
            cueStarted = now;
        }

        bool judgeSpeaking = name == "審判長" || name == "Presiding Judge";
        bool lawyerSpeaking = name == "辯護律師" || name == "Defense Lawyer";
        float age = now - cueStarted;

        judge?.Move(now, age, judgeSpeaking, 51f, 72f, gestureStrength);
        lawyer?.Move(now + .7f, age, lawyerSpeaking, 43f, 59f, gestureStrength);

        if (cinematicShots)
            MoveCamera(judgeSpeaking, lawyerSpeaking);
        else
            RestoreCamera();
    }

    private bool Bind()
    {
        Transform panel = transform.Find("Trial UI/Dialogue Panel");
        if (panel == null)
            return false;

        speaker = panel.Find("Speaker")?.GetComponent<TMP_Text>();
        dialogue = panel.Find("Dialogue")?.GetComponent<TMP_Text>();
        if (speaker == null || dialogue == null)
            return false;

        judgeAnchor = transform.Find("Judge");
        lawyerAnchor = transform.Find("Defense Lawyer");
        judge = Rig.Create(judgeAnchor);
        lawyer = Rig.Create(lawyerAnchor);
        camera = transform.Find("Trial Camera")?.GetComponent<Camera>();
        lastSpeaker = lastLine = null;
        bound = true;

        if (judge == null || lawyer == null)
        {
            Debug.LogWarning(
                "請先用 Install Uploaded Assets 安裝兩位 genSuit 角色。",
                this);
        }

        return true;
    }

    private void MoveCamera(bool judgeSpeaking, bool lawyerSpeaking)
    {
        if (camera == null)
            return;

        Transform view = camera.transform;

        if (!cameraControlled)
        {
            widePosition = shotPosition = view.position;
            wideRotation = shotRotation = view.rotation;
            wideFov = shotFov = camera.fieldOfView;
            cameraControlled = true;
        }

        Vector3 position = widePosition;
        Quaternion rotation = wideRotation;
        float fov = wideFov;

        Transform subject = lawyerSpeaking ? lawyerAnchor
            : judgeSpeaking ? judgeAnchor : null;

        if (subject != null)
        {
            Vector3 offset = lawyerSpeaking
                ? new Vector3(1.75f, 1.86f, -3f)
                : new Vector3(.54f, 1.92f, -3.22f);

            position = subject.position + transform.TransformVector(offset);
            Vector3 target = subject.TransformPoint(
                new Vector3(0, lawyerSpeaking ? 1.42f : 1.48f, 0));
            rotation = Quaternion.LookRotation(target - position, transform.up);
            fov = lawyerSpeaking ? 39f : 37f;
        }

        float blend = 1f - Mathf.Exp(-4.8f * Time.unscaledDeltaTime);
        shotPosition = Vector3.Lerp(shotPosition, position, blend);
        shotRotation = Quaternion.Slerp(shotRotation, rotation, blend);
        shotFov = Mathf.Lerp(shotFov, fov, blend);

        view.SetPositionAndRotation(shotPosition, shotRotation);
        camera.fieldOfView = shotFov;
    }

    private void RestoreCamera()
    {
        if (!cameraControlled)
            return;

        if (camera != null)
        {
            camera.transform.SetPositionAndRotation(widePosition, wideRotation);
            camera.fieldOfView = wideFov;
        }

        cameraControlled = false;
    }

    private void OnDisable()
    {
        judge?.Restore();
        lawyer?.Restore();
        judge = lawyer = null;
        RestoreCamera();
        bound = false;
    }

    private sealed class Rig
    {
        private readonly Transform actor;
        private readonly Bone spine, head, upper, forearm;
        private readonly float outward;
        private float gesture;

        private Rig(Transform actor, Transform spine, Transform head,
            Transform upper, Transform forearm)
        {
            this.actor = actor;
            this.spine = new Bone(spine);
            this.head = new Bone(head);
            this.upper = new Bone(upper);
            this.forearm = new Bone(forearm);

            outward = Mathf.Sign(
                Vector3.Dot(actor.right, upper.position - spine.position));
        }

        public static Rig Create(Transform actor)
        {
            if (actor == null)
                return null;

            Transform imported = actor.Find("Imported genSuit");
            if (imported == null)
                return null;

            Transform[] bones = imported.GetComponentsInChildren<Transform>(true);
            Transform spine = Find(bones, "Spine1");
            Transform head = Find(bones, "Head");
            Transform upper = Find(bones, "RightArm");
            Transform forearm = Find(bones, "RightForeArm");

            if (spine == null || head == null || upper == null || forearm == null)
                return null;

            return new Rig(actor, spine, head, upper, forearm);
        }

        public void Move(float time, float age, bool speaking,
            float shoulder, float elbow, float strength)
        {
            float breath = Mathf.Sin(time * 1.75f);
            float target = speaking && age < 3f
                ? Mathf.Sin(Mathf.PI * age / 3f)
                : 0f;

            gesture = Mathf.MoveTowards(
                gesture, target, 3.5f * Time.unscaledDeltaTime);

            float active = gesture * strength;

            spine.Apply(actor, .65f * breath + 3f * active, 4f * active);
            head.Apply(actor,
                .7f * breath + (3f + 6f * Mathf.Sin(time * 6f)) * active,
                2.6f * Mathf.Sin(time));

            upper.Apply(actor, shoulder * active, 0, outward * 11f * active);
            forearm.Apply(actor, elbow * active, 0);
        }

        public void Restore()
        {
            spine.Restore();
            head.Restore();
            upper.Restore();
            forearm.Restore();
        }

        private static Transform Find(Transform[] bones, string name)
        {
            return Array.Find(bones, bone => bone.name == "genSuit_" + name);
        }

        private readonly struct Bone
        {
            private readonly Transform target;
            private readonly Quaternion rest;

            public Bone(Transform target)
            {
                this.target = target;
                rest = target.localRotation;
            }

            public void Apply(Transform actor, float pitch, float yaw, float roll = 0)
            {
                if (target == null)
                    return;

                Transform parent = target.parent;
                Quaternion change =
                    Quaternion.AngleAxis(yaw, parent.InverseTransformDirection(actor.up))
                    * Quaternion.AngleAxis(roll, parent.InverseTransformDirection(actor.forward))
                    * Quaternion.AngleAxis(pitch, parent.InverseTransformDirection(actor.right));

                target.localRotation = change * rest;
            }

            public void Restore()
            {
                if (target != null)
                    target.localRotation = rest;
            }
        }
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Enhance Lighting and Motion")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        CourtroomStandalone trial = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent(out trial))
                break;
        }

        if (trial == null)
        {
            EditorUtility.DisplayDialog(
                "找不到法庭", "請開啟有 Standalone Courtroom 的場景。", "確定");
            return;
        }

        Transform court = trial.transform;
        Transform room = court.Find("Room");
        Material dark = MaterialAt(court, "Woodwork/Judge Bench");
        Material wood = MaterialAt(court, "Woodwork/Judge Counter");
        Material red = MaterialAt(court, "Room/Carpet");

        if (room == null || dark == null || wood == null || red == null)
        {
            Debug.LogError("找不到法庭的房間或桌面材質。", trial);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Enhance Courtroom");

        if (!trial.TryGetComponent<CourtroomPerformance>(out _))
            Undo.AddComponent<CourtroomPerformance>(trial.gameObject);

        Transform architecture = court.Find("Courtroom Architectural Details");
        if (architecture == null)
        {
            architecture = Group(court, "Courtroom Architectural Details");
            AddArchitecture(architecture, dark, wood);
            Undo.RegisterCreatedObjectUndo(
                architecture.gameObject, "Build Courtroom Architecture");
        }

        if (court.Find("Courtroom Finish") == null)
            RegisterFinish(court, room, architecture, dark, wood, red);

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = trial.gameObject;
    }

    private static void RegisterFinish(Transform court, Transform room,
        Transform architecture, Material dark, Material wood, Material red)
    {
        Transform finish = Group(court, "Courtroom Finish");

        Material brass = GetFinish(dark.shader, "Brass",
            new Color(.74f, .49f, .23f), .48f, false);
        Material glass = GetFinish(dark.shader, "Frosted Sconce",
            new Color(.91f, .74f, .53f), 0, true);
        Material paper = GetFinish(dark.shader, "Book Paper",
            new Color(.86f, .80f, .68f), 0, false);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 2.36f;
            Piece(finish, "Pilaster", dark,
                new Vector3(x, 2.51f, 7.64f), new Vector3(.34f, 3.58f, .18f));
            Piece(finish, "Pilaster Base", wood,
                new Vector3(x, .65f, 7.56f), new Vector3(.47f, .34f, .27f));
            Piece(finish, "Pilaster Capital", wood,
                new Vector3(x, 4.29f, 7.55f), new Vector3(.52f, .22f, .28f));
            Piece(finish, "Pilaster Inset", wood,
                new Vector3(x, 2.55f, 7.53f), new Vector3(.115f, 3.19f, .035f));

            x = side * 1.83f;
            Piece(finish, "Sconce Backplate", brass,
                new Vector3(x, 3.20f, 7.68f), new Vector3(.25f, .40f, .11f));
            Piece(finish, "Sconce Bracket", brass,
                new Vector3(x, 3.12f, 7.48f), new Vector3(.065f, .075f, .40f));
            Piece(finish, "Sconce Shade", glass,
                new Vector3(x, 3.35f, 7.34f), new Vector3(.19f, .175f, .19f),
                PrimitiveType.Cylinder);
            Piece(finish, "Sconce Base", brass,
                new Vector3(x, 3.17f, 7.34f), new Vector3(.24f, .045f, .24f),
                PrimitiveType.Cylinder);
        }

        Piece(finish, "Bench Brass Inlay", brass,
            new Vector3(0, 1.53f, 4.53f), new Vector3(4.86f, .025f, .022f));

        for (int i = 0; i < 3; i++)
        {
            Transform book = Group(finish, "Law Volume");
            book.localPosition = new Vector3(
                -1.53f + i * .035f, 1.755f + i * .057f, 5.14f);
            book.localRotation = Quaternion.Euler(0, -9f + i * 7f, 0);

            Material cover = i == 1 ? dark : red;
            Piece(book, "Lower Cover", cover,
                new Vector3(0, .006f, 0), new Vector3(.38f, .012f, .28f));
            Piece(book, "Pages", paper,
                new Vector3(.012f, .029f, 0), new Vector3(.35f, .041f, .26f));
            Piece(book, "Upper Cover", cover,
                new Vector3(0, .052f, 0), new Vector3(.38f, .011f, .28f));
            Piece(book, "Spine", cover,
                new Vector3(-.184f, .029f, 0), new Vector3(.021f, .053f, .28f));
        }

        BalanceLighting(room, architecture, finish, dark.shader.name == "HDRP/Lit");
        Undo.RegisterCreatedObjectUndo(finish.gameObject, "Add Courtroom Finish");
    }

    private static void AddArchitecture(Transform parent, Material dark, Material wood)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 3.79f;

            Piece(parent, "Acoustic Panel", dark,
                new Vector3(x, 2.91f, 7.72f), new Vector3(2.38f, 2.25f, .07f));
            Piece(parent, "Panel Top Molding", wood,
                new Vector3(x, 4.045f, 7.66f), new Vector3(2.49f, .075f, .10f));
            Piece(parent, "Panel Lower Molding", wood,
                new Vector3(x, 1.78f, 7.66f), new Vector3(2.49f, .075f, .10f));

            for (int i = -4; i <= 4; i++)
            {
                Piece(parent, "Acoustic Slat", wood,
                    new Vector3(x + i * .241f, 2.91f, 7.666f),
                    new Vector3(.065f, 2.16f, .043f));
            }

            for (int z = -5; z <= 5; z += 5)
            {
                Piece(parent, "Lamp Side Trim", dark,
                    new Vector3(side * .762f, 4.51f, z + 1.4f),
                    new Vector3(.065f, .07f, .69f));

                Piece(parent, "Lamp End Trim", dark,
                    new Vector3(0, 4.51f, z + 1.4f + side * .33f),
                    new Vector3(1.59f, .07f, .06f));
            }
        }

        Piece(parent, "Judge Bench Molding", dark,
            new Vector3(0, 1.55f, 4.60f), new Vector3(5.26f, .07f, .13f));
    }

    private static void BalanceLighting(Transform room, Transform architecture,
        Transform finish, bool hdrp)
    {
        foreach (Light light in room.GetComponentsInChildren<Light>())
        {
            if (light.type != LightType.Point || light.name != "Ceiling Light")
                continue;

            Undo.RecordObject(light, "Soften Ceiling Lamps");
            light.intensity = Mathf.Min(light.intensity, hdrp ? 850f : 1.45f);
            light.color = new Color(1f, .96f, .90f);
        }

        Light key = room.Find("Judge Face Light")?.GetComponent<Light>();
        if (key == null)
            return;

        Light fill = architecture.Find("Soft Courtroom Fill")?.GetComponent<Light>();

        if (fill == null)
        {
            Transform item = Group(finish, "Soft Courtroom Fill");
            item.localPosition = new Vector3(2.45f, 3.35f, 2.12f);
            item.LookAt(finish.TransformPoint(new Vector3(.7f, 1.75f, 5.95f)));
            fill = item.gameObject.AddComponent<Light>();
        }
        else
        {
            Undo.RecordObject(fill, "Balance Courtroom Fill");
        }

        fill.type = LightType.Spot;
        fill.spotAngle = 79f;
        fill.range = 7f;
        fill.color = new Color(.94f, .97f, 1f);
        fill.intensity = key.intensity * .32f;
        fill.shadows = LightShadows.None;
    }

    private static Material MaterialAt(Transform root, string path)
    {
        Renderer renderer = root.Find(path)?.GetComponent<Renderer>();
        return renderer != null ? renderer.sharedMaterial : null;
    }

    private static Material GetFinish(Shader shader, string name,
        Color color, float metal, bool glow)
    {
        const string folder = "Assets/CourtroomStageMaterials";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "CourtroomStageMaterials");

        string path = folder + "/" + name + "-" + shader.name.Replace("/", "-") + ".mat";
        Material saved = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (saved != null && saved.shader == shader)
            return saved;

        var material = new Material(shader) { name = name };
        string baseColor = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";

        if (material.HasProperty(baseColor))
            material.SetColor(baseColor, color);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metal);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", .35f);

        if (glow)
        {
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", color * .8f);
                material.EnableKeyword("_EMISSION");
            }

            if (material.HasProperty("_EmissiveColor"))
                material.SetColor("_EmissiveColor", color * .8f);
        }

        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(path));
        return material;
    }

    private static Transform Group(Transform parent, string name)
    {
        Transform item = new GameObject(name).transform;
        item.SetParent(parent, false);
        return item;
    }

    private static void Piece(Transform parent, string name, Material material,
        Vector3 position, Vector3 scale, PrimitiveType shape = PrimitiveType.Cube)
    {
        GameObject item = GameObject.CreatePrimitive(shape);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = scale;
        item.GetComponent<Renderer>().sharedMaterial = material;
        DestroyImmediate(item.GetComponent<Collider>());
    }
#endif
}