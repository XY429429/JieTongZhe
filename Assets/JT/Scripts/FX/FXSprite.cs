using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>简单的精灵特效：缩放/淡出/旋转，由 FXManager 池化管理。</summary>
    public class FXSprite : MonoBehaviour
    {
        public SpriteRenderer sr;
        public float life, t, startScale, endScale, spin;
        public Color color;
        public Vector2 scaleXY = Vector2.one;
        public AnimationCurve alphaCurve;
        public System.Action<FXSprite> onDone;
        public bool unscaled;

        void Update()
        {
            float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / life);
            float s = Mathf.Lerp(startScale, endScale, 1f - (1f - k) * (1f - k));
            transform.localScale = new Vector3(s * scaleXY.x, s * scaleXY.y, 1f);
            if (spin != 0f) transform.Rotate(0f, 0f, spin * dt);
            float a = alphaCurve != null ? alphaCurve.Evaluate(k) : 1f - k;
            var c = color; c.a *= a; sr.color = c;
            if (k >= 1f) { gameObject.SetActive(false); onDone?.Invoke(this); }
        }
    }
}
