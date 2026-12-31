using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>旋转的齿轮（视觉旋转；被劈停时停转 0.5 秒）。</summary>
    public class SpinGear : MonoBehaviour
    {
        public float rpm = 40f;
        public Hazard hazard;
        void Update()
        {
            float k = hazard != null && hazard.IsStopped ? 0f : 1f;
            transform.Rotate(0f, 0f, -rpm * 6f * Time.deltaTime * k);
        }
    }
}
