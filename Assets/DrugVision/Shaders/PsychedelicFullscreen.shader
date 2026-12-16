
Shader "Custom/PsychedelicFullscreen"
{
    Properties
    {
        _GhostStrength ("Ghost Strength", Range(0, 1)) = 0
        _GhostOffset ("Ghost Offset", Vector) = (0, 0, 0, 0)
        _KaleidoStrength ("Kaleido Strength", Range(0, 1)) = 0
        _KaleidoscopeBlend ("Kaleidoscope Blend", Range(0, 1)) = 0.55
        [HideInInspector] _KaleidoActive ("Kaleidoscope Active", Float) = 0
        _Segments ("Segments", Float) = 6
        _Rotation ("Rotation", Float) = 0
        _Zoom ("Zoom", Float) = 0.8
        _HueShift ("Hue Shift", Float) = 0
        _RainbowScale ("Rainbow Scale", Float) = 6
        _PsychStrength ("Psych Strength", Range(0, 1)) = 0
        _SatBoost ("Saturation Boost", Float) = 1.2
        _Wobble ("Wobble", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "PsychedelicPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _GhostStrength;
                float4 _GhostOffset;
                float _KaleidoStrength;
                float _KaleidoscopeBlend;
                float _KaleidoActive;
                float _Segments;
                float _Rotation;
                float _Zoom;
                float _HueShift;
                float _RainbowScale;
                float _PsychStrength;
                float _SatBoost;
                float _Wobble;
                float _DrivingTime;
            CBUFFER_END

            // 鏡射式重複：座標超出 0~1 時像鏡子一樣反射回來
            float2 MirrorRepeat(float2 x)
            {
                return 1.0 - abs(frac(x * 0.5) * 2.0 - 1.0);
            }

            // 色相旋轉
            float3 HueRotate(float3 c, float angle)
            {
                float3 k = float3(0.57735, 0.57735, 0.57735);
                float cosA = cos(angle);
                float sinA = sin(angle);
                return c * cosA + cross(k, c) * sinA + k * dot(k, c) * (1.0 - cosA);
            }

            // 取樣畫面，並疊上兩層偏移的殘影（疊影 / 雙重影像）
            float4 SampleScene(float2 uv)
            {
                float4 c  = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearRepeat, uv, 0);
                float4 g1 = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearRepeat, uv + _GhostOffset.xy, 0);
                float4 g2 = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearRepeat, uv - _GhostOffset.xy * 0.6, 0);
                c = lerp(c, g1, _GhostStrength * 0.5);
                c = lerp(c, g2, _GhostStrength * 0.25);
                return c;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                // 波動扭曲（像世界在融化）
                uv += _Wobble * float2(sin(uv.y * 25.0 + _DrivingTime * 2.0), cos(uv.x * 25.0 + _DrivingTime * 1.7));

                // 萬花筒：把畫面轉成極座標，切成幾片並鏡射
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = uv - 0.5;
                p.x *= aspect;
                float r = length(p);
                if (_KaleidoActive > 0.5)
                {
                    float a = atan2(p.y, p.x) + _Rotation;
                    float seg = 6.2831853 / max(_Segments, 1.0);
                    a = a - seg * floor(a / seg);
                    a = abs(a - seg * 0.5);
                    float2 folded = float2(cos(a), sin(a)) * r * _Zoom;

                    // 只改變取樣位置，直到調色完成才混入原始畫面。
                    float2 warped = lerp(p, folded, saturate(_KaleidoStrength));
                    warped.x /= aspect;
                    uv = MirrorRepeat(warped + 0.5);
                }
                float4 col = SampleScene(uv);

                // 彩虹色：色相隨時間與離中心的距離改變，並提高飽和度
                float hue = (_HueShift + r * _RainbowScale) * _PsychStrength;
                float3 rgb = HueRotate(col.rgb, hue);
                float lum = dot(rgb, float3(0.299, 0.587, 0.114));
                rgb = lerp(float3(lum, lum, lum), rgb, 1.0 + _PsychStrength * _SatBoost);

                half4 processed = half4(saturate(rgb), 1.0);
                if (_KaleidoActive > 0.5)
                {
                    half4 original = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                    return lerp(original, processed, saturate(_KaleidoscopeBlend));
                }
                return processed;
            }
            ENDHLSL
        }
    }
}
