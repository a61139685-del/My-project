using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using WakeUpEffect;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class TripVisionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DrugDrivingMonoBehavior driver;
    public Material psychedelicMaterial;

    [Header("Blink")]
    [HideInInspector]
    public bool autoSchedule = false;
    [Min(0f)] public float firstTripDelay = 15f;
    [HideInInspector] public float modeInterval = 5f;
    [HideInInspector] public bool loop = true;

    [Header("Camera Shake")]
    [Min(0f)] public float shakeStartTime = 15f;
    [Tooltip("Seconds since Shake Start Time, intensity from 0 to 1")]
    public AnimationCurve shakeIntensityCurve = new AnimationCurve(
        new Keyframe(0, 0), new Keyframe(10, .15f, .02f, .02f),
        new Keyframe(20, .45f, .035f, .035f), new Keyframe(30, .85f, .035f, .035f),
        new Keyframe(35, 1));
    [Min(0)] public float maximumShakeAmplitude = 2.5f;
    [Min(0)] public float shakeFrequency = 2f;
    [Min(0)] public float positionAmplitude = .025f;
    [Min(0)] public float rotationAmplitude = 12f;
    [Min(0)] public float rollFrequency = .8f;

    private WakeUpBlink blink;
    private Camera drivingCamera;
    private Vector3 savedPosition;
    private Quaternion savedRotation;
    private bool offsetApplied;
    private float lastElapsed;
    private int previousMode;
    private readonly System.Random modeRandom = new System.Random();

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

        drivingCamera = GetComponent<Camera>();
        blink = GetComponent<WakeUpBlink>();
        RenderPipelineManager.beginCameraRendering += ApplyShake;
        RenderPipelineManager.endCameraRendering += RestoreCamera;
        runtimeMaterial = new Material(psychedelicMaterial) { hideFlags = HideFlags.HideAndDontSave };
        ResetTimeline();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyShake;
        RenderPipelineManager.endCameraRendering -= RestoreCamera;
        ResetTimeline();
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
        runtimeMaterial = null;
    }

    public void ResetTimeline()
    {
        CancelBlink();
        RestoreCamera(default, drivingCamera);
        previousMode = currentMode = 0;
        lastElapsed = 0f;
    }

    private bool CanBlink => isActiveAndEnabled && runtimeMaterial && driver &&
        driver.isActiveAndEnabled && !driver.HasCrashed && blink && blink.isActiveAndEnabled;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
            TriggerBlink();
    }

    public void TriggerBlink()
    {
        if (!CanBlink || WakeUpBlink.Current) return;
        if (driver.DrivingElapsed < firstTripDelay)
            blink.PlayShortBlink(null);
        else
            blink.PlayShortBlink(SwitchVision);
    }

    private void CancelBlink()
    {
        if (blink && blink.IsShortBlink) blink.Stop();
    }

    private void SwitchVision()
    {
        if (!CanBlink || driver.DrivingElapsed < firstTripDelay) return;
        if (currentMode != 0)
        {
            currentMode = 0;
            return;
        }

        // Uniformly sample the remaining modes by skipping the previous index.
        int choice = modeRandom.Next(1, previousMode == 0 ? 4 : 3);
        if (previousMode != 0 && choice >= previousMode) choice++;
        previousMode = currentMode = choice;
        if (currentMode == 1)
        {
            int min = Mathf.Max(1, minSegments);
            segments = segmentRandom.Next(min, Mathf.Max(min, maxSegments) + 1);
        }
    }

    private void LateUpdate()
    {
        if (!runtimeMaterial || !driver || !driver.isActiveAndEnabled || driver.HasCrashed)
        {
            CancelBlink();
            return;
        }
        float elapsed = (float)driver.DrivingElapsed;
        if (elapsed < lastElapsed) ResetTimeline();
        lastElapsed = elapsed;
        if (currentMode != 0) ApplyVisuals(elapsed);
    }

    internal float ShakeIntensity => !driver || !driver.isActiveAndEnabled || driver.HasCrashed ||
        driver.DrivingElapsed <= shakeStartTime ? 0f :
        Mathf.Clamp01(shakeIntensityCurve.Evaluate((float)driver.DrivingElapsed - shakeStartTime));

    // Apply the original sway only during rendering, relative to the cockpit pose.
    private void ApplyShake(ScriptableRenderContext context, Camera camera)
    {
        if (camera != drivingCamera || offsetApplied) return;
        float amount = ShakeIntensity;
        if (amount <= 0f) return;
        float t = (float)driver.DrivingElapsed;
        float phase = t * shakeFrequency;
        float sway = Mathf.Sin(phase);
        transform.GetLocalPositionAndRotation(out savedPosition, out savedRotation);
        offsetApplied = true;
        transform.SetLocalPositionAndRotation(
            savedPosition + Vector3.up * (sway * positionAmplitude * amount),
            savedRotation * Quaternion.Euler(
                Mathf.Sin(phase * .7f) * maximumShakeAmplitude * .5f * amount,
                sway * maximumShakeAmplitude * amount,
                Mathf.Sin(t * rollFrequency) * rotationAmplitude * amount));
    }

    private void RestoreCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!offsetApplied || camera != drivingCamera) return;
        transform.SetLocalPositionAndRotation(savedPosition, savedRotation);
        offsetApplied = false;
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
