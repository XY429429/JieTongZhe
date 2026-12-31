using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>特效资源库：材质与可选的贴图覆盖（未设置的贴图会在运行时程序化生成）。</summary>
    public class FXLibrary : ScriptableObject
    {
        public Material matAlpha;      // 普通半透明（墨、尘）
        public Material matAdd;        // 加色（火花、朱砂光）
        public Material matDissolve;   // 噪声溶解 + 余烬边（无相解体）
        public Sprite soft, ring, crescent, blob, chip, flash, streak;
        public Sprite[] splats;
    }
}
