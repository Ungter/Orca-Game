// Depth-faded low-lying nocturnal ground mist that drifts across Moore Isle's hollows, graveyard,
// woods, and rocky shore without hard terrain seams, gently catching streetlamp and lantern light.
Shader "Orca/Ground Mist"
{
    Properties
    {
        _Color ("Mist Color", Color) = (0.16, 0.24, 0.40, 0.26)
        _SoftDepth ("Depth Fade Distance (m)", Range(0.2, 8)) = 2.4
        _NearFade ("Camera Near Fade (m)", Range(0.5, 10)) = 3.2
        _LampScatter ("Warm Lamp Scatter", Range(0, 3)) = 0.95
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent-20"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        Pass
        {
            Name "GroundMist"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _SoftDepth;
                float _NearFade;
                float _LampScatter;
            CBUFFER_END

            float _LightningFlash;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float MistHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float MistNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(MistHash(i), MistHash(i + float2(1, 0)), u.x),
                    lerp(MistHash(i + float2(0, 1)), MistHash(i + float2(1, 1)), u.x),
                    u.y
                );
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.eyeDepth = -pos.positionVS.z;
                o.color = input.color * _Color;
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2.0 - 1.0;
                float radial = saturate(1.0 - dot(centered, centered));
                if (radial <= 0.001) discard;

                // Gently swirling cloudlet texture inside the soft billboard quad.
                float t = _Time.y * 0.12;
                float n1 = MistNoise(input.uv * 3.2 + float2(t, -t * 0.6));
                float n2 = MistNoise(input.uv * 6.4 - float2(t * 0.7, t * 0.9) + float2(4.1, 2.7));
                float wisp = lerp(0.55, 1.0, n1 * 0.65 + n2 * 0.35);
                float shape = radial * radial * wisp;

                // Soft scene-depth intersection fade so mist hugs hillsides & walls seamlessly.
                float depthFade = 1.0;
                if (unity_OrthoParams.w == 0.0)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    depthFade = saturate((sceneEye - input.eyeDepth) / max(_SoftDepth, 0.05));
                }
                float nearFade = smoothstep(0.6, max(_NearFade, 0.7), input.eyeDepth);

                float alpha = input.color.a * shape * depthFade * nearFade;
                if (alpha < 0.003) discard;

                float3 col = input.color.rgb;

                // Catch warm glow from nearby streetlamps & lanterns, plus electric sheet lightning.
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    uint count = GetAdditionalLightsCount();
                    float3 scatter = 0;
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        float atten = max((float)l.distanceAttenuation, 0.0);
                        if (atten > 0.001)
                        {
                            float3 c = min(max((float3)l.color * atten, 0.0), 8.0);
                            scatter += c / (1.0 + c * 0.6);
                        }
                    LIGHT_LOOP_END
                    col += scatter * _LampScatter * 0.28;
                #endif

                if (_LightningFlash > 0.001)
                {
                    col += float3(0.32, 0.44, 0.65) * saturate(_LightningFlash);
                }

                col = MixFog((half3)col, input.fogFactor);
                return half4((half3)col, (half)alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
