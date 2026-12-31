using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    // ═════════════════════════════════════════════════════════════
    //  通用：慧眼显形（隐藏路径、朱砂标记、命门提示…）
    // ═════════════════════════════════════════════════════════════
    /// <summary>订阅慧眼状态的世界对象：根据开眼程度改变显隐/碰撞。</summary>
    public class EyeRevealable : MonoBehaviour, IEyeListener
    {
        public SpriteRenderer[] sprites;
        public Collider2D[] colliders;           // 仅在“开眼”时存在的碰撞体（隐藏平台）
        [Range(0f, 1f)] public float ghostAlpha = 0.10f;   // 不开眼时的残影强度
        public float colliderThreshold = 0.6f;
        public float graceTime = 0.18f;          // 关眼后碰撞体多留一会儿，避免误伤
        public bool hideWhenOpen;                // 反向：开眼时消失（雾墙）
        public Color openTint = new Color(1f, 0.3f, 0.2f, 1f);
        float graceUntil;
        bool collidersOn;
        float baseA = 1f;
        public System.Action<float> OnAmount;
        public bool Revealed { get; private set; }

        void OnEnable() { EyeSystem.Register(this); Apply(EyeSystem.Level, EyeSystem.Open); }
        void OnDisable() { EyeSystem.Unregister(this); }

        public void OnEyeAmount(float a, bool open) { Apply(a, open); }

        void Apply(float a, bool open)
        {
            float vis = hideWhenOpen ? Mathf.Lerp(1f, ghostAlpha, a) : Mathf.Lerp(ghostAlpha, 1f, a);
            if (sprites != null)
                for (int i = 0; i < sprites.Length; i++)
                {
                    var s = sprites[i]; if (s == null) continue;
                    var c = s.color; c.a = vis * baseA; s.color = c;
                }
            bool want = hideWhenOpen ? a < 0.4f : a >= colliderThreshold;
            if (want) { graceUntil = Time.time + graceTime; }
            bool on = want || Time.time < graceUntil;
            if (on != collidersOn || colliders != null)
            {
                collidersOn = on;
                if (colliders != null) for (int i = 0; i < colliders.Length; i++) if (colliders[i] != null) colliders[i].enabled = on;
            }
            Revealed = a >= colliderThreshold;
            OnAmount?.Invoke(a);
        }
    }
}
