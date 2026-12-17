using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

[DefaultExecutionOrder(365)]
[DisallowMultipleComponent]
public sealed class CourtroomGlobalLighting : MonoBehaviour
{
    [SerializeField, Range(.35f, 1.7f)] private float realtimeFillIntensity = 1.05f;

    private const string FillName = "Realtime Daylight Fill";

    private static readonly Color Sky = new Color(.60f, .62f, .66f);
    private static readonly Color Walls = new Color(.47f, .48f, .50f);
    private static readonly Color Ground = new Color(.35f, .31f, .28f);

    private Light daylight;
    private Transform foyer;
    private float nextFoyerCheck;

    private void Start()
    {
        Transform baked = transform.Find("Baked Courtroom Lighting");
        if (baked == null) return;

        Transform runtimeLights = transform.Find("Courtroom Soft Lighting");
        if (runtimeLights != null)
            runtimeLights.gameObject.SetActive(false);

        Transform fill = baked.Find(FillName);
        if (fill == null)
        {
            fill = new GameObject(FillName).transform;
            fill.SetParent(baked, false);
        }

        daylight = fill.GetComponent<Light>();
        if (daylight == null)
            daylight = fill.gameObject.AddComponent<Light>();

        ConfigureDaylight(daylight, realtimeFillIntensity);
        ApplyAmbient();

        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
    }

    private void LateUpdate()
    {
        if (daylight == null) return;

        daylight.intensity = realtimeFillIntensity;

        if (foyer == null && Time.unscaledTime >= nextFoyerCheck)
        {
            nextFoyerCheck = Time.unscaledTime + .3f;
            GameObject room = GameObject.Find("Departure · Night Foyer");
            if (room != null)
                foyer = room.transform;
        }

        daylight.enabled = foyer == null || !foyer.gameObject.activeInHierarchy;
    }

    private static void ConfigureDaylight(Light light, float intensity)
    {
        light.type = LightType.Directional;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        light.transform.localRotation = Quaternion.Euler(26f, -13f, 0f);
        light.color = new Color(1f, .98f, .95f);
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        light.enabled = true;
    }

    private static void ApplyAmbient()
    {
        RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
        if (asset != null && asset.GetType().Name == "HDRenderPipelineAsset")
            return;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Sky;
        RenderSettings.ambientEquatorColor = Walls;
        RenderSettings.ambientGroundColor = Ground;
    }

#if UNITY_EDITOR
    [MenuItem("Tools/Standalone Courtroom/Set Up Global Illumination")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            return;

        Transform court = Selection.activeTransform;
        while (court != null && court.Find("Room") == null)
            court = court.parent;

        if (court == null || court.Find("Trial Camera") == null)
        {
            Debug.LogWarning("請先在 Hierarchy 選取 Standalone Courtroom。");
            return;
        }

        Scene scene = court.gameObject.scene;

        if (scene != SceneManager.GetActiveScene())
        {
            Debug.LogWarning("請先將法庭場景設為 Active Scene，再套用 GI。", court);
            return;
        }

        if (string.IsNullOrEmpty(scene.path))
        {
            Debug.LogWarning("請先儲存法庭場景，再建立專用的 Lighting Settings。", court);
            return;
        }

        SetLightingSettings(scene.path);

        if (!court.TryGetComponent(out CourtroomGlobalLighting setup))
            setup = Undo.AddComponent<CourtroomGlobalLighting>(court.gameObject);

        var meshes = new Dictionary<Mesh, Mesh>();

        MarkStatic(court.Find("Room"), meshes);
        MarkStatic(court.Find("Woodwork"), meshes);
        MarkStatic(court.Find("Courtroom Architectural Details"), meshes);
        MarkStatic(court.Find("Courtroom Finish"), meshes);

        foreach (Light light in court.Find("Room").GetComponentsInChildren<Light>(true))
        {
            if (light.name == "Ceiling Light" ||
                light.name == "Judge Face Light" ||
                light.name == "Lawyer Face Light")
            {
                DisableOldLight(light);
            }
        }

        DisableOldLight(court.Find("Courtroom Finish/Soft Courtroom Fill")
            ?.GetComponent<Light>());
        DisableOldLight(court.Find("Courtroom Architectural Details/Soft Courtroom Fill")
            ?.GetComponent<Light>());

        Transform rig = court.Find("Baked Courtroom Lighting");
        if (rig == null)
        {
            rig = new GameObject("Baked Courtroom Lighting").transform;
            rig.SetParent(court, false);
            Undo.RegisterCreatedObjectUndo(rig.gameObject, "Create Courtroom GI");
        }

        Transform daylightNode = rig.Find(FillName);
        if (daylightNode == null)
        {
            daylightNode = new GameObject(FillName).transform;
            daylightNode.SetParent(rig, false);
            Undo.RegisterCreatedObjectUndo(daylightNode.gameObject, "Create Realtime Daylight");
        }

        Light daylight = daylightNode.GetComponent<Light>();
        if (daylight == null)
            daylight = Undo.AddComponent<Light>(daylightNode.gameObject);

        Undo.RecordObject(daylight, "Adjust Realtime Daylight");
        Undo.RecordObject(daylightNode, "Aim Realtime Daylight");
        ConfigureDaylight(daylight, setup.realtimeFillIntensity);

        BuildLight(rig, "Bench Key",
            new Vector3(-.95f, 4.27f, 3.9f), new Vector3(0f, 1.70f, 5.85f),
            new Color(1f, .94f, .87f), 3.1f, 8f, 78f);

        BuildLight(rig, "Bench Fill",
            new Vector3(2.8f, 3.75f, 3.28f), new Vector3(0f, 1.63f, 5.82f),
            new Color(.93f, .96f, 1f), 1.72f, 8f, 86f);

        BuildLight(rig, "Center Fixture",
            new Vector3(0f, 4.43f, 1.40f), new Vector3(0f, .3f, .15f),
            new Color(1f, .97f, .93f), 3.25f, 9f, 109f);

        BuildLight(rig, "Gallery Fixture",
            new Vector3(0f, 4.43f, -3.60f), new Vector3(0f, .25f, -4.55f),
            new Color(.96f, .98f, 1f), 3.15f, 9f, 112f);

        BuildLight(rig, "Gallery Face Fill",
            new Vector3(.75f, 3.35f, -1.70f), new Vector3(-2.12f, 1.48f, -3.50f),
            new Color(1f, .96f, .91f), 1.15f, 7.5f, 80f);

        LightProbeGroup probes = rig.GetComponent<LightProbeGroup>();
        if (probes == null)
            probes = Undo.AddComponent<LightProbeGroup>(rig.gameObject);

        Undo.RecordObject(probes, "Arrange Courtroom Light Probes");

        var samples = new List<Vector3>();
        float[] rows = { -5.35f, -3.1f, 0f, 3.1f, 5.35f };
        float[] columns = { -6.4f, -4.05f, -1.15f, 1.5f, 4.2f, 6.1f };
        float[] heights = { .72f, 1.50f, 2.55f };

        foreach (float x in rows)
            foreach (float z in columns)
                foreach (float height in heights)
                    samples.Add(new Vector3(x, height, z));

        probes.probePositions = samples.ToArray();

        ApplyAmbient();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("即時補光已套用。可先按 Play，再用 Generate Lighting 更新 GI。", court);
    }

    private static void SetLightingSettings(string scenePath)
    {
        string sceneId = AssetDatabase.AssetPathToGUID(scenePath);
        string path = "Assets/CourtroomLighting-" + sceneId + ".lighting";
        LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);

        if (settings == null)
        {
            settings = new LightingSettings { name = "Courtroom Lighting" };
            AssetDatabase.CreateAsset(settings, path);
        }

        Undo.RecordObject(settings, "Set Courtroom Lighting Settings");

        settings.bakedGI = true;
        settings.realtimeGI = false;
        settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        settings.lightmapResolution = 24f;
        settings.lightmapMaxSize = 2048;

        EditorUtility.SetDirty(settings);
        Lightmapping.lightingSettings = settings;
    }

    private static void DisableOldLight(Light light)
    {
        if (light == null || !light.enabled) return;

        Undo.RecordObject(light, "Disable Original Courtroom Light");
        light.enabled = false;
    }

    private static void MarkStatic(Transform group, Dictionary<Mesh, Mesh> meshes)
    {
        if (group == null) return;

        foreach (MeshRenderer renderer in group.GetComponentsInChildren<MeshRenderer>())
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Mesh mesh = filter.sharedMesh;

            if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord1))
            {
                if (!mesh.isReadable)
                {
                    Debug.LogWarning(
                        "這個網格需要 Lightmap UV。可在 Model Importer 勾選 Generate Lightmap UVs。",
                        filter);
                    continue;
                }

                if (!meshes.TryGetValue(mesh, out Mesh mapped))
                {
                    mapped = Instantiate(mesh);
                    mapped.name = mesh.name + " Lightmap UV";
                    Unwrapping.GenerateSecondaryUVSet(mapped);

                    string path = AssetDatabase.GenerateUniqueAssetPath(
                        "Assets/Courtroom Lightmap Mesh.asset");

                    AssetDatabase.CreateAsset(mapped, path);
                    meshes.Add(mesh, mapped);
                }

                Undo.RecordObject(filter, "Assign Courtroom Lightmap Mesh");
                filter.sharedMesh = mapped;
            }

            GameObject item = renderer.gameObject;
            Undo.RecordObject(item, "Mark Courtroom Surface for GI");

            GameObjectUtility.SetStaticEditorFlags(item,
                GameObjectUtility.GetStaticEditorFlags(item) | StaticEditorFlags.ContributeGI);

            Undo.RecordObject(renderer, "Receive Courtroom Lightmap");
            renderer.receiveGI = ReceiveGI.Lightmaps;
        }
    }

    private static void BuildLight(
        Transform rig, string name, Vector3 position, Vector3 target,
        Color color, float intensity, float range, float angle)
    {
        Transform node = rig.Find(name);

        if (node == null)
        {
            node = new GameObject(name).transform;
            node.SetParent(rig, false);
            Undo.RegisterCreatedObjectUndo(node.gameObject, "Create GI Light");
        }

        Undo.RecordObject(node, "Place GI Light");
        node.localPosition = position;
        node.LookAt(rig.TransformPoint(target), rig.up);

        Light light = node.GetComponent<Light>();
        if (light == null)
            light = Undo.AddComponent<Light>(node.gameObject);

        Undo.RecordObject(light, "Configure GI Light");

        light.lightmapBakeType = LightmapBakeType.Mixed;
        light.type = LightType.Spot;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * .56f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = .69f;
        light.bounceIntensity = 1f;
    }
#endif
}