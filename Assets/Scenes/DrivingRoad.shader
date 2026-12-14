Shader "Driving/Three Lane Road"
{
    Properties
    {
        _LaneWidth("Lane Width", Float) = 3.5
        _Asphalt("Asphalt", Color) = (0.23, 0.25, 0.27, 1)
        _Shoulder("Shoulder", Color) = (0.40, 0.44, 0.38, 1)
        _Paint("Road Paint", Color) = (0.91, 0.91, 0.85, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _LaneWidth;
            half4 _Asphalt;
            half4 _Shoulder;
            half4 _Paint;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 positionXZ : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
<<<<<<< Updated upstream
                output.positionXZ = positionWS.xz;
=======
                // Local axes keep the markings aligned when the road is moved or rotated.
                float2 roadScale = float2(
                    length(TransformObjectToWorldDir(float3(1, 0, 0), false)),
                    length(TransformObjectToWorldDir(float3(0, 0, 1), false)));
                output.positionXZ = positionOS.xz * roadScale;
>>>>>>> Stashed changes
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float lateral = abs(input.positionXZ.y);
                float edge = 1.5 * _LaneWidth;
                float aa = max(fwidth(lateral), 0.001);
                float road = 1.0 - smoothstep(edge - aa, edge + aa, lateral);
                float edgeLine = 1.0 - smoothstep(0.045, 0.045 + aa, abs(lateral - edge + 0.10));
                float divider = 1.0 - smoothstep(0.055, 0.055 + aa, abs(lateral - 0.5 * _LaneWidth));
                float dash = 1.0 - smoothstep(0.16, 0.20, abs(frac(input.positionXZ.x / 11.0) - 0.5));
                float paint = max(edgeLine, divider * dash) * saturate(1.0 - aa * 3.0);
                return lerp(lerp(_Shoulder, _Asphalt, road), _Paint, paint);
            }
            ENDHLSL
        }
    }
}
