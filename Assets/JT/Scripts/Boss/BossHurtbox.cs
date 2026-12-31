using UnityEngine;

namespace JT
{
    /// <summary>Boss 的受击盒（手掌/头部）。非慧眼→闷响无效；慧眼→有效，命门处伤害 ×2。</summary>
    public class BossHurtbox : MonoBehaviour, IHittable
    {
        public BossController boss; public int side; public bool isHead;
        public HitResult OnPlayerHit(HitInfo info) { return boss != null ? boss.TakeHit(info, this) : HitResult.None; }
    }
}
