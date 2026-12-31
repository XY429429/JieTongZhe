using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>全屏水墨特效的参数（由 ScreenFX 每帧写入，InkEyeFeature 读取）。</summary>
    public static class InkEyeState
    {
        public static float Eye;          // 0..1 慧眼程度
        public static float Backlash;     // 0..1 反噬
        public static float Dazzle;       // 0..1 目眩
        public static float Invert;       // 命门命中瞬间的反色闪
        public static float LowHp;        // 0..1 低血量心跳压迫
        public static float Fog;          // 0..1 雾浓度（边缘雾）
        public static float Dawn;         // 0..1 假黎明染红
        public static float Sunrise;      // 0..1 真黎明（雾散后的金色晨光）
        public static Vector2 PlayerUV = new Vector2(0.3f, 0.35f);
        public static float Blink;        // 0..1 眨眼遮罩（0 全开）
        public static float Sepia;        // 额外的暖色回忆感
    }

    /// <summary>
    /// 屏幕级反馈：受击闪屏、命门反色、淡入淡出，以及把慧眼/反噬/目眩写入水墨后处理。
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class ScreenFX : MonoBehaviour
    {
        static ScreenFX I;
        Canvas canvas;
        Image flashImg, fadeImg;
        float flashT, flashDur; Color flashCol;
        float invertUntil;
        float fadeFrom, fadeTo, fadeT, fadeDur;
        Color fadeCol = Color.black;
        float backSmooth, dazzleSmooth, lowHpSmooth;
        public PlayerController player;

        public static ScreenFX Get()
        {
            if (I == null)
            {
                var go = new GameObject("JT_ScreenFX");
                Object.DontDestroyOnLoad(go);
                I = go.AddComponent<ScreenFX>();
                I.Build();
            }
            return I;
        }

        void Build()
        {
            canvas = new GameObject("overlay").AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            flashImg = MakeImg("flash");
            fadeImg = MakeImg("fade");
            fadeImg.color = new Color(0, 0, 0, 0);
            fadeImg.raycastTarget = false;
        }

        Image MakeImg(string n)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.color = new Color(1, 1, 1, 0);
            return img;
        }

        // ───── 静态接口 ─────
        public static void Flash(Color c, float dur) { var s = Get(); s.flashCol = c; s.flashDur = dur; s.flashT = dur; }
        public static void Invert(float dur) { var s = Get(); s.invertUntil = Time.unscaledTime + dur; }
        public static void FadeTo(float alpha, float dur, Color? c = null) { Get().StartFade(alpha, dur, c); }
        public static float FadeAlpha => I != null ? I.fadeImg.color.a : 0f;

        void StartFade(float to, float dur, Color? c)
        {
            if (c.HasValue) fadeCol = c.Value;
            fadeFrom = fadeImg.color.a; fadeTo = to; fadeT = 0f; fadeDur = Mathf.Max(0.001f, dur);
        }

        public static IEnumerator FadeRoutine(float to, float dur, Color? c = null)
        {
            FadeTo(to, dur, c);
            yield return new WaitForSecondsRealtime(dur);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // 闪屏
            if (flashT > 0f)
            {
                flashT -= dt;
                float k = Mathf.Clamp01(flashT / flashDur);
                var c = flashCol; c.a *= k * k; flashImg.color = c;
            }
            else if (flashImg.color.a > 0f) flashImg.color = new Color(1, 1, 1, 0);

            // 淡入淡出
            if (fadeT < fadeDur)
            {
                fadeT += dt;
                float a = Mathf.Lerp(fadeFrom, fadeTo, Mathf.SmoothStep(0f, 1f, fadeT / fadeDur));
                var c = fadeCol; c.a = a; fadeImg.color = c;
            }

            // ── 写入水墨后处理参数 ──
            var eye = EyeSystem.Current;
            if (player == null) player = LevelManager.I != null ? LevelManager.I.player : eye != null ? eye.player : null;
            float eyeAmt = eye != null ? eye.Amount : 0f;
            float back = eye != null && eye.IsBacklash ? 1f : 0f;
            float warn = eye != null && eye.IsOpen && eye.WarnShown ? 0.45f : 0f;
            backSmooth = Mathf.MoveTowards(backSmooth, Mathf.Max(back, warn), dt * 2.2f);
            float dz = eye != null && eye.state == EyeSystem.EyeState.Dazzle ? Mathf.Clamp01(eye.DazzleLeft / Mathf.Max(0.01f, JTConfig.I.eyeDazzle)) : 0f;
            dazzleSmooth = Mathf.MoveTowards(dazzleSmooth, dz, dt * 3f);
            float low = 0f;
            if (player != null && !player.Dead) low = Mathf.Clamp01((0.3f - player.Hp / player.MaxHp) / 0.3f);
            lowHpSmooth = Mathf.MoveTowards(lowHpSmooth, low, dt * 1.5f);

            InkEyeState.Eye = eyeAmt;
            InkEyeState.Backlash = backSmooth;
            InkEyeState.Dazzle = dazzleSmooth;
            InkEyeState.LowHp = lowHpSmooth;
            InkEyeState.Invert = Time.unscaledTime < invertUntil ? 1f : 0f;
            // 眨眼遮罩：开/合眼的过渡中间短暂闭合 → 在 shader 里用 sin 曲线
            InkEyeState.Blink = eye != null ? Mathf.Sin(Mathf.Clamp01(eyeAmt) * Mathf.PI) : 0f;
            var cam = player != null ? Camera.main : null;
            if (cam != null && player != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(player.transform.position + Vector3.up * 0.9f);
                InkEyeState.PlayerUV = new Vector2(vp.x, vp.y);
            }
        }
    }
}
