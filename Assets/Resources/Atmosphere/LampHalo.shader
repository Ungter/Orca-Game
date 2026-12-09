// Soft additive atmospheric halo for streetlamp heads, harbor beacons, and the player's lantern.
// Billboards toward the camera, intensifies organically in coastal mist/rain via _FogWeatherFactor,
// soft-fades against scene depth, and fades cleanly when the camera approaches closely.
Shader "Orca/Lamp Halo"
{
    Properties
    {
        [HDR] _Color ("Halo Color", Color) = (1.0, 0.64, 0.24, 1.0)
        _Intensity ("Base Intensity", Range(0, 4)) = 0.72
        _Falloff ("Radial Falloff", Range(1, 8)) = 3.2
        _SoftDepth ("Depth Fade (m)", Range(0.1, 4)) = 0.9
        _NearFade ("Camera Near Fade (m)", Range(0.2, 6)) = 1.6
        _WeatherBoost ("Mist & Rain Boost", Range(0, 2)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+5"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        Pass
        {
            Name "LampHalo"
            Blend One One
            Cull Off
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
                float _Falloff;
                float _SoftDepth;
                float _NearFade;
                float _WeatherBoost;
            CBUFFER_END

            float _FogWeatherFactor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                // Billboard quad around the object's world-space origin using camera basis vectors.
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 scale = float3(
                    length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)),
                    length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y)),
                    1.0
                );
                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp = UNITY_MATRIX_V[1].xyz;
                float3 worldPos = centerWS
                    + camRight * (input.positionOS.x * scale.x)
                    + camUp * (input.positionOS.y * scale.y);

                o.positionCS = TransformWorldToHClip(worldPos);
                o.uv = input.uv;
                o.eyeDepth = -TransformWorldToView(worldPos).z;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 1.0) discard;

                float r = sqrt(r2);
                float core = exp(-r2 * 10.0) * 0.55;
                float aura = pow(saturate(1.0 - r), _Falloff);
                float glow = core + aura;

                float depthFade = 1.0;
                if (unity_OrthoParams.w == 0.0)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    depthFade = saturate((sceneEye - input.eyeDepth) / max(_SoftDepth, 0.05));
                }
                float nearFade = smoothstep(0.35, max(_NearFade, 0.45), input.eyeDepth);
                float weatherMult = 1.0 + saturate(_FogWeatherFactor) * _WeatherBoost;

                float3 col = _Color.rgb * (_Intensity * glow * depthFade * nearFade * weatherMult);
                // Fade additive glow cleanly to black in distant fog.
                col = MixFogColor((half3)col, half3(0, 0, 0), input.fogFactor);
                return half4((half3)col, 0.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
