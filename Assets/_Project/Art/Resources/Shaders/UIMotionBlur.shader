//Directional blur for UI snapshots: the screen streaking out and panels streaking in.
//_Blur.xy is the smear in UV units. Textures are treated as premultiplied (what uGUI and TMP leave in a render texture).
//_Opaque forces alpha to 1 for screen captures, whose alpha channel means nothing
Shader "JLPTQuest/UI Motion Blur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Blur ("Blur (uv)", Vector) = (0,0,0,0)
        _Opaque ("Opaque", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _Blur;
            float _Opaque;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                const int taps = 14;
                float4 sum = 0;
                float weights = 0;
                for (int k = 0; k < taps; k++)
                {
                    float t = k / (float)(taps - 1) - 0.5;
                    float w = 1.0 - abs(t) * 1.2;
                    float4 c = tex2D(_MainTex, i.uv + _Blur.xy * t);
                    c.a = lerp(c.a, 1.0, _Opaque);
                    sum += c * w;
                    weights += w;
                }
                sum /= weights;
                sum.rgb *= i.color.rgb;
                return sum * i.color.a;
            }
            ENDCG
        }
    }
}
