// Dynamic HD-2D sprite lighting for Moore Isle's pixel-art characters and props.
// Evaluates URP's realtime moonlight (with world shadows), Forward+ additional lights (streetlamps,
// lit windows, the player's lantern, Orca's spirit glow, the lighthouse beam), procedural 2.5D
// normals derived from the sprite's alpha silhouette and horizontal curvature, crisp silhouette rim
// highlights, weather wetness sheen, distant lightning flashes, and scene distance fog.
Shader "Orca/Lit Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MinAmbient ("Min Ambient Floor", Range(0, 0.6)) = 0.14
        _LightWrap ("Diffuse Light Wrap", Range(0, 1)) = 0.55
        _Exposure ("Light Exposure", Range(0.2, 4)) = 1.15
        _RimStrength ("Silhouette Rim Strength", Range(0, 3)) = 1.05
        _RimWidth ("Rim Pixel Width", Range(0.5, 3)) = 1.25
        _NormalCurvature ("2.5D Cylinder Curvature", Range(0, 1)) = 0.6
        _WetSheen ("Rain Wetness Rim Boost", Range(0, 2)) = 0.85
        _ShadowOffset ("Self-Shadow Bias Towards Light (m)", Range(0, 1.5)) = 0.55
        _SelfGlow ("Subtle Self Emission (Pickups / Spirits)", Range(0, 1.5)) = 0.0
        _SelfGlowColor ("Self Emission Tint", Color) = (0.75, 0.88, 1.0, 1)
        [HideInInspector] _SpriteOcclusion ("External Occlusion", Range(0, 1)) = 1.0
        [HideInInspector] _SpriteExtraLight ("Extra Bounce Light", Color) = (0, 0, 0, 0)
        [HideInInspector] _SpriteExtraDir ("Extra Bounce Direction", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Pass
        {
            Name "LitSpriteForward"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            // Kept outside UnityPerMaterial because SpriteRenderer binds _MainTex per renderer.
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _MinAmbient;
                float _LightWrap;
                float _Exposure;
                float _RimStrength;
                float _RimWidth;
                float _NormalCurvature;
                float _WetSheen;
                float _ShadowOffset;
                float _SelfGlow;
                float4 _SelfGlowColor;
                float _SpriteOcclusion;
                float4 _SpriteExtraLight;
                float4 _SpriteExtraDir;
            CBUFFER_END

            // Global weather & mood signals driven by IslandWeather (default 0 when inactive).
            float _IslandWetness;
            float _LightningFlash;
            float4 _LightningDir;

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
                float3 rightWS : TEXCOORD2;
                float3 upWS : TEXCOORD3;
                float3 forwardWS : TEXCOORD4;
                float2 localHint : TEXCOORD5;
                float fogFactor : TEXCOORD6;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.color = input.color * _Color;
                o.uv = input.uv;

                float3 rightWS = normalize(TransformObjectToWorldDir(float3(1, 0, 0), false));
                float3 upWS = normalize(TransformObjectToWorldDir(float3(0, 1, 0), false));
                float3 forwardWS = normalize(cross(rightWS, upWS));
                float3 toCam = _WorldSpaceCameraPos - pos.positionWS;
                if (dot(forwardWS, toCam) < 0.0)
                {
                    forwardWS = -forwardWS;
                }
                o.rightWS = rightWS;
                o.upWS = upWS;
                o.forwardWS = forwardWS;
                o.localHint = input.positionOS.xy;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float WrappedDiffuse(float3 normalWS, float3 lightDirWS, float wrap)
            {
                return saturate((dot(normalWS, lightDirWS) + wrap) / (1.0 + wrap));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float alpha = tex.a * input.color.a;
                clip(alpha - 0.01);

                float3 albedo = max(tex.rgb * input.color.rgb, 0.0);

                // Query exact sprite texture dimensions directly from the bound texture so
                // neighbor taps always step by crisp pixel-art texels.
                uint texW = 64, texH = 64;
                _MainTex.GetDimensions(texW, texH);
                float2 texel = float2(1.0 / max((float)texW, 1.0), 1.0 / max((float)texH, 1.0));
                float2 stepUV = texel * _RimWidth;

                float aL = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-stepUV.x, 0)).a;
                float aR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2( stepUV.x, 0)).a;
                float aD = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0, -stepUV.y)).a;
                float aU = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0,  stepUV.y)).a;

                float2 edgeGrad = float2(aL - aR, aD - aU);
                float minNeighbor = min(min(aL, aR), min(aD, aU));
                float edgeMask = smoothstep(0.15, 0.85, saturate(tex.a - minNeighbor));
                float topRimMask = smoothstep(0.15, 0.85, saturate(tex.a - aU));

                float horizCurve = clamp(input.localHint.x * 1.8, -1.0, 1.0) * _NormalCurvature;
                float vertCurve = clamp(input.localHint.y * 0.45, -0.35, 0.55) * _NormalCurvature;
                float3 normalWS = normalize(
                    input.forwardWS
                    + input.rightWS * (horizCurve + edgeGrad.x * 0.95)
                    + input.upWS * (0.18 + vertCurve + edgeGrad.y * 0.95)
                );

                // Cold nocturnal ambient floor harmonized with the scene's trilight sky.
                float3 shAmbient = max((float3)SampleSH(normalWS), 0.0);
                float3 nightFloor = float3(0.06, 0.088, 0.155) * (_MinAmbient / 0.14);
                float3 ambient = max(shAmbient * 1.4, nightFloor);
                float3 directLight = 0.0;
                float3 rimLight = 0.0;

                // 1. Main Light (Moonlight) with offset shadow sample to prevent self-shadowing from
                // the player's own ShadowCaster quad while catching real tree/house/pole shadows.
                float3 mainPos = _MainLightPosition.xyz;
                float mainLen = length(mainPos);
                float3 mainDir = mainLen > 1e-4 ? (mainPos / mainLen) : float3(0.3, 0.8, -0.5);
                float3 shadowPosWS = input.positionWS + mainDir * _ShadowOffset + float3(0, 0.12, 0);
                float4 shadowCoord = TransformWorldToShadowCoord(shadowPosWS);
                Light mainLight = GetMainLight(shadowCoord, shadowPosWS, half4(1, 1, 1, 1));
                float mainShadow = lerp(0.24, 1.0, saturate((float)mainLight.shadowAttenuation) * saturate(_SpriteOcclusion));
                float mainNdotL = WrappedDiffuse(normalWS, mainLight.direction, _LightWrap);
                float3 moonEnergy = min(max((float3)mainLight.color * (float)mainLight.distanceAttenuation * mainShadow, 0.0), 8.0);
                directLight += moonEnergy * (0.28 + 0.82 * mainNdotL);

                float moonEdgeAlign = saturate(dot(normalWS, mainLight.direction) * 0.7 + 0.4);
                rimLight += moonEnergy * edgeMask * moonEdgeAlign * _RimStrength * 0.7;

                float wetBoost = saturate(_IslandWetness) * _WetSheen;
                rimLight += moonEnergy * topRimMask * wetBoost * float3(0.75, 0.9, 1.2) * 0.8;

                // 2. Additional Realtime Lights (URP Forward+ cluster loop: streetlamps, lit windows,
                // held player lantern, Orca's spirit glow, lighthouse beam).
                // Use full float3 precision because high-intensity lights (like the lighthouse beam
                // at intensity ~49,000) would overflow 16-bit half and produce Inf/Inf = NaN.
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        float atten = max((float)addLight.distanceAttenuation, 0.0) * lerp(0.32, 1.0, saturate((float)addLight.shadowAttenuation));
                        if (atten > 0.0005)
                        {
                            float3 addCol = min(max((float3)addLight.color * atten, 0.0), 12.0);
                            // Soft-knee per-light compression so strong nearby streetlamps glow warmly without clipping.
                            addCol = addCol / (1.0 + addCol * 0.35);
                            float addNdotL = WrappedDiffuse(normalWS, addLight.direction, _LightWrap);
                            directLight += addCol * (0.24 + 0.88 * addNdotL);

                            float addEdgeAlign = saturate(dot(normalWS, addLight.direction) * 0.85 + 0.25);
                            rimLight += addCol * edgeMask * addEdgeAlign * _RimStrength * (0.85 + wetBoost * 0.35);
                        }
                    LIGHT_LOOP_END
                #endif

                // Extra directional bounce light fed by SpriteLightTint (e.g., carried lantern glow).
                if (_SpriteExtraLight.a > 0.001)
                {
                    float3 extraDir = normalize(_SpriteExtraDir.xyz + float3(0, 0.0001, 0));
                    float extraNdotL = WrappedDiffuse(normalWS, extraDir, 0.6);
                    float3 extraCol = min(max(_SpriteExtraLight.rgb * _SpriteExtraLight.a, 0.0), 6.0);
                    directLight += extraCol * (0.28 + 0.72 * extraNdotL);
                    rimLight += extraCol * edgeMask * saturate(dot(normalWS, extraDir) * 0.8 + 0.3) * _RimStrength * 0.75;
                }

                // Distant sheet lightning momentarily rims silhouettes in pale electric blue-white.
                if (_LightningFlash > 0.001)
                {
                    float3 boltDir = normalize(_LightningDir.xyz + float3(0, 0.2, 0.0001));
                    float boltAlign = saturate(dot(normalWS, boltDir) * 0.65 + 0.45);
                    float3 boltCol = float3(0.68, 0.82, 1.0) * saturate(_LightningFlash);
                    directLight += boltCol * 0.55 * boltAlign;
                    rimLight += boltCol * edgeMask * (0.85 + topRimMask * 0.65);
                }

                // Smooth filmic compression preserves pixel-art contrast and dark blacks while letting
                // warm lamps and moonlight paint rich directional gradients across the sprite.
                float3 rawLight = max(ambient + directLight * _Exposure, 0.0);
                float3 compressedLight = (rawLight * 1.25) / (1.0 + rawLight * 0.65);
                compressedLight = max(compressedLight, nightFloor);

                float3 compressedRim = max(rimLight, 0.0) / (1.0 + max(rimLight, 0.0) * 0.85);
                float3 rimTerm = compressedRim * lerp(float3(0.38, 0.38, 0.38), albedo + float3(0.2, 0.2, 0.2), 0.6) * 0.58;
                float3 selfEmit = albedo * _SelfGlowColor.rgb * _SelfGlow;

                float3 finalColor = albedo * compressedLight + rimTerm + selfEmit;
                finalColor = MixFog((half3)finalColor, input.fogFactor);

                return half4((half3)finalColor, (half)alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Sprites/Default"
}
