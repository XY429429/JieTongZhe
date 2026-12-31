using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>碰到就受伤的危险物。可被无锋劈碎（箱子/吊牌）或劈停（齿轮）。</summary>
    public class Hazard : MonoBehaviour, IPlayerTouchable, IHittable
    {
        public HazardKind kind = HazardKind.Generic;
        public float damage = 10f;
        public float slowTime = 0f;
        public bool breakable;               // 无锋可劈碎
        public bool stoppable;               // 无锋可劈停（齿轮）
        public bool eyeNegates;              // 慧眼下可穿过
        public bool perfectDodgeable;        // 冲刺闪避可获洞察
        public bool breaksOnTouch;           // 撞上去也会碎（箱子）
        public Color debrisColor = new Color(0.35f, 0.24f, 0.16f);
        public GameObject[] disableOnBreak;
        public SpriteRenderer[] sprites;
        public string breakSfx = "hit_wood";
        public Collider2D touchCollider;
        public System.Action<Hazard> OnBroken;

        float stoppedUntil;
        float lastCredit = -10f;
        bool broken;
        bool dissolvePlayed;
        public bool IsStopped => Time.time < stoppedUntil;
        public bool Active => !broken && !IsStopped;

        bool Negated => eyeNegates && EyeSystem.Level > 0.55f;

        void OnEnable() { broken = false; stoppedUntil = 0f; dissolvePlayed = false; if (touchCollider != null) touchCollider.enabled = true; }

        void FogNegated()
        {
            // 慧眼下雾墙散开：接触到的瞬间播一次消散声
            if (!eyeNegates || dissolvePlayed) return;
            dissolvePlayed = true;
            Sfx.PlayAt("fog_wall_dissolve", transform.position, 0.8f);
        }

        public void OnPlayerEnter(PlayerController p)
        {
            if (!Active) return;
            if (Negated) { FogNegated(); return; }
            // 完美闪避：冲刺无敌帧恰好吃下这次接触
            if (perfectDodgeable && p.DashInvulnerable && p.DashAge <= JTConfig.I.PerfectWindow(GameSession.difficulty) && Time.time - lastCredit > 1.0f)
            {
                lastCredit = Time.time;
                p.NotifyPerfectDodge(transform.position);
                return;
            }
            Hurt(p);
        }

        public void OnPlayerStay(PlayerController p)
        {
            if (!Active) return;
            if (Negated) { FogNegated(); return; }
            if (kind == HazardKind.FogWall || kind == HazardKind.Gear || kind == HazardKind.Pendulum) Hurt(p);
        }

        public void OnPlayerExit(PlayerController p) { dissolvePlayed = false; }

        void Hurt(PlayerController p)
        {
            var d = new DamageInfo
            {
                amount = damage,
                sourcePos = transform.position,
                slow = slowTime,
                tag = kind.ToString(),
                hitStop = kind == HazardKind.Gear ? 0.09f : 0.07f,
                shake = kind == HazardKind.Gear || kind == HazardKind.Pendulum ? 0.7f : 0.5f
            };
            bool hit = p.TakeDamage(d);
            if (hit && breaksOnTouch) Break(false);
            if (hit && (kind == HazardKind.Gear)) Sfx.PlayAt("hit_gear", transform.position);
        }

        public HitResult OnPlayerHit(HitInfo info)
        {
            if (broken) return HitResult.None;
            if (breakable) { Break(true); return HitResult.Hit; }
            if (stoppable)
            {
                if (IsStopped) return HitResult.None;
                stoppedUntil = Time.time + 0.5f;
                FX.Sparks(info.point, false, 1.3f);
                Sfx.PlayAt("hit_gear", transform.position);
                return HitResult.Hit;
            }
            return HitResult.None;
        }

        public void Break(bool byPlayer)
        {
            if (broken) return;
            broken = true;
            FX.Debris(transform.position, debrisColor, 12, 1f);
            FX.Dust(transform.position, 1.2f, true);
            Sfx.PlayAt(breakSfx, transform.position);
            CameraRig.Shake(byPlayer ? 0.12f : 0.25f);
            if (disableOnBreak != null) foreach (var g in disableOnBreak) if (g != null) g.SetActive(false);
            if (touchCollider != null) touchCollider.enabled = false;
            OnBroken?.Invoke(this);
            gameObject.SetActive(false);
        }
    }
}
