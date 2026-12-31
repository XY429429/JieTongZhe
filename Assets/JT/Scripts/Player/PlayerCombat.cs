using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 无锋三连斩（10/10/15）。普通状态下只对场景物件和面傀有效——对无相只有一声闷响；
    /// 慧眼开启时变为“真斩”：朱砂刀光、顿帧、钟鸣，命中结算洞察加成。
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        public enum Phase { Idle, Windup, Active, Recover }

        public PlayerController player;
        public Phase phase { get; private set; } = Phase.Idle;
        public int comboIndex { get; private set; }
        public float phaseT { get; private set; }
        public float PhaseDuration { get; private set; }
        public bool Attacking => phase != Phase.Idle;
        public bool Locking => phase == Phase.Windup || phase == Phase.Active;
        public bool SwingIsTrue { get; private set; }

        public event Action<int, bool> Swung;                 // combo, true blade
        public event Action<HitResult, Vector2, int> HitLanded; // result, point, combo

        float bufferT, chainT;
        readonly HashSet<int> hitIds = new HashSet<int>();
        readonly Collider2D[] buf = new Collider2D[32];
        bool slashFxDone;

        void Awake()
        {
            if (player == null) player = GetComponent<PlayerController>();
        }

        public void CancelAttack()
        {
            phase = Phase.Idle; phaseT = 0f; bufferT = 0f; chainT = 0f; comboIndex = 0;
        }

        public Rect AttackRect(int combo)
        {
            var cfg = JTConfig.I;
            float reach = cfg.attackReachX * (combo == 2 ? 1.18f : 1f);
            float h = cfg.attackReachY * (combo == 2 ? 1.15f : 1f);
            Vector2 p = player.transform.position;
            float cx = p.x + player.facing * (0.25f + reach * 0.5f);
            float cy = p.y + 0.85f + (combo == 1 ? 0.1f : 0f);
            return new Rect(cx - reach * 0.5f, cy - h * 0.5f, reach, h);
        }

        bool CanAttackNow()
        {
            if (player == null || player.Dead || player.Frozen) return false;
            if (player.state == LocoState.Dash || player.state == LocoState.Slide) return false;
            if (player.StaggerLeft > 0.1f) return false;
            return true;
        }

        void Update()
        {
            var cfg = JTConfig.I;
            float dt = Time.deltaTime;
            var inp = JTInput.F;
            if (inp.attackDown) bufferT = cfg.attackBuffer;
            if (dt <= 0f) return;
            bufferT -= dt;
            if (chainT > 0f) { chainT -= dt; if (chainT <= 0f && phase == Phase.Idle) comboIndex = 0; }

            if (phase == Phase.Idle)
            {
                if (bufferT > 0f && CanAttackNow()) StartSwing();
                return;
            }

            if (!CanAttackNow() && player.state != LocoState.Air && player.state != LocoState.Grounded) { CancelAttack(); return; }

            phaseT += dt;
            switch (phase)
            {
                case Phase.Windup:
                    if (phaseT >= PhaseDuration) { EnterActive(); }
                    break;
                case Phase.Active:
                    DoHits();
                    if (phaseT >= PhaseDuration) EnterRecover();
                    break;
                case Phase.Recover:
                    // 恢复期后半段允许接下一段（连招取消）
                    if (bufferT > 0f && phaseT >= PhaseDuration * 0.55f && comboIndex < 2 && CanAttackNow()) { StartSwing(); break; }
                    if (phaseT >= PhaseDuration) { phase = Phase.Idle; chainT = cfg.comboChainWindow; }
                    break;
            }
        }

        void StartSwing()
        {
            var cfg = JTConfig.I;
            if (chainT > 0f || phase == Phase.Recover) comboIndex = (comboIndex + 1) % 3; else comboIndex = 0;
            if (phase == Phase.Recover && comboIndex == 0) comboIndex = 0;
            bufferT = 0f;
            phase = Phase.Windup; phaseT = 0f; PhaseDuration = cfg.comboWindup[comboIndex];
            hitIds.Clear();
            slashFxDone = false;
            SwingIsTrue = player.eye != null && player.eye.IsOpen;
            // 竞技场里允许在出刀瞬间朝输入方向转身
            if (player.mode == MoveMode.Arena && Mathf.Abs(JTInput.F.move) > 0.1f) player.SetFacing(JTInput.F.move > 0 ? 1 : -1);
            player.Lunge(cfg.attackLunge * (comboIndex == 2 ? 1.25f : 1f), cfg.comboWindup[comboIndex] + cfg.comboActive[comboIndex]);
            Sfx.Play(SwingIsTrue ? "slash_true_" + (comboIndex + 1) : "slash_" + (comboIndex + 1));
            player.NotifyAttacked();
            Swung?.Invoke(comboIndex, SwingIsTrue);
        }

        void EnterActive()
        {
            phase = Phase.Active; phaseT = 0f; PhaseDuration = JTConfig.I.comboActive[comboIndex];
            if (!slashFxDone)
            {
                slashFxDone = true;
                FX.Slash(player.transform.position + Vector3.up * 0.9f, player.facing, comboIndex, SwingIsTrue);
            }
            DoHits();
        }

        void EnterRecover()
        {
            phase = Phase.Recover; phaseT = 0f; PhaseDuration = JTConfig.I.comboRecover[comboIndex];
        }

        void DoHits()
        {
            var cfg = JTConfig.I;
            Rect r = AttackRect(comboIndex);
            int mask = JTLayers.HittableMask | JTLayers.EnemyMask | JTLayers.BossHurtMask;
            int n = Physics2D.OverlapBoxNonAlloc(r.center, r.size, 0f, buf, mask);
            for (int i = 0; i < n; i++)
            {
                var c = buf[i];
                if (c == null) continue;
                var h = c.GetComponentInParent<IHittable>();
                if (h == null) continue;
                int id = ((Component)h).GetInstanceID() ^ c.GetInstanceID();
                if (!hitIds.Add(id)) continue;

                Vector2 pt = c.bounds.ClosestPoint(player.Center);
                bool tb = player.eye != null && player.eye.IsOpen;
                float bonus = (tb && player.insight != null) ? player.insight.PeekBonus() : 0f;
                var info = new HitInfo
                {
                    damage = cfg.comboDamage[comboIndex],
                    combo = comboIndex,
                    trueBlade = tb,
                    point = pt,
                    dir = new Vector2(player.facing, 0f),
                    insightBonus = bonus
                };
                HitResult res = h.OnPlayerHit(info);
                if (res == HitResult.None) continue;
                if (bonus > 0f && (res == HitResult.Hit || res == HitResult.Weak || res == HitResult.Kill)) player.insight.ConsumeBonus();
                Feedback(res, pt, tb);
                HitLanded?.Invoke(res, pt, comboIndex);
            }
        }

        void Feedback(HitResult res, Vector2 pt, bool trueBlade)
        {
            switch (res)
            {
                case HitResult.Weak:
                    TimeFX.HitStop(0.09f);
                    CameraRig.Shake(0.55f); CameraRig.Punch(0.05f);
                    Sfx.Play("hit_weak");
                    FX.TrueHit(pt, 1.6f);
                    ScreenFX.Invert(0.09f);
                    break;
                case HitResult.Kill:
                    TimeFX.HitStop(0.08f);
                    CameraRig.Shake(0.4f);
                    FX.TrueHit(pt, 1.2f);
                    break;
                case HitResult.Hit:
                    TimeFX.HitStop(comboIndex == 2 ? 0.075f : 0.05f);
                    CameraRig.Shake(comboIndex == 2 ? 0.35f : 0.2f);
                    FX.Sparks(pt, trueBlade, comboIndex == 2 ? 1.3f : 1f);
                    break;
                case HitResult.Dull:
                    TimeFX.HitStop(0.035f);
                    CameraRig.Shake(0.1f);
                    Sfx.Play("hit_dull");
                    FX.InkSplash(pt, new Vector2(player.facing, 0.2f), 0.9f);
                    break;
            }
        }
    }
}
