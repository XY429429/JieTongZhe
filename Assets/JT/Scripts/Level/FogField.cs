using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 迷雾浓度查询：关卡里放置的若干 FogZone 区间叠加取最大。
    /// FogDirector 每帧把玩家所在处的原始雾浓度写入 Screen（未扣慧眼）。
    /// </summary>
    public static class FogField
    {
        static readonly List<FogZone> zones = new List<FogZone>();

        /// <summary>玩家所在处的原始雾浓度 0..1（不含慧眼削减）。</summary>
        public static float Screen;

        public static bool Any => zones.Count > 0;

        public static void Register(FogZone z) { if (z != null && !zones.Contains(z)) zones.Add(z); }
        public static void Unregister(FogZone z) { zones.Remove(z); }

        public static float AmountAt(float x)
        {
            float m = 0f;
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                var z = zones[i];
                if (z == null) { zones.RemoveAt(i); continue; }
                float d = z.DensityAt(x);
                if (d > m) m = d;
            }
            return m;
        }
    }
}
