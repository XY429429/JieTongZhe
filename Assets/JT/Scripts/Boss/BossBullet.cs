using UnityEngine;

namespace JT
{
    /// <summary>弹幕：面具弹 / 追踪光球。冲刺无敌帧恰好穿过算完美闪避。</summary>
    public class BossBullet : MonoBehaviour
    {
        public Vector2 velocity; public float radius = 0.45f, damage = 20f, life = 7f, homing, homingTime = 2.2f;
        public bool orb; PlayerController player; float age; bool credited;
        Transform artwork;
        SpriteRenderer wake;
        float nextEmber;
        System.Collections.Generic.Stack<BossBullet> pool;

        public static BossBullet Spawn(Vector2 pos, Vector2 vel, float damage, bool orb = false, float homing = 0f)
        {
            var level = LevelManager.I as BossLevel;
            var pool = level == null ? null : (orb ? level.orbs : level.masks);
            BossBullet b = null;
            while (b == null && pool != null && pool.Count > 0) b = pool.Pop();
            if (b == null) b = Create(orb);
            b.pool = pool;
            b.player = level != null && level.player != null ? level.player : FindObjectOfType<PlayerController>();
            b.age = 0f; b.nextEmber = .06f;
            b.credited = false;
            b.velocity = vel;
            b.damage = damage;
            b.homing = homing;
            b.transform.position = pos;
            b.artwork.localRotation = Quaternion.identity;
            b.DrawWake();
            b.gameObject.SetActive(true);
            return b;
        }

        static BossBullet Create(bool orb)
        {
            var go = new GameObject(orb ? "orb" : "bullet");
            var fx = FXManager.Get();
            var sr = new GameObject("弹体").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(go.transform, false);
            sr.sprite = Art.Get(orb ? "orb" : "mask_small");
            sr.sortingLayerName = "FX"; sr.sortingOrder = 4; sr.sharedMaterial = orb ? fx.AddMat : fx.AlphaMat;
            sr.transform.localScale = Vector3.one * (orb ? 1.2f : 0.7f);
            var b = go.AddComponent<BossBullet>(); b.orb = orb; b.radius = orb ? 0.55f : 0.42f;
            b.artwork = sr.transform;
            b.wake = new GameObject("飞行尾迹").AddComponent<SpriteRenderer>();
            b.wake.transform.SetParent(go.transform, false);
            b.wake.sprite = fx.StreakSprite; b.wake.sharedMaterial = fx.AddMat;
            b.wake.sortingLayerName = "FX"; b.wake.sortingOrder = 2;
            return b;
        }

        void Recycle()
        {
            if (pool == null) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            player = null;
            pool.Push(this);
        }

        void DrawWake()
        {
            if (wake == null) return;
            Vector2 dir = velocity.normalized;
            bool tracking = orb && homing > 0f && age < homingTime;
            wake.transform.localPosition = -dir * (orb ? .54f : .72f);
            wake.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            wake.transform.localScale = tracking ? new Vector3(1.8f, 1.03f, 1f) : new Vector3(1.68f, .92f, 1f);
            wake.color = tracking ? MaskInk.Jade : new Color(1f, 0.47f, 0.23f, orb ? .52f : .82f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool wasTracking = homing > 0f && age < homingTime;
            age += dt;
            if (player == null || age > life) { Recycle(); return; }
            if (homing > 0f && age < homingTime)
            {
                Vector2 to = (player.Center - (Vector2)transform.position).normalized;
                velocity = Vector2.Lerp(velocity, to * velocity.magnitude, homing * dt);
            }
            transform.position += (Vector3)(velocity * dt);
            if (artwork != null) artwork.Rotate(0f, 0f, 180f * dt);
            // 直射弹和追踪结束后的尾迹相对弹体不再变化。
            if (wasTracking) DrawWake();
            if (age >= nextEmber && Mathf.Abs(transform.position.x)<20 && transform.position.y > -.6f && transform.position.y < 16)
            {
                nextEmber = age + (orb ? .052f : .12f);
                var tail = (Vector2)transform.position - velocity.normalized*.38f;
                var c = wasTracking ? MaskInk.Jade : MaskInk.Gold;
                FX.Mote(tail,-velocity*.21f,c,orb ? .15f : .085f,.26f);
                if (orb)
                {
                    var fx = FXManager.Get();
                    fx.SpawnSprite(fx.Seal,fx.AddMat,tail,age*145,.81f,.24f,.19f,c,-6);
                }
            }
            var b = player.motor.GetBounds();
            Vector2 p = transform.position;
            float cx = Mathf.Clamp(p.x, b.min.x, b.max.x), cy = Mathf.Clamp(p.y, b.min.y, b.max.y);
            if (!player.Dead && (new Vector2(cx, cy) - p).sqrMagnitude <= radius * radius)
            {
                if (player.DashInvulnerable)
                {
                    if (!credited && player.DashAge <= JTConfig.I.PerfectWindow(GameSession.difficulty)) { credited = true; player.NotifyPerfectDodge(p); }
                    return;
                }
                if (player.TakeDamage(new DamageInfo { amount = damage, sourcePos = p, tag = "Boss" })) { FX.InkSplash(p, Vector2.up, 1f); Recycle(); }
            }
        }
    }
}
