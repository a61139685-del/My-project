using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace WakeUpEffect
{
    /// <summary>醒來效果目前的數值（WakeUpBlink 每幀寫入；不在播的時候整個 pass 跳過，不耗效能）</summary>
    public static class WakeUpBlinkState
    {
        public static bool active;
        /// <summary>0 = 原畫面，1 = 全黑只剩線</summary>
        public static float blackout;
        public static float edgeBrightness;
        public static Color edgeColor = Color.white;
        public static float edgeThickness = 1.2f;
        public static float edgeMaxDistance = 60f;
        /// <summary>眼皮：0 = 閉上，1 = 全開</summary>
        public static float lidOpen = 1f;
        public static float lidSoftness = 0.12f;
        public static float blur;
        public static float seed;
        /// <summary>Feature 最後一次執行的時間（用來提醒「Renderer 沒加 Feature」）</summary>
        public static float lastRenderedAt = -1f;
    }

    /// <summary>
    /// 醒來眨眼效果的 Renderer Feature（URP 17 / Unity 6，Render Graph）。
    /// 加到 URP Renderer（例如 PC_Renderer）的 Renderer Features 清單裡，Shader 欄位指定 Hidden/WakeUpBlink。
    /// </summary>
    public class WakeUpBlinkFeature : ScriptableRendererFeature
    {
        [Tooltip("指定 Hidden/WakeUpBlink（打包時才會一起包進去）")]
        public Shader shader;
        [Tooltip("要蓋住 UI 以外的所有東西：放在後處理之後")]
        public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

        Material material;
        Pass pass;

        public override void Create()
        {
            if (!shader) shader = Shader.Find("Hidden/WakeUpBlink");
            if (!shader) { Debug.LogWarning($"{name}: 找不到 shader Hidden/WakeUpBlink"); return; }
            CoreUtils.Destroy(material);
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new Pass(material);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || pass == null || !WakeUpBlinkState.active) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return;
            bool shortBlink = WakeUpBlink.Current && WakeUpBlink.Current.IsShortBlink;
            if (shortBlink && renderingData.cameraData.camera.gameObject != WakeUpBlink.Current.gameObject) return;
            pass.ConfigureInput(shortBlink ? ScriptableRenderPassInput.None :
                ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            WakeUpBlinkState.lastRenderedAt = Time.unscaledTime;
            pass.renderPassEvent = renderPassEvent;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        class Pass : ScriptableRenderPass
        {
            static readonly int BlackoutId = Shader.PropertyToID("_Blackout");
            static readonly int EdgeBrightnessId = Shader.PropertyToID("_EdgeBrightness");
            static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
            static readonly int EdgeThicknessId = Shader.PropertyToID("_EdgeThickness");
            static readonly int EdgeMaxDistanceId = Shader.PropertyToID("_EdgeMaxDistance");
            static readonly int LidOpenId = Shader.PropertyToID("_LidOpen");
            static readonly int LidSoftnessId = Shader.PropertyToID("_LidSoftness");
            static readonly int BlurId = Shader.PropertyToID("_Blur");
            static readonly int SeedId = Shader.PropertyToID("_Seed");

            readonly Material material;

            public Pass(Material material)
            {
                this.material = material;
                profilingSampler = new ProfilingSampler("Wake-Up Blink");
                requiresIntermediateTexture = true;
                // 線條要用深度和法線（URP 會自動產生，不用另外設定）
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                material.SetFloat(BlackoutId, WakeUpBlinkState.blackout);
                material.SetFloat(EdgeBrightnessId, WakeUpBlinkState.edgeBrightness);
                material.SetColor(EdgeColorId, WakeUpBlinkState.edgeColor);
                material.SetFloat(EdgeThicknessId, Mathf.Max(0.5f, WakeUpBlinkState.edgeThickness));
                material.SetFloat(EdgeMaxDistanceId, Mathf.Max(1f, WakeUpBlinkState.edgeMaxDistance));
                material.SetFloat(LidOpenId, Mathf.Clamp01(WakeUpBlinkState.lidOpen));
                material.SetFloat(LidSoftnessId, Mathf.Max(0.001f, WakeUpBlinkState.lidSoftness));
                material.SetFloat(BlurId, Mathf.Clamp01(WakeUpBlinkState.blur));
                material.SetFloat(SeedId, WakeUpBlinkState.seed);

                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "_WakeUpBlinkTexture";
                desc.clearBuffer = false;
                desc.depthBufferBits = DepthBits.None;
                TextureHandle destination = renderGraph.CreateTexture(desc);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0), "Wake-Up Blink");
                resources.cameraColor = destination;
            }
        }
    }
}
