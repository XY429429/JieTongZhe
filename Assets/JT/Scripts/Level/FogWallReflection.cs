using UnityEngine;

namespace JT
{
    /// <summary>
    /// 雾墙的"模拟倒影"：在雾墙正下方镜像一块竖向翻转的雾墙精灵（材质 JT/FogReflection：
    /// 水波扰动 + 横向模糊 + 越深越淡），就像倒映在地面的积水里。
    /// 倒影只在未开慧眼（普通视界）时可见——那是雾制造的假象；开眼进入真界后随之淡出，关眼后重新浮回。
    /// </summary>
    public class FogWallReflection : MonoBehaviour, IEyeListener
    {
        public SpriteRenderer refl;
        public Color tint = new Color(0.86f, 0.93f, 1f, 0.80f);
        float vis = 1f;

        /// <summary>当前倒影可见度 0..1（诊断/测试用）。</summary>
        public float Visibility => vis;

        void OnEnable() { EyeSystem.Register(this); Apply(EyeSystem.Level); }
        void OnDisable() { EyeSystem.Unregister(this); }

        public void OnEyeAmount(float a, bool open) { Apply(a); }

        void Apply(float eye)
        {
            float k = Mathf.Clamp01(1f - eye * 1.1f);
            vis = k * k * (3f - 2f * k);           // 平滑曲线：开眼时倒影迅速消散，关眼后缓缓浮回
            if (refl == null) return;
            var c = tint; c.a *= vis; refl.color = c;
            bool on = vis > 0.004f;
            if (refl.enabled != on) refl.enabled = on;
        }
    }
}
