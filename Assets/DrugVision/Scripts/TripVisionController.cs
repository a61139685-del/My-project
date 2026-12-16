using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class TripVisionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DrugDrivingMonoBehavior driver;
    public Material psychedelicMaterial;

    [Header("Auto Schedule")]
    public bool autoSchedule = true;
    [Min(0f)] public float firstTripDelay = 15f;
    [Min(0.01f)] public float modeInterval = 5f;
    public bool loop = true;

    [Header("Ghost Settings")]
    [HideInInspector] public float ghostStartDelay = 10f;
    [HideInInspector] public float ghostBuildDuration = 30f;
    [HideInInspector] [Range(0f, 1f)] public float ghostMaxNormal = 0.6f;
    [Range(0f, 1f)] public float ghostMaxTrip = 1f;
    [HideInInspector] public float ghostOffsetNormal = 0.02f;
    public float ghostOffsetTrip = 0.05f;

    [Header("Kaleidoscope Mode")]
    [Tooltip("鏡射取樣座標的變形幅度")]
    [Range(0f, 1f)] public float kaleidoStrength = 0.55f;
    [Tooltip("0 顯示原始畫面，1 顯示完整的萬花筒處理結果")]
    [Range(0f, 1f)] public float kaleidoscopeBlend = 0.55f;
    public int minSegments = 5;
    public int maxSegments = 9;
    public float kaleidoWobble = 0.006f;
    public float kaleidoRainbowScale = 2f;
    public float kaleidoHueSpeed = 0.4f;
    public float kaleidoRotateSpeed = 0.15f;
    public float kaleidoZoom = 1f;
    public float kaleidoSatBoost = 0.4f;

    [Header("Liquid Melt Mode")]
    [Range(0f, 1f)] public float liquidWobble = 0.02f;
    [Range(0f, 1f)] public float colorShiftStrength = 0.18f;
    public float liquidHueSpeed = 0.15f;
    public float liquidRainbowScale = 0f;
    public float liquidSatBoost = 0.3f;

    [Header("Double Vision Mode")]
    [Range(0f, 1f)] public float doubleVisionStrength = 1f;
    public float doubleVisionOffset = 0.07f;

    // 0 = Normal
    // 1 = Kaleidoscope
    // 2 = Liquid Melt
    // 3 = Double Vision
    private int currentMode;
    private int currentSlot = -1;
    private int segments;
    private Material runtimeMaterial;
    private readonly System.Random segmentRandom = new System.Random();

    internal Material ActiveMaterial => isActiveAndEnabled && driver != null &&
        driver.isActiveAndEnabled && currentMode != 0 ? runtimeMaterial : null;

    private void OnEnable()
    {
        if (driver == null || psychedelicMaterial == null)
        {
            Debug.LogError("TripVision requires a driver and a material.", this);
            return;
        }

        runtimeMaterial = new Material(psychedelicMaterial) { hideFlags = HideFlags.HideAndDontSave };
        ResetTimeline();
    }

    private void OnDisable()
    {
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
        runtimeMaterial = null;
    }

    public void ResetTimeline()
    {
        currentSlot = -1;
        currentMode = 0;
    }

    private void LateUpdate()
    {
        if (runtimeMaterial == null || driver == null || !driver.isActiveAndEnabled)
            return;

        // Keep the last rendered mode and its animation phase at impact.
        if (driver.HasCrashed)
            return;

        double elapsed = driver.DrivingElapsed;
        if (!autoSchedule || elapsed < firstTripDelay)
        {
            ResetTimeline();
            return;
        }

        int slot = (int)((elapsed - firstTripDelay) / Mathf.Max(0.01f, modeInterval));
        if (!loop)
            slot = Mathf.Min(slot, 2);

        if (slot != currentSlot)
        {
            currentSlot = slot;
            currentMode = slot % 3 + 1;
            if (currentMode == 1)
            {
                // Keep the driving system's UnityEngine.Random sequence untouched.
                int min = Mathf.Max(1, minSegments);
                segments = segmentRandom.Next(min, Mathf.Max(min, maxSegments) + 1);
            }
        }

        ApplyVisuals((float)elapsed);
    }

    private void ApplyVisuals(float t)
    {
        runtimeMaterial.SetFloat("_DrivingTime", t);
        runtimeMaterial.SetFloat("_KaleidoActive", currentMode == 1 ? 1f : 0f);
        float ghost = currentMode == 3 ? doubleVisionStrength : ghostMaxTrip;
        float offsetSize = currentMode == 3 ? doubleVisionOffset : ghostOffsetTrip;

        // 動態殘影偏移
        Vector4 offset = new Vector4(
            Mathf.Sin(t * 1.3f) * offsetSize,
            Mathf.Sin(t * 0.9f) * offsetSize * 0.4f,
            0f,
            0f
        );

        runtimeMaterial.SetFloat("_GhostStrength", ghost);
        runtimeMaterial.SetVector("_GhostOffset", offset);

        if (currentMode == 1)
        {
            // 模式一：萬花筒
            runtimeMaterial.SetFloat("_KaleidoscopeBlend", kaleidoscopeBlend);
            runtimeMaterial.SetFloat(
                "_KaleidoStrength",
                kaleidoStrength
            );

            runtimeMaterial.SetFloat("_Segments", segments);
            runtimeMaterial.SetFloat(
                "_Rotation",
                t * kaleidoRotateSpeed
            );

            runtimeMaterial.SetFloat("_Zoom", kaleidoZoom);
            runtimeMaterial.SetFloat(
                "_HueShift",
                t * kaleidoHueSpeed
            );

            runtimeMaterial.SetFloat(
                "_RainbowScale",
                kaleidoRainbowScale
            );

            runtimeMaterial.SetFloat("_PsychStrength", 1f);
            runtimeMaterial.SetFloat("_SatBoost", kaleidoSatBoost);
            runtimeMaterial.SetFloat("_Wobble", kaleidoWobble);
        }
        else if (currentMode == 2)
        {
            // 模式二：液態融化
            runtimeMaterial.SetFloat("_KaleidoStrength", 0f);
            runtimeMaterial.SetFloat("_Segments", 6f);
            runtimeMaterial.SetFloat("_Rotation", 0f);
            runtimeMaterial.SetFloat("_Zoom", 0.8f);

            runtimeMaterial.SetFloat(
                "_HueShift",
                t * liquidHueSpeed
            );

            runtimeMaterial.SetFloat(
                "_RainbowScale",
                liquidRainbowScale
            );

            runtimeMaterial.SetFloat(
                "_PsychStrength",
                colorShiftStrength
            );

            runtimeMaterial.SetFloat(
                "_SatBoost",
                liquidSatBoost
            );

            runtimeMaterial.SetFloat("_Wobble", liquidWobble);
        }
        else if (currentMode == 3)
        {
            // 模式三：雙重影像
            runtimeMaterial.SetFloat("_KaleidoStrength", 0f);
            runtimeMaterial.SetFloat("_Segments", 6f);
            runtimeMaterial.SetFloat("_Rotation", 0f);
            runtimeMaterial.SetFloat("_Zoom", 0.8f);

            runtimeMaterial.SetFloat("_HueShift", 0f);
            runtimeMaterial.SetFloat("_RainbowScale", 6f);
            runtimeMaterial.SetFloat("_PsychStrength", 0f);
            runtimeMaterial.SetFloat("_SatBoost", 1.2f);
            runtimeMaterial.SetFloat("_Wobble", 0f);
        }
    }
}
