using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>挂在地面碰撞体上，决定脚步声/落地尘土类型。</summary>
    public class SurfaceType : MonoBehaviour { public SurfaceKind kind = SurfaceKind.Wood; }
}
