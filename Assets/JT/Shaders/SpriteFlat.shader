Shader "JT/SpriteFlat"
{
    // 单色剪影：只取贴图 alpha，RGB 由 SpriteRenderer.color 决定（残影、受击闪白、命门高亮用）
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Toggle] _Additive ("Additive", Float) = 0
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

            half4 frag(V v) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv).a * v.col.a;
                return half4(v.col.rgb, a);
            }
            ENDHLSL
        }
    }
}
