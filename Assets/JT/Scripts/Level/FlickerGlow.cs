using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>灯光闪烁（霓虹招牌、灯笼）。</summary>
    public class FlickerGlow : MonoBehaviour
    {
        public SpriteRenderer[] sprites;
        public float speed = 6f;
        public float amount = 0.15f;
        public float baseAlpha = 1f;
        public bool broken;                  // 偶尔“接触不良”
        float seed;
        void Start() { seed = Random.value * 100f; }
        void Update()
        {
            float n = Mathf.PerlinNoise(Time.time * speed * 0.3f + seed, 0.5f);
            float a = baseAlpha * (1f - amount + amount * n * 2f);
            if (broken && Mathf.PerlinNoise(Time.time * 2.2f + seed, 3.3f) > 0.78f) a *= 0.15f;
            if (sprites == null) return;
            foreach (var s in sprites) { if (s == null) continue; var c = s.color; c.a = a; s.color = c; }
        }
    }
}
