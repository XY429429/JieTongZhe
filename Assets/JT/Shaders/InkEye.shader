Shader "Hidden/JT/InkEye"
{
    // 慧眼的全屏后处理：去色 → 墨/纸/朱砂三色映射 → Sobel 墨线 → 纸张颗粒 → 暗角墨晕
    // 叠加：眨眼遮罩、反噬（色差/灼烧/闪烁）、目眩、低血量心跳、命门反色闪、假黎明染红。
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "InkEye"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Eye, _Backlash, _Dazzle, _Invert, _LowHp, _Dawn, _Sunrise, _Blink, _Sepia;
            float _Fog;
            float _Toe, _Shoulder, _EdgeGain, _Time2;
            float4 _PlayerUV;
            float4 _InkParams;   // x: 纸张颗粒强度  y: 暗角强度  z: 墨线粗细  w: 心跳相位

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            float3 S(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }
            float Lum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
            float LumG(float2 uv) { return sqrt(max(0.0, Lum(S(uv)))); }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float2 texel = 1.0 / _ScreenParams.xy;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 cen = uv - 0.5;
                float dist = length(cen * float2(aspect, 1.0));

                // ── 基础采样（反噬时加色差）──
                float ca = _Backlash * 0.0055 + _Dazzle * 0.0018 + _Invert * 0.004;
                float3 baseCol;
                if (ca > 0.0001)
                {
                    float2 d = normalize(cen + 1e-5) * ca * (0.6 + dist);
                    baseCol = float3(S(uv + d).r, S(uv).g, S(uv - d).b);
                }
                else baseCol = S(uv);

                float3 col = baseCol;

                // ── 目眩：径向微模糊 + 泛白 ──
                if (_Dazzle > 0.01)
                {
                    float3 acc = col;
                    for (int k = 1; k <= 4; k++) acc += S(uv - cen * (0.012 * k * _Dazzle));
                    acc /= 5.0;
                    col = lerp(col, acc, 0.85) + _Dazzle * 0.07 * float3(1.0, 0.96, 0.9);
                    col = lerp(col, Lum(col).xxx, _Dazzle * 0.35);
                }

                // ── 真界：墨 / 纸 / 朱砂 ──
                if (_Eye > 0.001)
                {
                    float th = _InkParams.z;
                    float tl = LumG(uv + texel * float2(-th,  th)), tc = LumG(uv + texel * float2(0,  th)), tr = LumG(uv + texel * float2(th,  th));
                    float ml = LumG(uv + texel * float2(-th,  0)),                                          mr = LumG(uv + texel * float2(th,  0));
                    float bl = LumG(uv + texel * float2(-th, -th)), bc = LumG(uv + texel * float2(0, -th)), br = LumG(uv + texel * float2(th, -th));
                    float gx = -tl - 2.0 * ml - bl + tr + 2.0 * mr + br;
                    float gy = -tl - 2.0 * tc - tr + bl + 2.0 * bc + br;
                    float edge = smoothstep(0.10, 0.42, sqrt(gx * gx + gy * gy) * _EdgeGain);

                    float lg = sqrt(max(0.0, Lum(baseCol)));
                    float tone = smoothstep(_Toe, _Shoulder, lg);
                    tone = lerp(tone, floor(tone * 5.0 + 0.5) / 5.0, 0.22);           // 淡墨分层

                    float2 pp = uv * float2(aspect, 1.0);
                    float fiber = fbm(pp * float2(6.0, 9.0));
                    float3 paper = lerp(float3(0.88, 0.85, 0.76), float3(0.96, 0.945, 0.89), fiber);
                    float3 ink = float3(0.045, 0.045, 0.055);
                    float3 inkCol = lerp(ink, paper, tone);

                    // 墨线：边缘处压暗，带一点枯笔抖动
                    float wob = 0.75 + 0.5 * vnoise(pp * 90.0);
                    inkCol *= 1.0 - edge * 0.88 * wob;

                    // 朱砂：只保留强红色（围巾、命门、隐藏路径）
                    float red = smoothstep(0.30, 0.65, (baseCol.r - max(baseCol.g, baseCol.b)) / max(0.06, baseCol.r + 0.02));
                    float3 cin = float3(0.86, 0.15, 0.07) * (0.55 + 0.95 * lg);
                    inkCol = lerp(inkCol, cin, red);

                    // 纸张颗粒
                    float grain = (hash21(uv * _ScreenParams.xy + _Time2) - 0.5) * _InkParams.x;
                    inkCol += grain;

                    // 角色周身一圈微弱的暖光（“行走的烛火”），反噬时转红并闪烁
                    float2 pd = (uv - _PlayerUV.xy) * float2(aspect, 1.0);
                    float halo = exp(-dot(pd, pd) / 0.045);
                    float flick = 0.85 + 0.15 * sin(_Time2 * 31.0) * _Backlash;
                    float3 haloCol = lerp(float3(1.0, 0.62, 0.30), float3(1.0, 0.18, 0.08), _Backlash);
                    inkCol += haloCol * halo * 0.17 * flick * (1.0 - tone * 0.6);

                    // 墨晕暗角（带噪声边缘，像水墨晕开）
                    float vig = smoothstep(0.52, 1.02, dist + (fbm(pp * 4.0 + 3.7) - 0.5) * 0.22) * _InkParams.y;
                    inkCol = lerp(inkCol, ink * 1.6, saturate(vig));

                    col = lerp(col, inkCol, _Eye);
                }

                // ── 迷雾：柔焦 + 去色提亮 + 漂移的乳白雾气（开慧眼时由 C# 压到 0）──
                if (_Fog > 0.004)
                {
                    float2 fpp = uv * float2(aspect, 1.0);
                    float n1 = fbm(fpp * float2(1.7, 2.6) + float2(_Time2 * 0.045, _Time2 * 0.010));
                    float n2 = fbm(fpp * float2(3.6, 5.2) + float2(_Time2 * 0.075, -_Time2 * 0.018) + 11.7);
                    float wisp = saturate(n1 * 0.85 + n2 * 0.55 - 0.18);
                    float edgeF = smoothstep(0.22, 0.95, dist);
                    float f = saturate(_Fog * (0.50 + 0.50 * wisp + 0.45 * edgeF));

                    // 柔焦：环形九点模糊，雾越浓越朦胧
                    float r = 0.0035 + 0.0095 * f;
                    float3 blur = col * 0.28;
                    blur += (S(uv + float2(r, 0.0)) + S(uv + float2(-r, 0.0)) + S(uv + float2(0.0, r)) + S(uv + float2(0.0, -r))) * 0.12;
                    blur += (S(uv + float2(r, r) * 0.7) + S(uv + float2(-r, r) * 0.7) + S(uv + float2(r, -r) * 0.7) + S(uv + float2(-r, -r) * 0.7)) * 0.06;
                    col = lerp(col, blur, saturate(f * 0.90));

                    // 去色、抬高暗部，再混入雾色（线性空间，雾色约等于 sRGB 0.6/0.64/0.70）；wisp 处更白更浓
                    float lum = Lum(col);
                    col = lerp(col, lum.xxx, f * 0.32);
                    col = col * (1.0 - 0.10 * f) + float3(0.30, 0.34, 0.40) * (0.11 * f);
                    float3 fogCol = float3(0.33, 0.38, 0.45);
                    col = lerp(col, fogCol, saturate(f * (0.20 + 0.30 * wisp)));
                }

                // ── 反噬：边缘灼烧 + 闪烁 ──
                if (_Backlash > 0.01)
                {
                    float burn = smoothstep(0.35, 0.95, dist);
                    float fl = 0.6 + 0.4 * sin(_Time2 * 24.0) * sin(_Time2 * 9.0);
                    float n = fbm(uv * float2(aspect, 1.0) * 7.0 + _Time2 * 0.6);
                    float b = saturate(burn * (0.55 + n) * _Backlash * (0.75 + 0.25 * fl));
                    col = lerp(col, float3(0.78, 0.1, 0.04), b * 0.55);
                    col *= 1.0 - burn * _Backlash * 0.35;
                    // 噪点
                    col += (hash21(uv * _ScreenParams.xy * 0.5 + _Time2 * 3.0) - 0.5) * 0.08 * _Backlash;
                }

                // ── 低血量：随心跳脉动的红色暗角 ──
                if (_LowHp > 0.01)
                {
                    float beat = pow(saturate(sin(_InkParams.w * 6.2831) * 0.5 + 0.5), 3.0);
                    float v = smoothstep(0.30, 0.95, dist) * _LowHp * (0.4 + 0.6 * beat);
                    col = lerp(col, col * float3(1.0, 0.45, 0.4), v);
                    col *= 1.0 - v * 0.3;
                }

                // ── 假黎明 / 回忆暖色 ──
                col = lerp(col, col * float3(1.18, 0.78, 0.72) + float3(0.04, 0.0, 0.0), _Dawn);
                col = lerp(col, Lum(col).xxx * float3(1.12, 0.96, 0.78), _Sepia);

                // ── 真黎明：雾散后的第一缕晨光（去红 → 乘法染金保住剪影 → 贴地细光 + 柔软朝阳）──
                if (_Sunrise > 0.001)
                {
                    float s = _Sunrise;
                    float hy = 0.235;                                       // 地面线所在的屏幕高度
                    float3 graded = lerp(col, Lum(col).xxx, 0.22 * s);
                    float band = exp(-pow((uv.y - hy) * 2.9, 2.0));
                    float spread = exp(-pow((uv.x - 0.5) * aspect * 0.8, 2.0));
                    float glowK = band * (0.35 + 0.65 * spread) * s;
                    graded *= lerp(float3(1.0, 1.0, 1.0), float3(1.40, 1.06, 0.62), glowK);   // 亮部染金，暗部保持深色
                    graded *= float3(1.0 + 0.05 * s, 1.0 + 0.005 * s, 1.0 - 0.10 * s);
                    graded += float3(0.018, 0.010, 0.001) * s;
                    float hLine = exp(-pow((uv.y - hy - 0.006) * 22.0, 2.0));              // 紧贴地平线的一道细亮线
                    graded += float3(1.0, 0.88, 0.66) * hLine * (0.15 + 0.85 * spread) * 0.34 * s;
                    float2 sd = (uv - float2(0.5, hy + 0.04)) * float2(aspect * 0.42, 1.2);
                    float sun = exp(-dot(sd, sd) * 16.0);                                  // 雾后升起的朝阳核心
                    graded += float3(1.0, 0.76, 0.45) * sun * 0.34 * s;
                    graded *= 1.0 - 0.15 * s * smoothstep(0.5, 1.0, uv.y);                 // 顶部略压暗
                    col = graded;
                }

                // ── 命门命中：反色闪 ──
                col = lerp(col, 1.0 - col, _Invert);

                // ── 眨眼遮罩 ──
                if (_Blink > 0.001)
                {
                    float open = 1.1 - _Blink * 1.06;
                    float lid = abs(cen.y) * 2.0;
                    float m = 1.0 - smoothstep(open - 0.10, open, lid + (fbm(uv * 5.0) - 0.5) * 0.05);
                    col *= m;
                }

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
