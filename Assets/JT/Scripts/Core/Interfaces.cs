using System;
using UnityEngine;

namespace JT
{
    public interface IHittable
    {
        /// <summary>被玩家攻击命中。返回是否产生了“有效”结果（用于顿帧/音效区分）。</summary>
        HitResult OnPlayerHit(HitInfo info);
    }

    public struct HitInfo
    {
        public float damage;
        public int combo;          // 0,1,2
        public bool trueBlade;     // 慧眼开启 → 真斩
        public Vector2 point;
        public Vector2 dir;
        public float insightBonus; // 洞察加成倍率（首次命中结算）
    }

    public enum HitResult { None, Hit, Dull, Weak, Kill }

    /// <summary>玩家身上可被外界伤害的接口：障碍、Boss 招式、面傀…</summary>
    public struct DamageInfo
    {
        public float amount;
        public Vector2 sourcePos;
        public float slow;           // 受击减速持续（秒）
        public bool unblockable;
        public string tag;
        public float hitStop;
        public float shake;
    }

    /// <summary>玩家碰到时触发（拾取物、危险物、触发器）。</summary>
    public interface IPlayerTouchable
    {
        void OnPlayerEnter(PlayerController p);
        void OnPlayerStay(PlayerController p);
        void OnPlayerExit(PlayerController p);
    }

    /// <summary>世界对象可订阅慧眼状态。</summary>
    public interface IEyeListener { void OnEyeAmount(float amount, bool open); }
}
