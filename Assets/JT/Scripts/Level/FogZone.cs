using UnityEngine;

namespace JT
{
    /// <summary>
    /// 一段浓雾区：角色位于 [xMin, xMax] 内时雾浓度升到 density，两端 ramp 米内平滑过渡。
    /// 区间内的障碍由 FogHidden 在雾中隐没，只有慧眼能照见。
    /// </summary>
    public class FogZone : MonoBehaviour
    {
        public float xMin, xMax;
        [Range(0.5f, 12f)] public float ramp = 5f;
        [Range(0f, 1f)] public float density = 1f;

        void OnEnable() { FogField.Register(this); }
        void OnDisable() { FogField.Unregister(this); }

        public float DensityAt(float x)
        {
            if (x <= xMin || x >= xMax) return 0f;
            float r = Mathf.Max(0.01f, ramp);
            float a = Mathf.Clamp01((x - xMin) / r);
            float b = Mathf.Clamp01((xMax - x) / r);
            return density * (a * a * (3f - 2f * a)) * (b * b * (3f - 2f * b));
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.8f, 0.95f, 0.35f);
            Gizmos.DrawWireCube(new Vector3((xMin + xMax) * 0.5f, 3f, 0f), new Vector3(Mathf.Max(0.1f, xMax - xMin), 8f, 0.1f));
        }
    }
}
