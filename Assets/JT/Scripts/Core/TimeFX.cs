using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>时间缩放的唯一出口：慧眼 0.95、顿帧、完美闪避慢动作、暂停。</summary>
    [DefaultExecutionOrder(-900)]
    public class TimeFX : MonoBehaviour
    {
        public static float EyeScale = 1f;
        public static float Speed = 1f;      // 测试加速（-jt-timescale）
        public static bool Paused;
        static float hitUntil, slowUntil, slowScale = 1f;
        static float hitStopTotal;

        public static void HitStop(float seconds)
        {
            if (seconds <= 0f) return;
            float until = Time.unscaledTime + seconds;
            if (until > hitUntil) hitUntil = until;
        }

        public static void SlowMo(float scale, float realSeconds)
        {
            slowScale = scale;
            slowUntil = Time.unscaledTime + realSeconds;
        }

        public static void ResetAll()
        {
            EyeScale = 1f; Paused = false; hitUntil = 0; slowUntil = 0; slowScale = 1f;
            Time.timeScale = 1f;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float ts = EyeScale * Speed;
            if (now < slowUntil) ts *= slowScale;
            if (now < hitUntil) ts = 0f;
            if (Paused) ts = 0f;
            if (!Mathf.Approximately(Time.timeScale, ts)) Time.timeScale = ts;
        }

        void OnDestroy() { Time.timeScale = 1f; }
    }
}
