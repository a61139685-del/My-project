using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class CourtroomInstallUploadedArt
{
    private const string Suit = "Assets/genSuit/";
    private const string Office = "Assets/Low Poly Cartoon Stylized Office/Prefabs/";
    private const string Materials = "Assets/CourtroomUploadedMaterials";
    private const string PropsName = "Imported Courtroom Props";

    [MenuItem("Tools/Standalone Courtroom/Install Uploaded Assets")]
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
                "請開啟正在使用的法庭",
                "請先打開 Hierarchy 裡已有 Standalone Courtroom 的場景。",
                "確定");
            return;
        }

        Transform court = trial.transform;
        Transform existingProps = court.Find(PropsName);
        if (existingProps != null)
        {
            Selection.activeGameObject = existingProps.gameObject;
            return;
        }

        Transform judge = court.Find("Judge");
        Transform lawyer = court.Find("Defense Lawyer");
        Transform woodwork = court.Find("Woodwork");
        Transform oldClerkDesk = woodwork != null ? woodwork.Find("Clerk Desk") : null;
        Transform bench = woodwork != null ? woodwork.Find("Judge Bench") : null;
        Renderer defaultWood = bench != null ? bench.GetComponent<Renderer>() : null;

        if (judge == null || lawyer == null || defaultWood == null ||
            defaultWood.sharedMaterial == null)
        {
            Debug.LogError("找不到場景原本的法官、律師或法官桌材質。", trial);
            return;
        }

        GameObject suit = AssetDatabase.LoadAssetAtPath<GameObject>(Suit + "genSuit.fbx");
        Texture2D black = LoadTexture(Suit + "Textures/Black/genSuit_Black_D.tif");
        Texture2D blue = LoadTexture(Suit + "Textures/Blue/genSuit_Blue_D.tif");
        Texture2D palette = LoadTexture(Suit + "Textures/Black/lp_cartoon_office_palette.psd");

        if (suit == null || black == null || blue == null || palette == null)
        {
            Debug.LogError(
                "找不到 genSuit.fbx、人物貼圖或辦公室色盤。請先匯入 12.unitypackage 的素材。",
                trial);
            return;
        }

        Shader shader = defaultWood.sharedMaterial.shader;
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError("法官桌目前的 Shader 無法使用，請先確認法庭材質正常顯示。", trial);
            return;
        }

        if (!AssetDatabase.IsValidFolder(Materials))
            AssetDatabase.CreateFolder("Assets", "CourtroomUploadedMaterials");

        Material judgeSuit = MakeMaterial(shader, "Courtroom Judge", black,
            LoadTexture(Suit + "Textures/Black/genSuit_Black_NM.tif"));
        Material lawyerSuit = MakeMaterial(shader, "Courtroom Lawyer", blue,
            LoadTexture(Suit + "Textures/Blue/genSuit_Blue_NM.tif"));
        Material office = MakeMaterial(shader, "Courtroom Office Props", palette, null);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Uploaded Courtroom Assets");

        bool judgeReady = InstallPerson(judge, suit, judgeSuit);
        bool lawyerReady = InstallPerson(lawyer, suit, lawyerSuit);

        var data = new SerializedObject(trial);
        if (judgeReady)
            data.FindProperty("judgeModel").objectReferenceValue = null;
        if (lawyerReady)
            data.FindProperty("lawyerModel").objectReferenceValue = null;
        data.ApplyModifiedProperties();

        var holder = new GameObject(PropsName);
        holder.transform.SetParent(court, false);
        Transform props = holder.transform;

        bool deskReady = InstallProp(props, "Desk", "Clerk Desk",
            new Vector3(-4.7f, 0, 2.65f), new Vector3(1.65f, .90f, .92f), 0,
            defaultWood.sharedMaterial);

        if (deskReady && oldClerkDesk != null)
            Hide(oldClerkDesk.gameObject);

        InstallProp(props, "Chair", "Clerk Chair",
            new Vector3(-4.7f, 0, 3.43f), new Vector3(0, .94f, 0), 180, office);
        InstallProp(props, "Chair", "Defense Chair",
            new Vector3(-3.6f, 0, -.78f), new Vector3(0, .94f, 0), 0, office);
        InstallProp(props, "Chair", "Counsel Chair",
            new Vector3(3.6f, 0, -.78f), new Vector3(0, .94f, 0), 0, office);
        InstallProp(props, "Chair", "Judge Chair",
            new Vector3(0, .44f, 6.94f), new Vector3(0, 1.06f, 0), 180, office);

        InstallProp(props, "Book", "Defense Casebook",
            new Vector3(-3.87f, .90f, .42f), new Vector3(.30f, 0, 0), -11, office);
        InstallProp(props, "Notebook", "Counsel Notes",
            new Vector3(3.97f, .90f, .44f), new Vector3(.30f, 0, 0), 9, office);

        if (deskReady)
        {
            InstallProp(props, "Monitor", "Clerk Monitor",
                new Vector3(-4.94f, .90f, 2.53f), new Vector3(.43f, 0, 0), 0, office);
        }

        InstallProp(props, "PlantVase", "Corner Plant",
            new Vector3(5.59f, 0, 6.53f), new Vector3(0, .88f, 0), 0, office);

        Undo.RegisterCreatedObjectUndo(holder, "Install Courtroom Props");
        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = trial.gameObject;
        Debug.Log("上傳素材已放入法庭場景。請儲存 Scene。", trial);
    }

    private static bool InstallPerson(Transform actor, GameObject prefab, Material material)
    {
        GameObject model = Clone(prefab, actor, "Imported genSuit", 180);

        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;

        SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (skins.Length == 0)
        {
            Object.DestroyImmediate(model);
            Debug.LogWarning("genSuit 沒有匯入可用的骨架網格。", actor);
            return false;
        }

        bool hasLod0 = Array.Exists(skins,
            skin => skin.name.EndsWith("LOD0", StringComparison.OrdinalIgnoreCase));

        if (hasLod0)
        {
            foreach (LODGroup lod in model.GetComponentsInChildren<LODGroup>())
                lod.enabled = false;

            foreach (SkinnedMeshRenderer skin in skins)
                skin.enabled = skin.name.EndsWith("LOD0", StringComparison.OrdinalIgnoreCase);
        }

        Transform[] bones = model.GetComponentsInChildren<Transform>(true);
        Transform left = FindBone(bones, "LeftArm");
        Transform right = FindBone(bones, "RightArm");
        if (left != null && right != null)
        {
            Vector3 outLeft = (left.position - right.position).normalized;
            PoseArm(bones, "Left", left, outLeft, actor);
            PoseArm(bones, "Right", right, -outLeft, actor);
        }

        Paint(model, material);
        if (!Fit(model, Vector3.zero, new Vector3(0, 1.76f, 0)))
        {
            Object.DestroyImmediate(model);
            return false;
        }

        Transform oldFigure = actor.Find("Default Figure");
        if (oldFigure != null)
            Hide(oldFigure.gameObject);

        Undo.RegisterCreatedObjectUndo(model, "Install genSuit Character");
        return true;
    }

    private static void PoseArm(
        Transform[] bones, string side, Transform upper, Vector3 outward, Transform actor)
    {
        Transform fore = FindBone(bones, side + "ForeArm");
        Transform hand = FindBone(bones, side + "Hand");
        if (fore == null || hand == null)
            return;

        Aim(upper, fore, -actor.up + .21f * outward);
        Aim(fore, hand, -actor.up + .10f * outward - .16f * actor.forward);
    }

    private static Transform FindBone(Transform[] bones, string key)
    {
        return Array.Find(bones, bone => bone.name == "genSuit_" + key);
    }

    private static void Aim(Transform bone, Transform next, Vector3 direction)
    {
        Vector3 current = next.position - bone.position;
        if (current.sqrMagnitude > .000001f)
            bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
    }

    private static bool InstallProp(Transform parent, string prefab, string name,
        Vector3 bottom, Vector3 size, float yaw, Material material)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(Office + prefab + ".prefab");
        if (asset == null)
        {
            Debug.LogWarning("缺少法庭道具 Prefab：" + prefab);
            return false;
        }

        GameObject model = Clone(asset, parent, name, yaw);
        Paint(model, material);
        if (Fit(model, bottom, size))
            return true;

        Object.DestroyImmediate(model);
        return false;
    }

    private static GameObject Clone(GameObject asset, Transform parent, string name, float yaw)
    {
        GameObject item = Object.Instantiate(asset, parent, false);
        item.name = name;
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        return item;
    }

    private static bool Fit(GameObject model, Vector3 bottom, Vector3 size)
    {
        if (!TryBounds(model, out Bounds bounds))
            return false;

        Vector3 extent = bounds.size;
        if (extent.x < .001f || extent.y < .001f || extent.z < .001f)
            return false;

        if (size.x > 0 && size.y > 0 && size.z > 0)
        {
            Vector3 scale = new Vector3(size.x / extent.x, size.y / extent.y, size.z / extent.z);
            model.transform.localScale = Vector3.Scale(model.transform.localScale, scale);
        }
        else
        {
            model.transform.localScale *= size.y > 0 ? size.y / extent.y : size.x / extent.x;
        }

        if (!TryBounds(model, out bounds))
            return false;

        Vector3 bottomCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.transform.position += model.transform.parent.TransformPoint(bottom) - bottomCenter;
        return true;
    }

    private static bool TryBounds(GameObject model, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled)
                continue;

            if (found)
                bounds.Encapsulate(renderer.bounds);
            else
                bounds = renderer.bounds;

            found = true;
        }

        return found;
    }

    private static void Paint(GameObject model, Material material)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Material[] slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
                slots[i] = material;

            renderer.sharedMaterials = slots;
        }
    }

    private static void Hide(GameObject item)
    {
        Undo.RecordObject(item, "Hide Replaced Courtroom Object");
        item.SetActive(false);
    }

    private static Texture2D LoadTexture(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material MakeMaterial(
        Shader shader, string name, Texture2D color, Texture2D normal)
    {
        string path = Materials + "/" + name + "-" + shader.name.Replace("/", "-") + ".mat";
        Material saved = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (saved != null)
            return saved;

        var result = new Material(shader) { name = name };

        string baseMap = "_MainTex";
        if (result.HasProperty("_BaseMap"))
            baseMap = "_BaseMap";
        else if (result.HasProperty("_BaseColorMap"))
            baseMap = "_BaseColorMap";

        if (result.HasProperty(baseMap))
            result.SetTexture(baseMap, color);

        string normalMap = result.HasProperty("_BumpMap") ? "_BumpMap" : "_NormalMap";
        if (normal != null && result.HasProperty(normalMap))
        {
            result.SetTexture(normalMap, normal);
            result.EnableKeyword("_NORMALMAP");

            if (normalMap == "_NormalMap")
                result.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
        }

        if (result.HasProperty("_Smoothness"))
            result.SetFloat("_Smoothness", .27f);
        if (result.HasProperty("_Glossiness"))
            result.SetFloat("_Glossiness", .27f);

        AssetDatabase.CreateAsset(result, AssetDatabase.GenerateUniqueAssetPath(path));
        return result;
    }
}