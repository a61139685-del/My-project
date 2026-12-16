// 醒來眨眼效果（URP 全螢幕 shader）：黑畫面只剩場景線條 → 眼皮 → 模糊
// 由 WakeUpBlinkFeature 使用，不需要手動建立材質。
Shader "Hidden/WakeUpBlink"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "WakeUpBlink"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float  _Blackout;        // 0 = 原畫面，1 = 全黑只剩線
            float  _EdgeBrightness;  // 線的亮度（淡入用）
            float4 _EdgeColor;
            float  _EdgeThickness;
            float  _EdgeMaxDistance;
            float  _LidOpen;         // 眼皮：0 = 閉上，1 = 全開
            float  _LidSoftness;
            float  _Blur;            // 0~1：剛睜眼時的模糊
            float  _Seed;            // 線的閃爍

            // 用深度 + 法線的不連續找出場景的輪廓線
            float EdgeMask(float2 uv)
            {
                float2 o   = _ScreenSize.zw * _EdgeThickness;
                float2 uv0 = uv + float2(-o.x, -o.y);
                float2 uv1 = uv + float2( o.x,  o.y);
                float2 uv2 = uv + float2( o.x, -o.y);
                float2 uv3 = uv + float2(-o.x,  o.y);

                float dC = LinearEyeDepth(SampleSceneDepth(uv),  _ZBufferParams);
                float d0 = LinearEyeDepth(SampleSceneDepth(uv0), _ZBufferParams);
                float d1 = LinearEyeDepth(SampleSceneDepth(uv1), _ZBufferParams);
                float d2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
                float d3 = LinearEyeDepth(SampleSceneDepth(uv3), _ZBufferParams);
                float depthDiff = sqrt((d1 - d0) * (d1 - d0) + (d3 - d2) * (d3 - d2)) / max(dC, 1e-3);

                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);
                float normalDiff = sqrt(dot(n1 - n0, n1 - n0) + dot(n3 - n2, n3 - n2));

                float edge = max(smoothstep(0.08, 0.16, depthDiff), smoothstep(0.5, 0.8, normalDiff));
                float nearest = min(dC, min(min(d0, d1), min(d2, d3)));
                edge *= 1 - smoothstep(_EdgeMaxDistance * 0.6, _EdgeMaxDistance, nearest); // 遠處淡出：近的先浮現
                return edge;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_LidOpen <= 0.0) return half4(0, 0, 0, 1);
                float2 uv = input.texcoord;

                // 剛睜眼的模糊（8 點圓盤）
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                if (_Blur > 0.001)
                {
                    float r = _Blur * 0.012;
                    half3 sum = col;
                    [unroll] for (int i = 0; i < 8; i++)
                    {
                        float a = i * 0.785398;
                        float2 d = float2(cos(a), sin(a) * _ScreenSize.x / _ScreenSize.y) * r;
                        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + d).rgb;
                    }
                    col = sum / 9.0;
                }

                // 黑畫面 + 線：線帶一點手繪感的閃爍
                if (_Blackout > 0.001)
                {
                    float edge = EdgeMask(uv);
                    float flicker = lerp(0.65, 1.0, Hash(floor(uv * float2(90, 50)) + _Seed));
                    half3 lines = _EdgeColor.rgb * edge * flicker * _EdgeBrightness;
                    col = lerp(col, lines, _Blackout);
                }

                // 眼皮：上下兩片弧形，中間是眼睛形狀的開口
                if (_LidOpen < 0.999)
                {
                    float2 p = (uv - 0.5) * 2.0;                       // -1 ~ 1
                    float x = p.x / 1.15;
                    float h = _LidOpen * 1.7 * sqrt(saturate(1.0 - x * x));
                    float soft = _LidSoftness * (0.35 + (1.0 - _LidOpen));
                    float mask = 1.0 - smoothstep(h - soft, h, abs(p.y));
                    col *= mask;
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
