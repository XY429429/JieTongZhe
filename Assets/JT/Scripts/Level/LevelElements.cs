using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{


    // ═════════════════════════════════════════════════════════════
    //  危险物
    // ═════════════════════════════════════════════════════════════
    public enum HazardKind { Crate, Sign, Gear, Pendulum, FogWall, Spike, Generic }

    // ═════════════════════════════════════════════════════════════
    //  拾取 / 检查点 / 触发器
    // ═════════════════════════════════════════════════════════════
    public enum PickupKind { Shard, Firefly }
}
