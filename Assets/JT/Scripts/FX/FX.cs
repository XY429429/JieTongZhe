using System.Collections.Generic;
using UnityEngine;

namespace JT
{


    /// <summary>程序化生成的备用贴图（保证没有美术资源时也有像样的效果）。</summary>
    public static class FXTex
    {
        static Sprite Make(int w, int h, System.Func<float, float, float> alphaFn, float ppu = 100f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float a = Mathf.Clamp01(alphaFn(u, v));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }

        // 双层断墨环。极坐标刻度呼应钟楼，生成一次即可复用。
        public static Sprite Eclipse()
        {
            return Make(384,384,(x,y) =>
            {
                float r = Mathf.Sqrt(x*x+y*y);
                if (r < .42f || r > .98f) return 0;
                float a = Mathf.Atan2(y,x);
                float drag = .012f*Mathf.Sin(11*a)+.007f*Mathf.Sin(31*a);
                float tooth = Mathf.Abs(Mathf.Sin(24*a));
                float ink = Mathf.Clamp01(1-Mathf.Abs(r-.81f-drag)/(.052f+.034f*Mathf.Sin(3*a)));
                float dry = Mathf.PerlinNoise(x*32+40,y*32+40);
                ink *= Mathf.Clamp01(dry*3-0.65f+.32f*Mathf.Sin(310*r+9*a));
                float thread = Mathf.Clamp01(1-Mathf.Abs(r-.916f)/.009f);
                float tick = r>.665f && r<.749f && tooth<.14f ? .84f : 0;
                float jewel = Mathf.Abs(Mathf.Sin(6*a))*.24f + Mathf.Abs(r-.595f);
                return Mathf.Max(ink+thread*.85f,tick+Mathf.Clamp01((.072f-jewel)*110));
            },384);
        }

        public static Sprite Soft()
        {
            return Make(64, 64, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(1f - Mathf.Clamp01(d), 1.6f); }, 64f);
        }
        public static Sprite Ring()
        {
            return Make(128, 128, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); float k = 1f - Mathf.Abs(d - 0.82f) / 0.16f; return Mathf.Clamp01(k) * (1f - Mathf.SmoothStep(0.9f, 1f, d)); }, 128f);
        }
        public static Sprite Square()
        {
            return Make(8, 8, (u, v) => 1f, 8f);
        }
        public static Sprite Flash()
        {
            return Make(128, 128, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); float core = Mathf.Pow(1f - Mathf.Clamp01(d), 3f); float cross = Mathf.Clamp01(1f - Mathf.Abs(u) * 9f) * Mathf.Clamp01(1f - Mathf.Abs(v)) + Mathf.Clamp01(1f - Mathf.Abs(v) * 9f) * Mathf.Clamp01(1f - Mathf.Abs(u)); return Mathf.Clamp01(core + cross * 0.6f); }, 128f);
        }
        /// <summary>月牙刀光：外缘锐利、内缘羽化、两端收尖。</summary>
        public static Sprite Crescent()
        {
            return Make(256, 128, (u, v) =>
            {
                // u∈[-1,1] 横向, v∈[-1,1] 纵向；圆心在 (−0.15, −0.9)，取上半圆弧
                float cx = 0f, cy = -1.25f;
                float dx = u - cx, dy = v - cy;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);                    // 约 0.4π..0.6π 为弧顶
                float outer = 2.05f, inner = 1.62f;
                if (r > outer || r < inner - 0.5f) return 0f;
                float band = Mathf.InverseLerp(inner - 0.5f, outer - 0.05f, r);
                band = Mathf.Pow(band, 2.2f);
                float edge = 1f - Mathf.SmoothStep(outer - 0.06f, outer, r);
                float taper = Mathf.Clamp01(1f - Mathf.Abs(u) * 0.98f);
                taper = Mathf.Pow(taper, 0.7f);
                return band * edge * taper * 1.15f;
            }, 100f);
        }
        public static Sprite Blob()
        {
            return Make(64, 64, (u, v) =>
            {
                float d = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                float wob = 0.78f + 0.12f * Mathf.Sin(a * 3f + 1.3f) + 0.08f * Mathf.Sin(a * 7f + 0.4f);
                return 1f - Mathf.SmoothStep(wob - 0.1f, wob, d);
            }, 64f);
        }
        public static Sprite Streak()
        {
            return Make(64, 16, (u, v) => (1f - Mathf.Abs(v)) * (1f - Mathf.Abs(u)), 64f);
        }
    }

    /// <summary>静态门面。</summary>
    public static class FX
    {
        public static void Dust(Vector2 pos, float scale = 1f, bool up = false) { FXManager.Get().Dust(pos, scale, up); }
        public static void RunDust(Vector2 pos, float dirBack) { FXManager.Get().RunDust(pos, dirBack); }
        public static void InkSplash(Vector2 pos, Vector2 dir, float scale = 1f) { FXManager.Get().InkSplash(pos, dir, scale); }
        public static void Sparks(Vector2 pos, bool trueBlade, float scale = 1f) { FXManager.Get().Sparks(pos, trueBlade, scale); }
        public static void TrueHit(Vector2 pos, float scale = 1f) { FXManager.Get().TrueHit(pos, scale); }
        public static void Debris(Vector2 pos, Color c, int count = 10, float power = 1f) { FXManager.Get().Debris(pos, c, count, power); }
        public static void Ripple(Vector2 pos, Color c, float size = 2f) { FXManager.Get().Ripple(pos, c, size); }
        public static void Slash(Vector2 center, int facing, int combo, bool trueBlade) { FXManager.Get().Slash(center, facing, combo, trueBlade); }
        public static void Glow(Vector2 pos, Color c, float size, float life) { FXManager.Get().Glow(pos, c, size, life); }
        public static void Mote(Vector2 pos, Vector2 vel, Color c, float size, float life) { FXManager.Get().Mote(pos, vel, c, size, life); }
    }
}
