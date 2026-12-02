// The round lens of the final game's spyglass (MouseTrapSpyglass), drawn in OnGUI with
// Graphics.DrawTexture: the spyglass camera's picture cut to a circle, darkening towards its rim.
// The GUI's vertex colour tints it (0.5 is neutral, as for the GUI's own textures).
Shader "Hidden/Orca/Spyglass Lens"
{
    Properties
    {
        _MainTex ("View", 2D) = "black" {}
        _Vignette ("Vignette", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half _Vignette;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = length(i.uv * 2.0 - 1.0);
                clip(1.0 - r);
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb *= 1.0 - _Vignette * smoothstep(0.6, 1.0, r);
                c.a = 1.0;
                return c * i.color * 2.0;
            }
            ENDCG
        }
    }
    FallBack Off
}
