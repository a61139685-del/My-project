using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
#endif

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class CourtroomVisualQuality : MonoBehaviour
{
    [SerializeField, Range(1f, 1.4f)] private float urpRenderScale = 1.15f;
    [SerializeField] private bool forceCharacterLod0 = true;

    private readonly List<LODGroup> forcedGroups = new List<LODGroup>();
    private AnisotropicFiltering previousFiltering;
    private bool needsLodCheck;

    private void OnEnable()
    {
        previousFiltering = QualitySettings.anisotropicFiltering;

        if (previousFiltering == AnisotropicFiltering.Disable)
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;

        needsLodCheck = true;
    }

    private void LateUpdate()
    {
        if (!needsLodCheck) return;

        needsLodCheck = false;
        ApplyCharacterDetail();
    }

    private void ApplyCharacterDetail()
    {
        if (!forceCharacterLod0) return;

        foreach (LODGroup group in GetComponentsInChildren<LODGroup>(true))
        {
            if (!group.enabled || !group.gameObject.activeInHierarchy || group.lodCount < 2)
                continue;

            LOD[] levels = group.GetLODs();
            bool genSuit = false;

            foreach (Renderer part in levels[0].renderers)
            {
                if (part is SkinnedMeshRenderer skin && skin.enabled &&
                    skin.sharedMesh != null && skin.sharedMesh.name.StartsWith(
                        "genSuit", System.StringComparison.OrdinalIgnoreCase))
                {
                    genSuit = true;
                    break;
                }
            }

            if (!genSuit) continue;

            group.ForceLOD(0);
            forcedGroups.Add(group);
        }
    }

    private void OnDisable()
    {
        QualitySettings.anisotropicFiltering = previousFiltering;

        foreach (LODGroup group in forcedGroups)
        {
            if (group != null)
                group.ForceLOD(-1);
        }

        forcedGroups.Clear();
    }

#if UNITY_EDITOR
    [ContextMenu("Apply Desktop Courtroom Quality")]
    private void ApplyDesktopQuality()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("請停止 Play，再套用法庭畫質設定。", this);
            return;
        }

        var textures = new HashSet<string>();
        CollectTextures(gameObject, textures);

        CourtroomStandalone court = GetComponent<CourtroomStandalone>();
        if (court != null)
        {
            var data = new SerializedObject(court);
            string[] fields = { "judgeModel", "lawyerModel", "woodMaterial", "floorMaterial" };

            foreach (string field in fields)
            {
                Object asset = data.FindProperty(field)?.objectReferenceValue;

                if (asset is GameObject model)
                    CollectTextures(model, textures);

                if (asset is Material material)
                    CollectTextures(material, textures);
            }
        }

        int reimported = 0;
        foreach (string path in textures)
        {
            if (UpgradeTexture(path))
                reimported++;
        }

        ApplyUrpSettings();
        AssetDatabase.SaveAssets();

        Debug.Log(
            $"法庭畫質已套用。已檢查 {textures.Count} 張場景材質貼圖，"
            + $"重新匯入 {reimported} 張。請用 Game 視窗的 1920 × 1080 檢查近景和地板。",
            this);
    }

    private static void CollectTextures(GameObject root, HashSet<string> paths)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material material in renderer.sharedMaterials)
                CollectTextures(material, paths);
        }
    }

    private static void CollectTextures(Material material, HashSet<string> paths)
    {
        if (material == null || material.shader == null) return;

        foreach (string slot in material.GetTexturePropertyNames())
        {
            Texture2D texture = material.GetTexture(slot) as Texture2D;
            if (texture == null) continue;

            string path = AssetDatabase.GetAssetPath(texture);
            if (path.StartsWith("Assets/", System.StringComparison.Ordinal))
                paths.Add(path);
        }
    }

    private static bool UpgradeTexture(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            return false;

        if (importer.textureShape != TextureImporterShape.Texture2D ||
            (importer.textureType != TextureImporterType.Default &&
             importer.textureType != TextureImporterType.NormalMap))
            return false;

        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        int sourceSize = Mathf.Max(width, height);
        if (sourceSize <= 256) return false;

        int targetSize = Mathf.Min(4096, Mathf.NextPowerOfTwo(sourceSize));
        TextureImporterPlatformSettings desktop = importer.GetPlatformTextureSettings("Standalone");
        bool boostDesktop = desktop.overridden && desktop.maxTextureSize < targetSize;

        bool changed = importer.maxTextureSize < targetSize || boostDesktop ||
            !importer.mipmapEnabled || !importer.ignoreMipmapLimit ||
            importer.filterMode != FilterMode.Trilinear || importer.anisoLevel < 8;

        if (!changed) return false;

        importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, targetSize);

        if (boostDesktop)
        {
            desktop.maxTextureSize = targetSize;
            importer.SetPlatformTextureSettings(desktop);
        }

        importer.mipmapEnabled = true;
        importer.ignoreMipmapLimit = true;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = Mathf.Max(importer.anisoLevel, 8);
        importer.SaveAndReimport();
        return true;
    }

    private void ApplyUrpSettings()
    {
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        if (pipeline == null || pipeline.GetType().FullName !=
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset")
        {
            Debug.Log("已處理模型與貼圖。這個品質層的抗鋸齒可在 Project Settings 設定。", this);
            return;
        }

        PropertyInfo scale = pipeline.GetType().GetProperty("renderScale");
        PropertyInfo samples = pipeline.GetType().GetProperty("msaaSampleCount");

        if (scale?.CanWrite != true || samples?.CanWrite != true)
        {
            Debug.LogWarning("請在目前使用的 URP Asset 設定 Render Scale 和 MSAA。", pipeline);
            return;
        }

        Undo.RecordObject(pipeline, "Apply Desktop Courtroom Quality");
        scale.SetValue(pipeline, Mathf.Clamp(urpRenderScale, 1f, 1.4f));
        samples.SetValue(pipeline, Mathf.Max((int)samples.GetValue(pipeline), 4));
        EditorUtility.SetDirty(pipeline);

        Debug.Log(
            $"已更新 URP Asset「{pipeline.name}」的 Render Scale 和 MSAA。",
            pipeline);
    }
#endif
}