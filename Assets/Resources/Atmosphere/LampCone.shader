// Gossamer volumetric downward light cone under Moore Isle's sodium streetlamps.
// Uses smooth edge Fresnel softening + vertical attenuation + scene depth fade so the cone
// melts seamlessly into the mist and cobblestone ground without hard edges.
Shader "Orca/Lamp Cone"
{
    Properties
    {
        [HDR] _Color ("Beam Color", Color) = (1.0, 0.65, 0.26, 1.0)
        _Intensity ("Base Intensity", Range(0, 2)) = 0.22
        _EdgePower ("Edge Softness", Range(0.5, 5)) = 2.1
        _VerticalPower ("Vertical Falloff", Range(0.5, 4)) = 1.75
        _SoftDepth ("Ground Depth Fade (m)", Range(0.2, 6)) = 1.8
        _NearFade ("Camera Near Fade (m)", Range(0.5, 10)) = 2.5
        _WeatherBoost ("Mist & Rain Boost", Range(0, 3)) = 1.25
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+2"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        Pass
        {
            Name "LampCone"
            Blend One One
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _EdgePower;
                float _VerticalPower;
                float _SoftDepth;
                float _NearFade;
                float _WeatherBoost;
            CBUFFER_END

            float _FogWeatherFactor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.eyeDepth = -pos.positionVS.z;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.y = 1 at the top (lamp head), 0 at the bottom (ground).
                float v = saturate(input.uv.y);
                float topFade = smoothstep(1.0, 0.88, v);
                float bottomFade = pow(v, _VerticalPower);

                // Grazing angle fade eliminates any visible cone silhouette line.
                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float fresnel = pow(saturate(abs(dot(normalize(input.normalWS), viewDir))), _EdgePower);

                // Subtle slow dust shimmer drifting through the warm cone.
                float shimmer = 0.88 + 0.12 * sin(input.positionWS.y * 1.4 - _Time.y * 0.9 + input.positionWS.x * 0.6);

                float depthFade = 1.0;
                if (unity_OrthoParams.w == 0.0)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    depthFade = saturate((sceneEye - input.eyeDepth) / max(_SoftDepth, 0.05));
                }
                float nearFade = smoothstep(0.6, max(_NearFade, 0.7), input.eyeDepth);
                float weatherMult = 1.0 + saturate(_FogWeatherFactor) * _WeatherBoost;

                float amount = _Intensity * topFade * bottomFade * fresnel * shimmer * depthFade * nearFade * weatherMult;
                float3 col = _Color.rgb * amount;
                col = MixFogColor((half3)col, half3(0, 0, 0), input.fogFactor);
                return half4((half3)col, 0.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
