using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>洞察层数：完美闪避获得，每层让下一次慧眼攻击的首次命中 +50%，受击清空。</summary>
    public class InsightSystem : MonoBehaviour
    {
        public static InsightSystem Current;
        public int Stacks { get; private set; }
        public event Action<int> Changed;
        public event Action Gained, Broken, Consumed;

        void OnEnable() { Current = this; }
        void OnDisable() { if (Current == this) Current = null; }

        public void Add(int n = 1)
        {
            int before = Stacks;
            Stacks = Mathf.Min(JTConfig.I.maxInsight, Stacks + n);
            if (Stacks != before) { Changed?.Invoke(Stacks); Gained?.Invoke(); }
        }

        public void Clear()
        {
            if (Stacks == 0) return;
            Stacks = 0;
            Changed?.Invoke(0);
            Broken?.Invoke();
        }

        public void Set(int n)
        {
            Stacks = Mathf.Clamp(n, 0, JTConfig.I.maxInsight);
            Changed?.Invoke(Stacks);
        }

        /// <summary>只查看当前加成倍率，不消耗。</summary>
        public float PeekBonus() { return Stacks * JTConfig.I.insightBonus; }

        /// <summary>首次慧眼命中时结算，返回加成倍率（0.5/1.0/1.5）。</summary>
        public float ConsumeBonus()
        {
            if (Stacks <= 0) return 0f;
            float bonus = Stacks * JTConfig.I.insightBonus;
            Stacks = 0;
            Changed?.Invoke(0);
            Consumed?.Invoke();
            return bonus;
        }
    }
}
