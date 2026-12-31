using UnityEngine;

namespace JT
{
    /// <summary>
    /// Boss 的攻击判定区：有预警（红色）与生效窗口。生效瞬间若玩家处于冲刺无敌且冲刺起手在 0.25s 内 → 完美闪避（洞察+1）。
    /// 完美闪避不依赖物理碰撞，只比较时间差，避免帧率波动影响手感。
    /// </summary>
    public class DangerZone : MonoBehaviour
    {
        public Vector2 size = Vector2.one;
        public bool circle;
        public float activeFrom, activeTo, damage = 20f;
        public Transform follow; public Vector2 offset;
        public SpriteRenderer warn;
        public float warnFrom;
        public bool destroyAfter = true;
        public string hitSfx;
        bool done, credited, impactShown; PlayerController player;
        LineRenderer outline, charge;
        LineRenderer[] arrows;
        Vector3[] points;
        float sweepDir, nextWake;
        SpriteRenderer sign;
        Vector2 lastPalm;
        static readonly Color Amber = new Color(1f, 0.69f, 0.30f);
        static readonly Color Coral = new Color(1f, 0.32f, 0.19f);

        void Start() { player = LevelManager.ResolvePlayer(); }

        void Update()
        {
            if (player == null) return;
            if (follow != null) transform.position = follow.position + (Vector3)offset;
            float t = Time.time;
            Draw(t);
            // damage <= 0 的判定区只是纯视觉提示（例如横扫的地面红线），不参与命中与完美闪避判定
            if (damage > 0f && t >= activeFrom && t <= activeTo && !done && !player.Dead)
            {
                var b = player.motor.GetBounds();
                bool hit;
                Vector2 p = transform.position;
                if (circle)
                {
                    float r = size.x * 0.5f;
                    float cx = Mathf.Clamp(p.x, b.min.x, b.max.x), cy = Mathf.Clamp(p.y, b.min.y, b.max.y);
                    hit = (new Vector2(cx, cy) - p).sqrMagnitude <= r * r;
                }
                else hit = Mathf.Abs(b.center.x - p.x) < (size.x + b.size.x) * 0.5f && Mathf.Abs(b.center.y - p.y) < (size.y + b.size.y) * 0.5f;
                if (hit)
                {
                    if (player.DashInvulnerable && player.DashAge <= JTConfig.I.PerfectWindow(GameSession.difficulty))
                    {
                        if (!credited) { credited = true; player.NotifyPerfectDodge(player.Center); }
                    }
                    else if (player.TakeDamage(new DamageInfo { amount = damage, sourcePos = p, tag = "Boss", hitStop = 0.09f, shake = 0.8f }))
                    {
                        done = true;
                        if (!string.IsNullOrEmpty(hitSfx)) Sfx.Play(hitSfx);
                    }
                }
            }
            if (t > activeTo + 0.15f && destroyAfter) Destroy(gameObject);
        }

        LineRenderer Line(string label, float width, int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = FXManager.Get().AlphaMat;
            line.sortingLayerName = "FX"; line.sortingOrder = order;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            return line;
        }

        void BuildOutline()
        {
            if (damage <= 0f) return;
            if (circle)
            {
                sign = new GameObject("残月印").AddComponent<SpriteRenderer>();
                sign.transform.SetParent(transform,false);
                var fx = FXManager.Get();
                sign.sprite = fx.Seal; sign.sharedMaterial = fx.AddMat;
                sign.sortingLayerName = "FX"; sign.sortingOrder = 0;
            }
            int count = circle ? 48 : 4;
            points = new Vector3[count + 1];
            if (circle)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = Mathf.PI * 0.5f - i * (2f * Mathf.PI / count);
                    points[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (size.x * 0.5f);
                }
            }
            else
            {
                float x = size.x * 0.5f, y = size.y * 0.5f;
                points[0] = new Vector3(-x, -y); points[1] = new Vector3(-x, y);
                points[2] = new Vector3(x, y); points[3] = new Vector3(x, -y);
            }
            points[count] = points[0];
            outline = Line("危险边界", 0.038f, 1);
            outline.positionCount = points.Length; outline.SetPositions(points);
            charge = Line("蓄力刻度", 0.064f, 2);
            charge.enabled = false;
        }

        public void MarkSweepDirection(float direction)
        {
            sweepDir = Mathf.Sign(direction);
            arrows = new LineRenderer[9];
            for (int i = 0; i < arrows.Length; i++)
            {
                var a = arrows[i] = Line("横扫方向", 0.055f, 2);
                a.positionCount = 3;
                float x = Mathf.Lerp(-size.x * 0.43f, size.x * 0.43f, i / (float)(arrows.Length - 1));
                a.SetPosition(0, new Vector3(x - sweepDir * 0.32f, 0.64f));
                a.SetPosition(1, new Vector3(x + sweepDir * 0.10f, 0.37f));
                a.SetPosition(2, new Vector3(x - sweepDir * 0.32f, 0.10f));
            }
        }

        static void Tint(LineRenderer line, Color c, float alpha)
        {
            c.a = Mathf.Clamp01(alpha); line.startColor = line.endColor = c;
        }

        void Draw(float t)
        {
            bool warning = damage > 0f && t >= warnFrom && t < activeFrom;
            bool active = t >= activeFrom && t <= activeTo;
            float k = Mathf.InverseLerp(warnFrom, activeFrom, t);
            float pulse = 1f - Mathf.InverseLerp(activeFrom, activeFrom + 0.19f, t);
            if (sign != null)
            {
                sign.enabled = warning;
                sign.transform.localRotation = Quaternion.Euler(0,0,105*k*(2-k));
                sign.transform.localScale = Vector3.one*size.x*(1.03f-.48f*k*k);
                sign.color = Color.Lerp(Amber,new Color(1,.25f,.06f,.94f),k);
            }
            if (follow != null && active && damage > 0 && t >= nextWake)
            {
                Vector2 palm = transform.position;
                if (nextWake > 0 && Mathf.Abs(palm.x-lastPalm.x)>.09f)
                    MaskInk.Rake(palm,Mathf.Sign(palm.x-lastPalm.x));
                lastPalm = palm; nextWake = t+.035f;
            }
            if (warn != null)
            {
                var c = warning || damage <= 0f ? Amber : Coral;
                c.a = warning ? Mathf.Lerp(0.12f, 0.34f, k) : active ? (damage > 0f ? 0.22f + pulse * 0.42f : 0.55f) : 0f;
                warn.color = c;
            }
            if (outline != null)
            {
                outline.enabled = warning || active;
                Tint(outline, warning ? Amber : Coral, warning ? 0.51f + 0.35f * k : 0.63f);
                charge.enabled = warning && k > 0.015f;
                if (charge.enabled)
                {
                    float step = k * (points.Length - 1);
                    int whole = Mathf.FloorToInt(step);
                    charge.positionCount = whole + 2;
                    for (int i = 0; i <= whole; i++) charge.SetPosition(i, points[i]);
                    charge.SetPosition(whole + 1, Vector3.Lerp(points[whole], points[whole + 1], step - whole));
                    Tint(charge, new Color(1f, 0.89f, 0.58f), 0.92f);
                }
            }
            if (arrows != null)
            {
                float fill = Mathf.InverseLerp(activeFrom, activeTo, t);
                for (int i = 0; i < arrows.Length; i++)
                {
                    int n = sweepDir > 0f ? i : arrows.Length - i - 1;
                    arrows[i].enabled = active;
                    Tint(arrows[i], Amber, 0.30f + 0.64f * Mathf.Clamp01(fill * (arrows.Length + 2) - n));
                }
            }
            // 实际生效时从同一判定中心发出短促墨环，预警不提前假装命中。
            if (active && damage > 0f && !impactShown)
            {
                impactShown = true;
                if (follow != null) return; // 移动手掌保留边界，避免扫过时留下假的危险区
                var fx = FXManager.Get();
                float w = Mathf.Min(size.x, 4f);
                if (circle) MaskInk.Bloom(transform.position,w,Color.Lerp(Amber,Coral,.5f),true);
                else MaskInk.Pierce(transform.position,size.y);
                fx.SpawnSprite(fx.RingSprite, fx.AddMat, transform.position, 0f, w * 0.58f, w * 1.42f, 0.22f,
                    new Color(1f, 0.35f, 0.17f, 0.63f), -6, false, new Vector2(1f, 0.64f));
            }
        }

        public static DangerZone Make(Vector2 pos, Vector2 size, bool circle, float telegraph, float active, float damage, Transform follow = null, string warnSprite = null)
        {
            var go = new GameObject("danger");
            go.transform.position = pos;
            var z = go.AddComponent<DangerZone>();
            z.size = size; z.circle = circle; z.damage = damage; z.follow = follow;
            z.warnFrom = Time.time; z.activeFrom = Time.time + telegraph; z.activeTo = Time.time + telegraph + active;
            string spr = warnSprite ?? (circle ? "warn_circle" : "warn_box");
            var s = Art.Get(spr);
            if (s != null)
            {
                var sr = new GameObject("warn").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false); sr.sprite = s; sr.sortingLayerName = "FX"; sr.sortingOrder = 1;
                sr.sharedMaterial = FXManager.Get().AlphaMat;
                sr.color = new Color(1, 1, 1, 0);
                float baseSize = circle ? 2f : 1f;
                sr.transform.localScale = circle ? new Vector3(size.x / baseSize, size.x / baseSize, 1) : new Vector3(size.x, size.y, 1);
                z.warn = sr;
            }
            z.BuildOutline();
            return z;
        }
    }
}
