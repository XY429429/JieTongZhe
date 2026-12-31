using UnityEngine;

namespace JT
{
    /// <summary>
    /// 迷雾中隐没的障碍：处于 FogZone 内（或玩家正身处浓雾时）视觉完全淡出，
    /// 碰撞与伤害仍在；按住慧眼进入真界才会重新现形，松开后再次隐没。
    /// </summary>
    public class FogHidden : MonoBehaviour
    {
        public SpriteRenderer[] sprites;
        Color[] baseCol;
        bool captured;
        float mul = -1f;

        /// <summary>当前视觉可见度 0..1（1 = 完全可见，0 = 完全隐没）。诊断/测试用。</summary>
        public float Visibility => mul < 0f ? 1f : mul;

        void Awake() { Capture(); }

        void Capture()
        {
            if (captured) return;
            if (sprites == null || sprites.Length == 0) sprites = GetComponentsInChildren<SpriteRenderer>(true);
            baseCol = new Color[sprites != null ? sprites.Length : 0];
            for (int i = 0; i < baseCol.Length; i++) baseCol[i] = sprites[i] != null ? sprites[i].color : Color.white;
            captured = true;
        }

        void OnEnable()
        {
            Capture();
            Step(true);   // 首次启用 / 复活重新激活：立刻按当前雾浓度刷新，避免闪一帧或保持旧透明度
        }

        void Update()
        {
            if (!FogField.Any && mul >= 0.999f) return;   // 没有雾区的关卡零开销
            Step(false);
        }

        void Step(bool force)
        {
            float fog = Mathf.Max(FogField.AmountAt(transform.position.x), FogField.Screen);
            float eye = EyeSystem.Level;
            float target = 1f - fog * (1f - eye);
            if (!force && mul >= 0f)
            {
                if (Mathf.Abs(target - mul) < 0.003f) return;
                if (target > 0.9995f && mul > 0.9995f) { mul = 1f; return; }
            }
            mul = target;
            for (int i = 0; i < baseCol.Length; i++)
            {
                var s = sprites[i]; if (s == null) continue;
                var c = baseCol[i]; c.a *= mul; s.color = c;
            }
        }
    }
}
