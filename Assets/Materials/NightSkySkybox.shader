Shader "Orca/Night Sky Skybox"
{
    Properties
    {
        [Header(Sky)]
        _ZenithColor ("Zenith Color", Color) = (0.005, 0.008, 0.03, 1)
        _HorizonColor ("Horizon Color", Color) = (0.03, 0.06, 0.13, 1)
        _GroundColor ("Below Horizon Color", Color) = (0.004, 0.006, 0.015, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.5, 8)) = 2.5
        _Rotation ("Rotation", Range(0, 360)) = 0

        [Header(Stars)]
        _StarDensity ("Star Density", Range(20, 400)) = 160
        _StarAmount ("Star Amount", Range(0, 1)) = 0.35
        _StarSize ("Star Size", Range(0.01, 0.3)) = 0.09
        _StarBrightness ("Star Brightness", Range(0, 20)) = 6
        _StarGlow ("Star Glow", Range(0, 1)) = 0.35
        _TwinkleSpeed ("Twinkle Speed", Range(0, 10)) = 2.5
        _TwinkleAmount ("Twinkle Amount", Range(0, 1)) = 0.7

        [Header(Aurora)]
        _AuroraColorA ("Aurora Low Color", Color) = (0.1, 1.0, 0.45, 1)
        _AuroraColorB ("Aurora High Color", Color) = (0.45, 0.2, 1.0, 1)
        _AuroraIntensity ("Aurora Intensity", Range(0, 3)) = 0.6
        _AuroraSpeed ("Aurora Drift Speed", Range(0, 2)) = 0.25
        _AuroraScale ("Aurora Scale", Range(0.1, 4)) = 1
        _AuroraFadePeriod ("Aurora Fade Period (s)", Range(5, 120)) = 28
        _AuroraMinVisibility ("Aurora Min Visibility", Range(0, 1)) = 0.05

        [Header(Moon)]
        _MoonDirection ("Moon Direction (World)", Vector) = (0.424, 0.530, -0.734, 0)
        _MoonColor ("Moon Disc Color", Color) = (0.94, 0.97, 1.0, 1)
        _MoonHaloColor ("Moon Halo Color", Color) = (0.34, 0.48, 0.78, 1)
        _MoonSize ("Moon Angular Radius", Range(0.01, 0.12)) = 0.044
        _MoonBrightness ("Moon Disc Brightness", Range(0, 4)) = 1.9
        _MoonHaloIntensity ("Moon Halo Intensity", Range(0, 2)) = 0.42

        [Header(Clouds and Meteors)]
        _CloudColorDark ("Cloud Shadow Color", Color) = (0.015, 0.025, 0.055, 1)
        _CloudColorLit ("Cloud Moonlit Rim Color", Color) = (0.24, 0.33, 0.52, 1)
        _CloudCoverage ("Base Cloud Coverage", Range(0, 1)) = 0.36
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.2)) = 0.016
        _CloudScale ("Cloud Scale", Range(0.2, 4)) = 0.85
        _MeteorIntensity ("Shooting Star Brightness", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            half4 _ZenithColor, _HorizonColor, _GroundColor;
            float _HorizonSharpness, _Rotation;
            float _StarDensity, _StarAmount, _StarSize, _StarBrightness, _StarGlow, _TwinkleSpeed, _TwinkleAmount;
            half4 _AuroraColorA, _AuroraColorB;
            float _AuroraIntensity, _AuroraSpeed, _AuroraScale, _AuroraFadePeriod, _AuroraMinVisibility;

            float4 _MoonDirection;
            half4 _MoonColor, _MoonHaloColor;
            float _MoonSize, _MoonBrightness, _MoonHaloIntensity;

            half4 _CloudColorDark, _CloudColorLit;
            float _CloudCoverage, _CloudSpeed, _CloudScale, _MeteorIntensity;

            // Optional dynamic atmosphere globals driven by IslandWeather (0 when inactive).
            float4 _SkyMoonDir;
            float _SkyCloudBoost;
            float _SkyMistHalo;
            float _LightningFlash;
            float4 _LightningDir;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            #include "NightSky.hlsl"

            float3 ResolveMoonDir()
            {
                if (dot(_SkyMoonDir.xyz, _SkyMoonDir.xyz) > 0.01)
                    return normalize(_SkyMoonDir.xyz);
                return normalize(_MoonDirection.xyz + float3(0, 0.0001, 0));
            }

            // Haunted full moon with subtle maria craters, soft atmospheric corona, and a
            // maritime 22-degree ice-crystal halo ring that swells when island mist rolls in.
            float3 RenderMoon(float3 dir, float3 moonDir, float horizonMask, out float moonDiscMask)
            {
                float cosAngle = dot(dir, moonDir);
                float angle = acos(clamp(cosAngle, -1.0, 1.0));

                // Soft anti-aliased lunar disc edge.
                float edge = max(fwidth(angle) * 1.4, 0.0012);
                moonDiscMask = 1.0 - smoothstep(_MoonSize - edge, _MoonSize + edge, angle);

                // Build an orthonormal tangent frame on the moon face for subtle maria markings.
                float3 upRef = abs(moonDir.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 moonRight = normalize(cross(upRef, moonDir));
                float3 moonUp = cross(moonDir, moonRight);
                float2 discUV = float2(dot(dir, moonRight), dot(dir, moonUp)) / max(_MoonSize, 1e-4);
                float r2 = dot(discUV, discUV);

                float maria = ns_fbm2(discUV * 2.3 + float2(3.7, 1.9));
                float fineCrater = ns_noise2(discUV * 6.5 + float2(9.1, 4.2));
                float surface = lerp(0.56, 1.05, smoothstep(0.30, 0.72, maria * 0.75 + fineCrater * 0.25));
                float limb = lerp(0.78, 1.0, sqrt(saturate(1.0 - r2 * 0.85)));

                float3 disc = _MoonColor.rgb * _MoonBrightness * surface * limb * moonDiscMask;

                // Inner misty glow + wider atmospheric scattering + subtle 22-degree moon ring.
                float haloBoost = 1.0 + saturate(_SkyMistHalo) * 1.15;
                float tightCorona = pow(saturate(cosAngle), 240.0) * 0.65;
                float wideGlow = pow(saturate(cosAngle), 14.0) * 0.22 * haloBoost;
                float ringDist = abs(angle - 0.34);
                float moonRing = exp(-(ringDist * ringDist) / 0.0014) * (0.045 + saturate(_SkyMistHalo) * 0.09);

                float3 halo = _MoonHaloColor.rgb * _MoonHaloIntensity * (tightCorona + wideGlow + moonRing);
                return (disc + halo) * horizonMask;
            }

            // Two parallax layers of drifting nocturnal sea clouds with moonlit silver linings
            // and distant sheet-lightning internal glow.
            void RenderClouds(float3 dir, float3 moonDir, float t, float horizonMask, out float3 cloudCol, out float cloudAlpha)
            {
                cloudCol = 0;
                cloudAlpha = 0;
                if (dir.y <= 0.015) return;

                float coverage = saturate(_CloudCoverage + _SkyCloudBoost * 0.42);
                if (coverage <= 0.01) return;

                float2 plane = dir.xz / (dir.y + 0.18);
                float2 driftA = float2(t * _CloudSpeed, t * _CloudSpeed * 0.35);
                float2 driftB = float2(-t * _CloudSpeed * 0.45, t * _CloudSpeed * 0.62);

                // Domain-warped maritime cloud wisps.
                float2 uvA = plane * _CloudScale * 0.48 + driftA;
                float warp = ns_fbm2(uvA * 1.15 + float2(4.2, 8.7));
                float nA = ns_fbm2(uvA + (warp - 0.5) * 0.75);
                float nB = ns_fbm2(plane * _CloudScale * 0.95 + driftB + float2(11.3, 2.9));
                float raw = nA * 0.68 + nB * 0.32;

                float lowCut = lerp(0.64, 0.28, coverage);
                float highCut = lowCut + lerp(0.22, 0.34, coverage);
                float density = smoothstep(lowCut, highCut, raw);

                // Fade gently at the horizon so the sky seamlessly meets OceanHorizon / PixelWater.
                float elevationMask = smoothstep(0.02, 0.20, dir.y);
                cloudAlpha = density * elevationMask * lerp(0.72, 0.92, coverage);
                if (cloudAlpha <= 0.001) return;

                // Thin cloud fringes catch bright silver-blue moonlight via forward scattering.
                float moonAlign = saturate(dot(dir, moonDir));
                float forwardScatter = pow(moonAlign, 5.0) * 1.15 + pow(moonAlign, 28.0) * 1.45;
                float silverEdge = smoothstep(0.04, 0.45, density) * (1.0 - smoothstep(0.45, 0.96, density));
                float moonLit = saturate(0.22 + forwardScatter * (0.5 + silverEdge * 1.5));

                cloudCol = lerp(_CloudColorDark.rgb, _CloudColorLit.rgb, moonLit);
                cloudCol += _MoonHaloColor.rgb * forwardScatter * silverEdge * 0.65;

                // Distant sheet lightning illuminates the belly of clouds toward the storm direction.
                if (_LightningFlash > 0.001)
                {
                    float3 boltDir = normalize(_LightningDir.xyz + float3(0, 0.25, 0.0001));
                    float boltProx = pow(saturate(dot(dir, boltDir) * 0.5 + 0.5), 4.5);
                    float internalGlow = (0.35 + 0.65 * (1.0 - density * 0.5)) * boltProx;
                    cloudCol += float3(0.55, 0.72, 1.0) * _LightningFlash * internalGlow * 1.35;
                }

                cloudCol *= horizonMask;
            }

            // Rare, crisp shooting stars gliding across the upper zenith sky.
            float3 RenderShootingStars(float3 dir, float t)
            {
                if (dir.y < 0.18 || _MeteorIntensity <= 0.001) return 0;

                const float slotPeriod = 23.0;
                float slot = floor(t / slotPeriod);
                float localT = frac(t / slotPeriod) * slotPeriod;
                float startDelay = 3.0 + ns_hash12(float2(slot, 1.7)) * 12.0;
                float duration = 0.72;
                float age = (localT - startDelay) / duration;
                if (age < 0.0 || age > 1.0) return 0;

                float3 rnd = ns_hash33(float3(slot, slot * 1.37, 9.2));
                float yaw = rnd.x * 6.2831;
                float pitch = lerp(0.45, 1.05, rnd.y);
                float3 anchor = float3(cos(yaw) * cos(pitch), sin(pitch), sin(yaw) * cos(pitch));

                float3 tangent = normalize(cross(anchor, float3(0, 1, 0)));
                float3 bitangent = normalize(cross(anchor, tangent));
                float travelAngle = (rnd.z - 0.5) * 2.2;
                float3 streakDir = normalize(tangent * cos(travelAngle) + bitangent * sin(travelAngle) - float3(0, 0.35, 0));

                float3 head = normalize(anchor + streakDir * (age * 0.26));
                float3 tail = normalize(anchor + streakDir * (max(0.0, age - 0.22) * 0.26));

                // Closest point on the meteor segment to view direction dir.
                float3 seg = head - tail;
                float segLenSq = max(dot(seg, seg), 1e-6);
                float proj = saturate(dot(dir - tail, seg) / segLenSq);
                float3 closest = normalize(tail + seg * proj);
                float dist = length(dir - closest);

                float width = lerp(0.0005, 0.0022, proj);
                float core = exp(-(dist * dist) / max(width * width, 1e-8));
                float envelope = sin(age * 3.14159);
                float tailFade = pow(proj, 2.2);

                return float3(0.85, 0.93, 1.0) * core * tailFade * envelope * _MeteorIntensity;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 rawDir = normalize(i.direction);
                float3 dir = ns_RotateY(rawDir, _Rotation);
                float t = _Time.y;

                float up = saturate(dir.y);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 1.0 / _HorizonSharpness));
                float below = saturate(-dir.y * 6.0);
                sky = lerp(sky, _GroundColor.rgb, below);

                float horizonMask = smoothstep(0.0, 0.11, rawDir.y);
                float3 moonDir = ResolveMoonDir();

                float moonDiscMask;
                float3 moon = RenderMoon(rawDir, moonDir, horizonMask, moonDiscMask);
                float3 starsAndAurora = NightSkyLights(dir, t);
                float3 meteor = RenderShootingStars(rawDir, t);

                // Stars are occluded behind the lunar disc and softened slightly by the bright halo.
                float3 celestial = starsAndAurora * (1.0 - moonDiscMask) + meteor + moon;

                float3 cloudCol;
                float cloudAlpha;
                RenderClouds(rawDir, moonDir, t, horizonMask, cloudCol, cloudAlpha);

                // Clouds veil stars & aurora behind them, while the bright moon disc shines faintly through thin mist.
                float3 combined = sky + celestial * (1.0 - cloudAlpha * 0.88);
                combined = lerp(combined, cloudCol, cloudAlpha);

                // Subtle sky-wide atmospheric flash during distant sheet lightning (faded toward horizon).
                if (_LightningFlash > 0.001)
                {
                    combined += float3(0.08, 0.12, 0.22) * _LightningFlash * horizonMask;
                }

                return half4(combined, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
