using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>摆锤：正弦摆动，碰撞体跟着摆锤走。</summary>
    public class Pendulum : MonoBehaviour
    {
        public float amplitude = 48f;       // 度
        public float period = 2.6f;
        public float phase;
        public Transform arm;               // 以顶端为轴旋转
        public float length = 5f;
        public Hazard hazard;
        public Transform bob;
        float t0;
        void Start() { t0 = Random.value * 0f; }
        void Update()
        {
            float t = Time.time + phase;
            float ang = amplitude * Mathf.Sin(t * Mathf.PI * 2f / period);
            if (arm != null) arm.localRotation = Quaternion.Euler(0f, 0f, ang);
        }
        public float AngleAt(float time) { return amplitude * Mathf.Sin((time + phase) * Mathf.PI * 2f / period); }
    }
}
