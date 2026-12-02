// The stranger's extra drawings in the lighthouse's final game (LighthouseMouseTrap,
// MouseTrapSpyglass), from his own sprite, unlit like it:
// - his copy in the spyglass, drawn over everything (_ZTest Always), so nothing between him and
//   the spyglass hides him there;
// - his outline in the main view: the sprite in one flat colour (_Solid, alpha > 0), a little bigger
//   and just behind him, so his dark suit stands out against the dark island.
Shader "Orca/Villain Figure"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Alpha ("Alpha", Range(0, 1)) = 1
        [HDR] _Solid ("Flat Colour (alpha 0: the sprite's own)", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half _Alpha;
                half4 _Solid;
                float _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                if (_Solid.a > 0.0h) c = half4(_Solid.rgb, c.a * _Solid.a);
                c.a *= _Alpha;
                clip(c.a - 0.02h);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
