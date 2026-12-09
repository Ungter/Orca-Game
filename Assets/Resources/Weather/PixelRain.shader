// Crisp pixel-art rain streaks and ground splashes that gleam silver in moonlight and
// catch warm golden-amber light inside streetlamp pools, lit windows, and the player's lantern.
Shader "Orca/Pixel Rain"
{
    Properties
    {
        _MainTex ("Sprite Sheet", 2D) = "white" {}
        _Color ("Base Rain Color", Color) = (0.62, 0.78, 0.98, 0.65)
        _LightBoost ("Lamp & Lantern Gleam", Range(0, 4)) = 1.85
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+10"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        Pass
        {
            Name "PixelRain"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _LightBoost;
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
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.color = input.color * _Color;
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float alpha = tex.a * input.color.a;
                if (alpha < 0.01) discard;

                // Subtle silver-blue moonlight base.
                float3 lightAccum = float3(0.38, 0.48, 0.68);
                if (_LightningFlash > 0.001)
                {
                    lightAccum += float3(0.85, 0.94, 1.15) * saturate(_LightningFlash);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        float atten = max((float)l.distanceAttenuation, 0.0);
                        if (atten > 0.001)
                        {
                            float3 contrib = min(max((float3)l.color * atten, 0.0), 10.0);
                            contrib = contrib / (1.0 + contrib * 0.45);
                            lightAccum += contrib * _LightBoost;
                        }
                    LIGHT_LOOP_END
                #endif

                float3 col = tex.rgb * input.color.rgb * lightAccum;
                // Softly lift alpha when rain enters a bright lamp pool so drops glisten vividly.
                float gleam = saturate(dot(lightAccum, float3(0.25, 0.45, 0.3)) - 0.5);
                alpha = saturate(alpha * (1.0 + gleam * 0.55));

                col = MixFog((half3)col, input.fogFactor);
                return half4((half3)col, (half)alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
