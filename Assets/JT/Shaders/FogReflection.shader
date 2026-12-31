Shader "JT/FogReflection"
{
    // 雾墙的"模拟倒影"：与 Sprites/Default 相同的基础行为（贴图 + 顶点色/材质 Tint），
    // 但把精灵当作水面倒影来画（精灵本身被缩放了负 Y，v=0 在贴地镜面线、v=1 在倒影最深处）：
    //   · 用雾墙贴图的 alpha 形状当倒影轮廓，颜色换成水面的浅青白雾色（深色墨雾压在深色地面上看不出来）
    //   · 横向水波扰动：越深摆幅越大，并随深度一段段扭开
    //   · 多重采样模糊：横向随深度变宽，纵向轻微拖影
    //   · 越深越淡 + 缓慢明暗条纹；贴地镜面线处一道细亮水线
    // 显隐（开慧眼淡出）由 FogWallReflection 通过 SpriteRenderer.color 的 alpha 控制。
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Ripple ("Ripple (amp, freq, speed, yAmt)", Vector) = (0.030, 22, 1.6, 1)
        _Blur ("Blur (x, y)", Vector) = (0.012, 0.008, 0, 0)
        _Fade ("Fade (power, inWidth)", Vector) = (0.95, 0.06, 0, 0)
        _MistColor ("Mist Color", Color) = (0.57, 0.65, 0.78, 1)
        _Mist ("Mistness", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            half4 _Color;
            float4 _Ripple;
            float4 _Blur;
            float4 _Fade;
            half4 _MistColor;
            float _Mist;

            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };

            V vert(A a)
            {
                V v;
                v.pos = TransformObjectToHClip(a.pos.xyz);
                v.col = a.col * _Color;
                v.uv = TRANSFORM_TEX(a.uv, _MainTex);
                return v;
            }

            half4 S(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv); }

            half4 frag(V v) : SV_Target
            {
                float2 uv = v.uv;
                float d = saturate(uv.y);                      // 0 = 贴地镜面线，1 = 倒影最深处
                float t = _Time.y * _Ripple.z;

                // 横向水波：三组不同频率的波叠加，越深摆幅越大
                float w1 = sin(d * _Ripple.y + t * 1.7 + uv.x * 2.6);
                float w2 = sin(d * _Ripple.y * 2.3 - t * 2.6 + uv.x * 5.1 + 1.3);
                float w3 = sin(d * _Ripple.y * 0.45 + t * 0.9 + 0.7);
                float wave = w1 * 0.50 + w2 * 0.22 + w3 * 0.28;
                float dx = wave * _Ripple.x * (0.08 + d * 1.25);
                float dy = sin(d * _Ripple.y * 1.4 + t * 2.1 + uv.x * 4.0) * 0.010 * d * _Ripple.w;

                float2 c = float2(uv.x + dx, uv.y + dy);

                // 多重采样柔化：横向模糊随深度变宽，纵向拖出一点水痕
                float rad = _Blur.x * (0.30 + d * 1.2);
                float2 by = float2(0.0, _Blur.y);
                half4 acc = S(c) * 0.28;
                acc += (S(c + float2(rad, 0.0)) + S(c - float2(rad, 0.0))) * 0.14;
                acc += (S(c + float2(rad * 2.2, 0.0)) + S(c - float2(rad * 2.2, 0.0))) * 0.06;
                acc += (S(c + by) + S(c - by)) * 0.09;
                acc += (S(c + by * 2.4) + S(c - by * 2.4)) * 0.07;

                // 越深越淡；贴地镜面线处快速淡入避免硬边
                float fade = smoothstep(0.0, _Fade.y, d) * pow(saturate(1.0 - d), _Fade.x);
                // 水波明暗条纹：让倒影看起来在轻轻晃动
                float shimmer = 0.80 + 0.20 * sin(d * 52.0 - t * 3.0 + wave * 2.2);
                // 贴着镜面线的一道细亮水线（湿地面反光）
                float wetLine = exp(-d * 46.0) * 0.30;

                half4 col;
                col.rgb = lerp(acc.rgb, _MistColor.rgb, _Mist) * v.col.rgb;
                col.a = saturate((acc.a + wetLine) * v.col.a * fade * shimmer);
                return col;
            }
            ENDHLSL
        }
    }
}
