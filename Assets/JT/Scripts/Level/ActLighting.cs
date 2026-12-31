using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JT
{

    /// <summary>表界/真界的灯光与后处理混合：开眼时灯光熄灭、Volume 权重下降，让水墨层接管。</summary>
    public class ActLighting : MonoBehaviour, IEyeListener
    {
        public Light2D globalLight;
        public Light2D[] neonLights;
        public Volume volume;
        public float globalNormal = 0.72f, globalEye = 1f;
        public Color normalTint = new Color(0.62f, 0.72f, 0.9f, 1f);
        public Color eyeTint = Color.white;
        public float volumeEyeWeight = 0.3f;
        float[] baseIntensity;
        float lastAmount, lastMultiplier;
        public float extraGlobalMul = 1f;

        void OnEnable()
        {
            lastAmount = float.NaN;
            EyeSystem.Register(this);
            if (neonLights != null) { baseIntensity = new float[neonLights.Length]; for (int i = 0; i < neonLights.Length; i++) if (neonLights[i] != null) baseIntensity[i] = neonLights[i].intensity; }
        }
        void OnDisable() { EyeSystem.Unregister(this); }

        public void OnEyeAmount(float a, bool open)
        {
            if (a == lastAmount && extraGlobalMul == lastMultiplier) return;
            lastAmount = a;
            lastMultiplier = extraGlobalMul;
            if (globalLight != null)
            {
                globalLight.intensity = Mathf.Lerp(globalNormal, globalEye, a) * extraGlobalMul;
                globalLight.color = Color.Lerp(normalTint, eyeTint, a);
            }
            if (neonLights != null)
                for (int i = 0; i < neonLights.Length; i++)
                    if (neonLights[i] != null) neonLights[i].intensity = baseIntensity[i] * (1f - 0.92f * a);
            if (volume != null) volume.weight = Mathf.Lerp(1f, volumeEyeWeight, a);
        }
    }
}
