Shader "JT/UIInkWipe"
{
    // 过场动画用 UI 墨染材质：
    //   _Mode = 0：新插画按噪声「墨染显影」——从画面中部化开，前沿带一圈墨色湿边（_Progress 0→1）
    //   _Mode = 1：墨幕溶解——整块颜色被噪声咬开、露出下方插画（_Progress 0→1）
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Progress ("Progress", Range(0,1)) = 1
        _Mode ("Mode (0 reveal art / 1 dissolve curtain)", Float) = 0
        _Soft ("Feather", Range(0.01,1)) = 0.22
        _InkColor ("Ink Edge Color", Color) = (0.035,0.04,0.055,1)
        _InkWidth ("Ink Edge Width", Range(0,0.5)) = 0.13
        _Scale ("Noise Scale", Float) = 5.2
        _Seed ("Seed", Float) = 0
        _Bias ("Center Bias", Range(0,1)) = 0.38

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Progress, _Mode, _Soft, _InkWidth, _Scale, _Seed, _Bias;
            fixed4 _InkColor;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.3, 9.1);
                    a *= 0.5;
                }
                return v / 0.9375;
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = (tex2D(_MainTex, i.texcoord) + _TextureSampleAdd) * i.color;
                float2 p = i.texcoord;
                float2 q = float2(p.x * 1.55, p.y) * _Scale + float2(_Seed * 3.7, _Seed * 1.9);
                float n = fbm(q) * 0.80 + fbm(q * 2.63 + 7.3) * 0.20;
                // 中心偏置：画面中部先显影，向四周扩散
                float2 d = (p - 0.5) * float2(1.2, 1.0);
                float bias = _Bias * (1.0 - saturate(length(d) * 1.45));
                float field = saturate(n * (1.0 - _Bias * 0.35) + bias);
                float ext = _Soft + _InkWidth;
                float thr = _Progress * (1.0 + 2.0 * ext) - ext;
                float show = 1.0 - smoothstep(thr - _Soft, thr + _Soft, field);
                float active = smoothstep(0.0, 0.06, _Progress) * (1.0 - smoothstep(0.94, 1.0, _Progress));

                fixed4 o;
                if (_Mode > 0.5)
                {
                    // 墨幕溶解：保留未显影区域，边缘染深
                    float braw = saturate(((thr + _Soft + _InkWidth) - field) / max(_InkWidth, 0.001));
                    float b2 = braw * braw * (3.0 - 2.0 * braw);
                    float rim = (1.0 - show) * b2 * active;
                    o.rgb = lerp(c.rgb, _InkColor.rgb, rim * 0.85);
                    o.a = (1.0 - show) * c.a;
                }
                else
                {
                    // 显影 + 墨色湿边（在尚未显影的一侧）
                    float braw = saturate(((thr + _Soft + _InkWidth) - field) / max(_InkWidth, 0.001));
                    float band = braw * (1.0 - show);
                    float ink = band * active;
                    float cover = saturate(show + ink);
                    float3 col = lerp(_InkColor.rgb, c.rgb, show / max(cover, 0.0001));
                    o.rgb = col;
                    o.a = cover * c.a;
                }

                #ifdef UNITY_UI_CLIP_RECT
                o.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(o.a - 0.001);
                #endif
                return o;
            }
        ENDCG
        }
    }
}
