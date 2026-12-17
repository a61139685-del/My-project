using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CourtroomSceneDetail
{
    private const string Folder = "Assets/CourtroomDetailMaterials";

    [MenuItem("Tools/Standalone Courtroom/Polish Scene")]
    private static void Polish()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;

        CourtroomStandalone trial = null;
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject item in scene.GetRootGameObjects())
        {
            if (item.TryGetComponent(out trial))
                break;
        }

        if (trial == null)
        {
            Debug.LogError("請先執行 Tools → Standalone Courtroom → Build Scene。");
            return;
        }

        Transform root = trial.transform;
        Transform existing = root.Find("Visual Details");
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        Transform woodwork = root.Find("Woodwork");
        Renderer floor = Surface(root.Find("Room/Floor"));
        Renderer bench = woodwork != null ? Surface(woodwork.Find("Judge Bench")) : null;
        if (floor == null || bench == null ||
            floor.sharedMaterial == null || bench.sharedMaterial == null)
        {
            Debug.LogError("找不到地板或法官桌的材質。請確認場景已用 Build Scene 生成。");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "CourtroomDetailMaterials");

        Shader shader = bench.sharedMaterial.shader;
        Texture2D grain = WoodTexture("Fine Wood Grain", false);
        Texture2D planks = WoodTexture("Floorboards", true);

        Material walnut = Make(shader, "Dark Walnut", new Color32(117, 74, 50, 255), grain, .34f);
        Material oak = Make(shader, "Honey Oak", new Color32(172, 118, 78, 255), grain, .32f);
        Material hardwood = Make(shader, "Hardwood Floor", new Color32(169, 127, 91, 255),
            planks, .29f, new Vector2(4, 3));
        Material brass = Make(shader, "Brass", new Color32(185, 141, 77, 255), null, .47f);
        Material paper = Make(shader, "Ivory", new Color32(236, 226, 205, 255), null, .20f);
        Material glass = Make(shader, "Frosted Glass", new Color32(159, 180, 189, 255), null, .43f);
        Material cloth = Make(shader, "Burgundy Cloth", new Color32(102, 47, 57, 255), null, .16f);
        Material ink = Make(shader, "Charcoal", new Color32(29, 27, 27, 255), null, .19f);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Polish Courtroom");

        Set(floor, hardwood);
        foreach (Renderer piece in woodwork.GetComponentsInChildren<Renderer>())
        {
            Material current = piece.sharedMaterial;
            if (current == null) continue;

            if (current.name == "Walnut")
                Set(piece, walnut);
            else if (current.name == "Oak")
                Set(piece, oak);
        }

        Transform detail = Group(root, "Visual Details");
        for (int side = -1; side <= 1; side += 2)
        {
            Part(detail, "Side Chair Rail", oak,
                side * 6.19f, 1.18f, 0, .12f, .09f, 15.5f);
            Part(detail, "Side Crown Trim", walnut,
                side * 6.20f, 4.48f, 0, .15f, .18f, 15.5f);

            for (int z = -5; z <= 5; z += 5)
            {
                Part(detail, "Window Frame", walnut,
                    side * 6.24f, 2.88f, z, .12f, 2.12f, 1.66f);
                Part(detail, "Frosted Window", glass,
                    side * 6.16f, 2.88f, z, .05f, 1.91f, 1.44f);
                Part(detail, "Window Mullion", oak,
                    side * 6.12f, 2.88f, z, .065f, 1.91f, .06f);
                Part(detail, "Window Crossbar", oak,
                    side * 6.12f, 2.90f, z, .065f, .06f, 1.44f);
            }

            for (int row = 0; row < 3; row++)
            {
                Part(detail, "Bench Cushion", cloth,
                    side * 3.6f, .548f, -3.50f - row * 1.35f, 4.18f, .045f, .46f);
            }

            Part(detail, "Document Folder", cloth,
                side * 3.40f, .914f, .18f, .44f, .025f, .33f);
            Part(detail, "Document Pages", paper,
                side * 3.40f, .935f, .18f, .39f, .018f, .29f);
            Part(detail, "Door Leaf", walnut,
                side * .56f, 1.19f, -7.75f, 1.08f, 2.38f, .08f);
            Part(detail, "Door Pull", brass,
                side * .11f, 1.13f, -7.69f, .055f, .23f, .07f);
        }

        Part(detail, "Front Crown Trim", walnut,
            0, 4.45f, 7.68f, 12.45f, .19f, .24f);
        for (int i = -4; i <= 4; i++)
            Part(detail, "Front Wall Inset", oak, i * 1.31f, .73f, 7.64f, 1.09f, 1.09f, .06f);

        Part(detail, "Judgment Folder", walnut, .75f, 1.768f, 5.16f, .52f, .025f, .38f);
        Part(detail, "Judgment Pages", paper, .75f, 1.788f, 5.16f, .47f, .015f, .33f);
        Part(detail, "Microphone Base", ink, -.63f, 1.771f, 5.07f, .16f, .032f, .14f);
        Part(detail, "Microphone Stand", ink, -.63f, 1.862f, 5.07f, .025f, .152f, .025f);
        Transform mic = Part(detail, "Microphone", ink, -.63f, 1.945f, 5.04f,
            .036f, .039f, .10f, PrimitiveType.Sphere);
        mic.localRotation = Quaternion.Euler(22, 0, 0);

        DetailFigure(root.Find("Judge/Default Figure"), paper, ink, cloth, false);
        DetailFigure(root.Find("Defense Lawyer/Default Figure"), paper, ink, cloth, true);

        Camera camera = root.Find("Trial Camera")?.GetComponent<Camera>();
        if (camera != null)
        {
            Undo.RecordObject(camera, "Frame Courtroom Characters");
            camera.fieldOfView = 39f;
        }

        TuneLight(root.Find("Room/Judge Face Light"), new Color(1f, .97f, .92f));
        TuneLight(root.Find("Room/Lawyer Face Light"), new Color(.96f, .98f, 1f));

        Undo.RegisterCreatedObjectUndo(detail.gameObject, "Add Courtroom Details");
        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root.gameObject;
    }

    private static void TuneLight(Transform item, Color color)
    {
        if (item == null || !item.TryGetComponent(out Light light)) return;

        Undo.RecordObject(light, "Adjust Courtroom Face Light");
        light.color = color;
        light.spotAngle = 57f;
        light.shadows = LightShadows.Soft;
    }

    private static void DetailFigure(
        Transform figure, Material white, Material dark, Material burgundy, bool lawyer)
    {
        if (figure == null) return;

        Renderer head = Surface(figure.Find("Head"));
        Renderer torso = Surface(figure.Find("Torso"));
        if (head == null || torso == null) return;

        Material skin = head.sharedMaterial;
        Material clothes = torso.sharedMaterial;
        Transform detail = Group(figure, "Character Details");

        for (int side = -1; side <= 1; side += 2)
        {
            Part(detail, "Ear", skin, side * .108f, 1.617f, .001f,
                .044f, .075f, .051f, PrimitiveType.Sphere);
            Part(detail, "Eye White", white, side * .052f, 1.645f, -.112f,
                .043f, .019f, .013f, PrimitiveType.Sphere);
            Part(detail, "Brow", dark, side * .052f, 1.676f, -.112f,
                .047f, .010f, .012f, PrimitiveType.Sphere);
            Part(detail, "Cuff", white, side * .24f, .902f, 0, .096f, .038f, .114f);

            Transform lapel = Part(detail, "Lapel", clothes, side * .075f, 1.297f, -.137f,
                .053f, .185f, .023f);
            lapel.localRotation = Quaternion.Euler(0, 0, side * -21f);
        }

        Part(detail, "Mouth", burgundy, 0, 1.553f, -.113f,
            .058f, .011f, .014f, PrimitiveType.Sphere);
        if (lawyer)
            Part(detail, "Tie", burgundy, 0, 1.268f, -.159f,
                .046f, .181f, .020f, PrimitiveType.Sphere);

        Undo.RegisterCreatedObjectUndo(detail.gameObject, "Detail Courtroom Character");
    }

    private static Texture2D WoodTexture(string name, bool planks)
    {
        string path = Folder + "/" + name + ".asset";
        Texture2D saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (saved != null) return saved;

        const int size = 256;
        const float tau = 6.2831853f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        texture.name = name;
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Trilinear;
        texture.anisoLevel = 8;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size;
                float v = (y + .5f) / size;
                float across = planks ? u : v;
                float along = planks ? v : u;
                float warp = .24f * Mathf.Sin(tau * along)
                    + .12f * Mathf.Sin(tau * (3 * along + across));
                float wave = Mathf.Sin(tau * (37 * across + warp));
                float shade = .85f + .075f * wave
                    + .042f * Mathf.Sin(tau * (83 * across + warp));

                if (planks)
                {
                    int board = Mathf.FloorToInt(u * 12);
                    float edge = Mathf.Repeat(u * 12, 1f);
                    float joint = Mathf.Repeat(v * 2 + board * .371f, 1f);
                    shade += .09f * Mathf.Sin(board * 2.19f);

                    if (edge < .04f || edge > .96f || joint < .013f || joint > .987f)
                        shade *= .59f;
                }

                byte value = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(shade));
                pixels[y * size + x] = new Color32(value, value, value, 255);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(true);
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    private static Material Make(
        Shader shader, string name, Color color, Texture2D texture,
        float smoothness, Vector2? tiling = null)
    {
        string path = Folder + "/" + name + "-" + shader.name.Replace("/", "-") + ".mat";
        Material saved = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (saved != null) return saved;

        var material = new Material(shader) { name = name };
        string colorName = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
        if (material.HasProperty(colorName))
            material.SetColor(colorName, color);

        if (texture != null)
        {
            string map = "_MainTex";
            if (material.HasProperty("_BaseMap"))
                map = "_BaseMap";
            else if (material.HasProperty("_BaseColorMap"))
                map = "_BaseColorMap";

            if (material.HasProperty(map))
            {
                material.SetTexture(map, texture);
                if (tiling.HasValue)
                    material.SetTextureScale(map, tiling.Value);
            }
        }

        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", smoothness);

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Renderer Surface(Transform item)
    {
        return item != null ? item.GetComponent<Renderer>() : null;
    }

    private static void Set(Renderer renderer, Material material)
    {
        Undo.RecordObject(renderer, "Set Courtroom Material");
        renderer.sharedMaterial = material;
    }

    private static Transform Group(Transform parent, string name)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static Transform Part(
        Transform parent, string name, Material material,
        float x, float y, float z, float width, float height, float depth,
        PrimitiveType shape = PrimitiveType.Cube)
    {
        GameObject item = GameObject.CreatePrimitive(shape);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = new Vector3(x, y, z);
        item.transform.localScale = new Vector3(width, height, depth);
        item.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(item.GetComponent<Collider>());
        return item.transform;
    }
}