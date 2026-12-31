Shader "JT/SpriteDissolve"
{
    // 解体用精灵着色器：与 Sprites/Default 相同的基础行为（sprite 贴图 + 顶点色/材质 Tint），
    // 额外支持噪声阈值溶解 _Dissolve(0→1) 与切口处的余烬发光边（Boss 解体演出用）。
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Dissolve ("Dissolve", Range(0,1)) = 0
        _EdgeColor ("Edge Color", Color) = (1, 0.55, 0.25, 1)
        _EdgeWidth ("Edge Width", Range(0.01, 0.4)) = 0.14
        _NoiseScale ("Noise Scale", Float) = 5
        _Seed ("Seed", Vector) = (0,0,0,0)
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
            float _Dissolve;
            float _EdgeWidth;
            float _NoiseScale;
            half4 _EdgeColor;
            float4 _Seed;

            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };

            float h21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }
            float vn(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = h21(i), b = h21(i + float2(1, 0)), c = h21(i + float2(0, 1)), d = h21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.55;
                for (int k = 0; k < 4; k++) { v += a * vn(p); p = p * 2.07 + 13.1; a *= 0.5; }
                return v;
            }

            V vert(A a)
            {
                V v;
                v.pos = TransformObjectToHClip(a.pos.xyz);
                v.col = a.col * _Color;
                v.uv = TRANSFORM_TEX(a.uv, _MainTex);
                return v;
            }

            half4 frag(V v) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv) * v.col;
                if (_Dissolve > 0.0001)
                {
                    float2 p = v.uv * _NoiseScale + _Seed.xy;
                    float n = fbm(p);                                   // ~0..1
                    float cut = _Dissolve * 1.26 - 0.13;                // -0.13 .. 1.13
                    float m = smoothstep(cut - 0.03, cut + 0.03, n);    // 切口以下烧掉
                    float inner = smoothstep(cut, cut + _EdgeWidth * 0.4, n);
                    float outer = smoothstep(cut + _EdgeWidth * 0.4, cut + _EdgeWidth, n);
                    float band = inner * (1.0 - outer);                 // 紧贴切口的余烬带
                    half3 ember = _EdgeColor.rgb * (0.9 + 1.0 * _Dissolve);
                    t.rgb = lerp(t.rgb, ember, saturate(band * 1.35));
                    t.a *= m;
                }
                return t;
            }
            ENDHLSL
        }
    }
}
