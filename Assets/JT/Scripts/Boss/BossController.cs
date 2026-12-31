using System.Collections;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 无相：600 HP，三阶段（各 200）。招式：横扫、坠落面具、单掌拍击（一阶段）；+地面穿刺、召唤面傀、镜壁、追踪光球（二阶段）；
    /// 三阶段“闭目”万面弹幕；生命低于 10% 进入“残喘”（雾每秒侵蚀玩家）。每次出招后留出收招硬直——命门暴露窗口。
    /// 手臂用两段 IK 驱动，招式只需要描述手的目标轨迹。
    /// </summary>
    public class BossController : MonoBehaviour
    {
        [Header("骨骼")]
        public Transform head;
        SpriteRenderer[] headSprites;
        public Transform[] shoulder = new Transform[2];
        public Transform[] armUp = new Transform[2], armLow = new Transform[2], hand = new Transform[2];
        public SpriteRenderer[] handWeakGlow = new SpriteRenderer[2];
        public SpriteRenderer crack;
        public PlayerController player;
        public Transform bodyVisual;
        internal PaintedSet paintedParts;

        public float Hp { get; private set; }
        public float MaxHp => JTConfig.I.bossHp;
        public int Phase { get; private set; }
        public bool Invulnerable { get; private set; }
        public bool Dead { get; private set; }
        /// <summary>正在播放解体演出（BossDisassembly 接管全部骨骼与渲染）。</summary>
        public bool Dying { get; private set; }
        public bool Started { get; private set; }
        public float PhaseStartHp { get; private set; }
        int weakHand = -1; bool weakHead; float weakUntil;
        public bool WeakExposed => (weakHand >= 0 || weakHead) && Time.time < weakUntil;

        const float L1 = 5.0f, L2 = 5.2f;
        Vector2[] handTarget = new Vector2[2];
        Vector2[] handPos = new Vector2[2];
        Vector3 headRest; float headDrop; float breathe;
        Coroutine fight;
        public System.Action OnDefeated;
        float dmgMul => JTConfig.I.BossMul(GameSession.difficulty);
        float PhaseDamage => JTConfig.I.bossDamage[Mathf.Clamp(Phase, 0, 2)] * dmgMul;
        readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();

        void Awake()
        {
            Hp = JTConfig.I.bossHp; PhaseStartHp = Hp;
            if (head != null)
            {
                headRest = head.localPosition;
                headSprites = head.GetComponentsInChildren<SpriteRenderer>();
            }
            for (int i = 0; i < 2; i++) { handTarget[i] = handPos[i] = Rest(i); }
        }

        Vector2 Rest(int i) { return new Vector2(i == 0 ? -5.6f : 5.6f, 2.4f); }

        public void Begin() { if (Started) return; _ = FXManager.Get().Seal; Started = true; fight = StartCoroutine(Fight()); }

        public void ResetForRetry()
        {
            CancelAttacks();
            if (crack != null) crack.enabled = true;
            // 阶段内已造成的伤害保留 50%
            Hp = PhaseStartHp - (PhaseStartHp - Hp) * JTConfig.I.deathPhaseRetain;
            Hp = Mathf.Min(Hp, PhaseStartHp);
            weakHand = -1; weakHead = false; headDrop = 0f; Invulnerable = false;
            for (int i = 0; i < 2; i++) { handTarget[i] = Rest(i); }
            fight = StartCoroutine(Fight(false));
        }

        void CancelAttacks()
        {
            StopAllCoroutines(); // 也停止各自的落面、穿刺与双手动画协程
            fight = null;
            foreach (var g in spawned) if (g != null) Destroy(g);
            spawned.Clear();
            foreach (var z in FindObjectsOfType<DangerZone>()) Destroy(z.gameObject);
            foreach (var b in FindObjectsOfType<BossBullet>()) Destroy(b.gameObject);
            foreach (var p in FindObjectsOfType<MaskPuppet>()) Destroy(p.gameObject);
            RestoreHeadTint();
        }

        void RestoreHeadTint()
        {
            if (head == null) return;
            foreach (var sr in headSprites)
            {
                if (sr == crack) continue;
                sr.color = Color.white;
            }
        }

        // ═════════════ 受击 ═════════════
        public HitResult TakeHit(HitInfo info, BossHurtbox box)
        {
            if (Dead) return HitResult.None;
            if (!info.trueBlade || Invulnerable || !Started) return HitResult.Dull;
            bool weak = Time.time < weakUntil && ((box.isHead && weakHead) || (!box.isHead && weakHand == box.side));
            float dmg = info.damage * (weak ? JTConfig.I.weakPointMul : 1f) * (1f + info.insightBonus);
            Hp = Mathf.Max(0f, Hp - dmg);
            GameSession.damageDealtToBoss += dmg;
            FX.InkSplash(info.point, Vector2.up, weak ? 1.6f : 1f);
            if (weak && info.combo == 2)
            {   // 裂墨：对周围 2m 的面傀造成击杀
                Sfx.Play("ink_burst"); FX.TrueHit(info.point, 1.8f);
                foreach (var p in FindObjectsOfType<MaskPuppet>()) if (Vector2.Distance(p.transform.position, info.point) < 3f) p.OnPlayerHit(new HitInfo { trueBlade = true });
            }
            if (crack != null) StartCoroutine(Flash());
            if (Hp <= 0f && !Dead) Die();
            return weak ? HitResult.Weak : HitResult.Hit;
        }

        IEnumerator Flash()
        {
            if (head == null) yield break;
            foreach (var s in headSprites) if (s != crack) s.color = new Color(1f, 0.7f, 0.65f);
            yield return new WaitForSeconds(0.08f);
            RestoreHeadTint();
        }

        // ═════════════ 主循环 ═════════════
        IEnumerator Fight(bool intro = true)
        {
            var hud = HUD.I; if (hud != null) hud.ShowBossBar(true);
            if (intro) { yield return new WaitForSeconds(1.2f); HUD.Subtitle("“借来的眼睛，看得清吗？你是来还眼睛的，还是来留下名字的？”", "无　相", 3f); yield return new WaitForSeconds(2.2f); }
            int last = -1;
            while (!Dead)
            {
                spawned.RemoveAll(g => g == null);
                int newPhase = Hp > MaxHp * 2f / 3f ? 0 : Hp > MaxHp / 3f ? 1 : 2;
                if (newPhase != Phase) { yield return PhaseChange(newPhase); }
                if (Hp < MaxHp * JTConfig.I.lastBreathThreshold && player != null && !player.Dead) { StartLastBreath(); }
                int pick;
                int count = Phase == 0 ? 3 : Phase == 1 ? 7 : 8;
                do { pick = Random.Range(0, count); } while (pick == last);
                last = pick;
                yield return Attack(pick);
                yield return new WaitForSeconds(Phase == 0 ? 1.0f : Phase == 1 ? 0.7f : 0.5f);
            }
        }

        bool lastBreath;
        void StartLastBreath() { if (lastBreath) return; lastBreath = true; HUD.Toast("残喘 · 雾在侵蚀你——完成最后一击！", 3f); Sfx.Play("boss_voice_low"); }

        IEnumerator PhaseChange(int np)
        {
            bool first = Phase == 0 && np == 0 && PhaseStartHp >= MaxHp;
            Phase = np; PhaseStartHp = Hp;
            if (np == 0 && !first) yield break;
            if (np > 0)
            {
                Invulnerable = true; weakHand = -1; weakHead = false;
                foreach (var b in FindObjectsOfType<BossBullet>()) Destroy(b.gameObject);
                Sfx.Play("boss_phase"); CameraRig.Shake(0.65f);
                ScreenFX.Flash(np == 1 ? new Color(0.61f, 0.78f, 1f, 0.25f) : new Color(1f, 0.66f, 0.38f, 0.28f), 0.34f);
                PhaseSeal(np);
                if (player != null) { player.Heal(JTConfig.I.healPhase); }
                HUD.Toast(np == 1 ? "第二阶段 · 学会选" : "第三阶段 · 学会赌", 3f);
                if (np == 1) HUD.Subtitle("“看见了又怎样？你看见的每一张脸，都是我吃掉的。”", "无　相", 3f); else HUD.Subtitle("“留下来吧……留下眼睛，留在雾里，我会用汐的声音叫你。”", "无　相", 3.5f);
                InkEyeState.Dawn = np == 2 ? 0.55f : 0f;
                if (AudioManager.I != null) { AudioManager.I.SetLayer("mus_boss_melody", 0.9f, 2f); if (np == 2) AudioManager.I.SetLayer("mus_boss_chant", 0.8f, 2f); }
                yield return new WaitForSeconds(2.6f);
                Invulnerable = false;
            }
        }

        void PhaseSeal(int phase)
        {
            var fx = FXManager.Get();
            var color = phase == 1 ? new Color(0.48f, 0.72f, 1f, 0.8f) : new Color(1f, 0.64f, 0.31f, 0.85f);
            Vector2 center = headPos();
            fx.SpawnSprite(fx.RingSprite, fx.AddMat, center, 0f, 1.1f, 7f, 0.68f, color, -2);
            fx.SpawnSprite(fx.FlashSprite, fx.AddMat, center, 45f, 0.55f, 3.0f, 0.36f, color, -1);
            fx.SpawnSprite(fx.RingSprite, fx.AlphaMat, center, 0f, 4.4f, 12f, 0.85f,
                new Color(0.18f, 0.12f, 0.22f, 0.43f), -3, false, new Vector2(1f, 0.70f));
            for (int i = 0; i < 12; i++)
            {
                float a = (i + 0.25f) * 2f * Mathf.PI / 12f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                fx.Mote(center + dir * 0.6f, dir * (i % 2 == 0 ? 5.2f : 3.6f), color, 0.28f, 0.78f);
            }
        }

        Vector2 headPos() { return head != null ? (Vector2)head.position : new Vector2(0, 9f); }

        IEnumerator Attack(int id)
        {
            switch (id)
            {
                case 0: yield return Sweep(); break;
                case 1: yield return Slam(); break;
                case 2: yield return MaskRain(); break;
                case 3: yield return Spikes(); break;
                case 4: yield return Puppets(); break;
                case 5: yield return Mirrors(); break;
                case 6: yield return Orbs(); break;
                default: yield return Barrage(); break;
            }
        }

        // ═════════════ 招式 ═════════════
        IEnumerator Sweep()
        {
            int h = player.transform.position.x < 0 ? 1 : 0;           // 离玩家远的那只手出击，从玩家身后扫过来
            float from = h == 0 ? -14f : 14f, to = -from;
            Sfx.Play("boss_telegraph");
            yield return MoveHand(h, new Vector2(from, 4.5f), 0.55f);
            var zone = DangerZone.Make(new Vector2(from, 0.5f), new Vector2(2.8f, 2.6f), false, 0.7f, 1.2f, PhaseDamage, hand[h], null);
            zone.offset = new Vector2(0, -1.3f);
            DangerZone.Make(new Vector2(0, 0.08f), new Vector2(28f, 0.15f), false, 0f, 0.7f, 0f)
                .MarkSweepDirection(to - from);
            yield return MoveHand(h, new Vector2(from, 2.4f), 0.3f);
            yield return new WaitForSeconds(0.1f);
            Sfx.PlayAt("boss_sweep", new Vector2(from, 1f));
            yield return MoveHand(h, new Vector2(to, 2.4f), 1.0f);
            Expose(h, false, 1.9f);
            yield return new WaitForSeconds(1.9f);
            yield return MoveHand(h, Rest(h), 0.7f);
        }

        IEnumerator Slam()
        {
            int h = Random.Range(0, 2);
            Sfx.Play("boss_telegraph");
            float t = 0f; Vector2 target = Vector2.zero;
            while (t < 0.75f)
            {
                t += Time.deltaTime;
                target = new Vector2(Mathf.Clamp(player.transform.position.x, -13f, 13f), 9.5f);
                handTarget[h] = Vector2.Lerp(handTarget[h], target, 1f-Mathf.Exp(-13.4f*Time.deltaTime));
                yield return null;
            }
            float px = Mathf.Clamp(player.transform.position.x, -13f, 13f);
            DangerZone.Make(new Vector2(px, 0.3f), new Vector2(3.6f, 3.6f), true, 0.45f, 0.25f, PhaseDamage, null, null).hitSfx = "boss_slam";
            handTarget[h] = new Vector2(px, 9.5f);
            yield return new WaitForSeconds(0.2f);
            MaskInk.Drop(new Vector2(px,5.1f),8.8f);
            yield return MoveHand(h, new Vector2(px, 2.4f), 0.12f);
            Sfx.PlayAt("boss_slam", new Vector2(px, 0)); CameraRig.Shake(0.58f);
            FX.Dust(new Vector2(px, 0.1f), 1.7f, false);
            FX.Debris(new Vector2(px, 0.12f), new Color(0.88f, 0.58f, 0.38f), 11, 0.8f);
            Expose(h, false, 1.8f);
            yield return new WaitForSeconds(1.8f);
            yield return MoveHand(h, Rest(h), 0.7f);
        }

        IEnumerator MaskRain()
        {
            Sfx.Play("boss_telegraph");
            int n = Phase == 0 ? 5 : 7;
            float px = player.transform.position.x;
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Clamp(px + (i - n / 2) * 2.6f + Random.Range(-0.6f, 0.6f), -14f, 14f);
                StartCoroutine(FallingMask(x, 0.85f + i * 0.1f));
            }
            yield return new WaitForSeconds(0.85f + n * 0.1f + 0.4f);
            // 低头：露出脸上的裂缝
            Expose(-1, true, 1.8f);
            yield return DropHead(6.0f, 0.4f);
            yield return new WaitForSeconds(1.5f);
            yield return DropHead(0f, 0.6f);
        }

        IEnumerator FallingMask(float x, float delay)
        {
            DangerZone.Make(new Vector2(x, 0.2f), new Vector2(2.4f, 2.4f), true, delay, 0.2f, PhaseDamage, null, null);
            var go = new GameObject("fallmask"); spawned.Add(go);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Art.Get("mask_small"); sr.sortingLayerName = "FX"; sr.sortingOrder = 4; sr.sharedMaterial = FXManager.Get().AlphaMat;
            go.transform.localScale = Vector3.one * 1.3f;
            float t = 0f; float y0 = 12f;
            go.transform.position = new Vector3(x, y0, 0);
            yield return new WaitForSeconds(Mathf.Max(0f, delay - 0.3f));
            float nextInk = .10f;
            while (t < 0.3f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.3f);
                if (t >= nextInk)
                {
                    MaskInk.Drop(new Vector2(x,Mathf.Lerp(y0,.5f,k*k)+.82f),2.1f+2*k);
                    nextInk = t+.052f;
                }
                go.transform.position = new Vector3(x, Mathf.Lerp(y0, 0.5f, k * k), 0);
                go.transform.localScale = new Vector3(1.3f - 0.34f * k, 1.3f + 0.37f * k, 1f);
                go.transform.Rotate(0, 0, Mathf.Lerp(400f, 170f, k) * Time.deltaTime);
                yield return null;
            }
            Sfx.PlayAt("mask_break", new Vector2(x, 0)); FX.Debris(new Vector2(x, 0.4f), new Color(0.9f, 0.88f, 0.8f), 10, 1f);
            Destroy(go);
        }

        IEnumerator Spikes()
        {
            Sfx.Play("boss_telegraph");
            float dir = Mathf.Sign(player.transform.position.x);
            float start = Mathf.Clamp(player.transform.position.x - 9f * dir, -14f, 14f);
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Clamp(start + dir * i * 3.0f, -14.5f, 14.5f);
                StartCoroutine(SpikeAt(x));
                yield return new WaitForSeconds(0.3f);
            }
            yield return new WaitForSeconds(1.2f);
            Expose(0, false, 1.5f); Expose(1, false, 1.5f);
            yield return new WaitForSeconds(1.0f);
        }

        IEnumerator SpikeAt(float x)
        {
            DangerZone.Make(new Vector2(x, 1.2f), new Vector2(1.5f, 2.4f), false, 0.7f, 0.3f, PhaseDamage, null, null);
            yield return new WaitForSeconds(0.7f);
            var go = new GameObject("spike"); spawned.Add(go);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Art.Get("spike"); sr.sortingLayerName = "Enemy"; sr.sortingOrder = 6; sr.sharedMaterial = FXManager.Get().AlphaMat;
            go.transform.position = new Vector3(x, -3f, 0f);
            Sfx.PlayAt("boss_spike", new Vector2(x, 0)); CameraRig.Shake(0.22f);
            FX.Debris(new Vector2(x, 0.1f), new Color(0.83f, 0.42f, 0.34f), 5, 0.55f);
            float t = 0f;
            while (t < 0.5f) { t += Time.deltaTime; float k = t < 0.1f ? t / 0.1f : 1f - Mathf.Clamp01((t - 0.3f) / 0.2f); go.transform.position = new Vector3(x, -3f + 3f * k, 0); yield return null; }
            Destroy(go);
        }

        IEnumerator Puppets()
        {
            Sfx.Play("boss_laugh");
            for (int i = 0; i < 3; i++)
            {
                float x = i % 2 == 0 ? -14f : 14f;
                MaskInk.Bloom(new Vector2(x,1.15f),2.5f,MaskInk.Ruby,false);
                var p = MaskPuppet.Spawn(new Vector2(x, 0.05f), PhaseDamage); spawned.Add(p.gameObject);
                yield return new WaitForSeconds(0.9f);
            }
            yield return new WaitForSeconds(4.5f);
        }

        IEnumerator Mirrors()
        {
            Sfx.Play("boss_mirror");
            var walls = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("mirror"); spawned.Add(go); go.layer = LayerMask.NameToLayer("Ground");
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Art.Get("mirror_wall"); sr.sortingLayerName = "FX"; sr.sortingOrder = 2; sr.sharedMaterial = FXManager.Get().AlphaMat;
                go.transform.position = new Vector3(i == 0 ? -17f : 17f, 0, 0);
                var c = go.AddComponent<BoxCollider2D>(); c.size = new Vector2(1.4f, 12f); c.offset = new Vector2(0, 6f);
                walls[i] = go.transform;
                MaskInk.Mirror(walls[i],i==0 ? 1 : -1);
            }
            float t = 0f;
            while (t < 1.3f) { t += Time.deltaTime; float x = Mathf.Lerp(17f, 9.5f, t / 1.3f); walls[0].position = new Vector3(-x, 0, 0); walls[1].position = new Vector3(x, 0, 0); yield return null; }
            // 墙内追加一轮面具雨
            yield return MaskRain();
            t = 0f;
            while (t < 1.0f) { t += Time.deltaTime; float x = Mathf.Lerp(9.5f, 17f, t / 1.0f); walls[0].position = new Vector3(-x, 0, 0); walls[1].position = new Vector3(x, 0, 0); yield return null; }
            foreach (var w in walls) Destroy(w.gameObject);
        }

        IEnumerator Orbs()
        {
            Sfx.Play("boss_laugh");
            for (int i = 0; i < 3; i++)
            {
                Vector2 hp = headPos() + new Vector2((i - 1) * 1.5f, -0.5f);
                MaskInk.Bloom(hp,1.85f,MaskInk.Jade,false);
                BossBullet.Spawn(hp, new Vector2((i - 1) * 3f, -3f), PhaseDamage, true, 2.6f);
                yield return new WaitForSeconds(0.55f);
            }
            yield return new WaitForSeconds(2.8f);
            Expose(0, false, 1.4f); yield return new WaitForSeconds(1.2f);
        }

        IEnumerator Barrage()
        {
            // 闭目：双手护住命门，万面弹幕
            Sfx.Play("boss_telegraph");
            StartCoroutine(MoveHand(0, new Vector2(-1.4f, 9.6f), 0.6f)); yield return MoveHand(1, new Vector2(1.4f, 9.6f), 0.6f);
            if (crack != null) crack.enabled = false;
            Vector2 c = headPos();
            for (int wave = 0; wave < 4; wave++)
            {
                MaskInk.Wheel(c,wave);
                int n = 14; float off = wave * 0.23f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i / (float)n) * Mathf.PI * 2f + off;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    if (dir.y > 0.5f) continue;
                    MaskInk.Fan(c,dir);
                    BossBullet.Spawn(c, dir * 6.5f, PhaseDamage * 0.8f);
                }
                if (wave % 2 == 1) { Vector2 to = ((Vector2)player.Center - c).normalized; BossBullet.Spawn(c, to * 8.5f, PhaseDamage); }
                Sfx.Play("boss_mask_rain", 0.6f);
                yield return new WaitForSeconds(0.9f);
            }
            if (crack != null) crack.enabled = true;
            StartCoroutine(MoveHand(0, Rest(0), 0.8f)); StartCoroutine(MoveHand(1, Rest(1), 0.8f));
            Expose(-1, true, 2.8f);
            yield return DropHead(6.0f, 0.5f);
            yield return new WaitForSeconds(2.3f);
            yield return DropHead(0f, 0.6f);
        }

        // ═════════════ 辅助 ═════════════
        void Expose(int handIdx, bool headWeak, float seconds)
        {
            weakHand = handIdx; weakHead = headWeak; weakUntil = Time.time + seconds;
        }

        IEnumerator MoveHand(int h, Vector2 to, float time)
        {
            Vector2 from = handTarget[h]; float t = 0f;
            while (t < time) { t += Time.deltaTime; float k = Mathf.SmoothStep(0, 1, t / time); handTarget[h] = Vector2.Lerp(from, to, k); yield return null; }
            handTarget[h] = to;
        }

        IEnumerator DropHead(float drop, float time)
        {
            float from = headDrop, t = 0f;
            while (t < time) { t += Time.deltaTime; headDrop = Mathf.Lerp(from, drop, Mathf.SmoothStep(0, 1, t / time)); yield return null; }
            headDrop = drop;
        }

        /// <summary>
        /// 最后一击：清场后把舞台交给 BossDisassembly（裂颅 → 万面落地 → 空雾 → 真黎明），
        /// 演出结束时回调 OnDefeated。
        /// </summary>
        void Die()
        {
            if (Dying) return;
            Dead = true; Invulnerable = true; Dying = true; weakHand = -1; weakHead = false;
            CancelAttacks();
            if (crack != null) crack.enabled = true;
            var dis = gameObject.AddComponent<BossDisassembly>();
            dis.Begin(this, () => OnDefeated?.Invoke());
        }

        /// <summary>测试钩子（-jt-ui death）：模拟第三阶段最后一击，直接进入解体演出。</summary>
        public void DebugKill()
        {
            if (Dead) return;
            Phase = 2; PhaseStartHp = 0f; Hp = 0f;
            InkEyeState.Dawn = 0.55f;
            Die();
        }

        // ═════════════ 每帧：IK / 呼吸 / 残喘 ═════════════
        void Update()
        {
            if (Dying) return;          // 解体演出期间由 BossDisassembly 接管全部部件
            float dt = Time.deltaTime;
            breathe += dt;
            for (int i = 0; i < 2; i++)
            {
                handPos[i] = Vector2.Lerp(handPos[i], handTarget[i] + (handTarget[i] == Rest(i) ? new Vector2(0, Mathf.Sin(breathe * 1.3f + i) * 0.25f) : Vector2.zero), 1f - Mathf.Exp(-22f * dt));
                SolveArm(i, handPos[i]);
                if (handWeakGlow[i] != null)
                {
                    bool w = Time.time < weakUntil && weakHand == i;
                    var c = handWeakGlow[i].color; c.a = Mathf.MoveTowards(c.a, w && EyeSystem.Open ? 1f : (w ? 0.25f : 0f), dt * 5f); handWeakGlow[i].color = c;
                }
            }
            if (head != null) head.localPosition = headRest + new Vector3(0, -headDrop + Mathf.Sin(breathe * 1.1f) * 0.12f, 0);
            if (bodyVisual != null) bodyVisual.localScale = new Vector3(1f, 1f + Mathf.Sin(breathe * 1.1f) * 0.012f, 1f);
            if (crack != null && crack.enabled)
            {
                bool w = Time.time < weakUntil && weakHead;
                var c = crack.color; c.a = Mathf.MoveTowards(c.a, w ? (EyeSystem.Open ? 1f : 0.35f) : 0.0f, dt * 5f); crack.color = c;
            }
            if (HUD.I != null) HUD.I.SetBossBar(Hp, MaxHp, Phase, WeakExposed);
            if (lastBreath && !Dead && player != null) player.DrainHp(JTConfig.I.lastBreathDrain * dt * JTConfig.I.EyeMul(GameSession.difficulty));
        }

        void SolveArm(int i, Vector2 target)
        {
            Vector2 s = shoulder[i].position;
            Vector2 d = target - s; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(L1 - L2) + 0.05f, L1 + L2 - 0.05f);
            float th = Mathf.Atan2(d.y, d.x);
            float cosA = Mathf.Clamp((L1 * L1 + dist * dist - L2 * L2) / (2f * L1 * dist), -1f, 1f);
            float al = Mathf.Acos(cosA);
            float bend = i == 0 ? -1f : 1f;                // 肘部向外
            float phi = th + bend * al;
            Vector2 e = s + new Vector2(Mathf.Cos(phi), Mathf.Sin(phi)) * L1;
            Vector2 d2 = target - e; float phi2 = Mathf.Atan2(d2.y, d2.x);
            armUp[i].position = s; armUp[i].rotation = Quaternion.Euler(0, 0, phi * Mathf.Rad2Deg + 90f);
            armLow[i].position = e; armLow[i].rotation = Quaternion.Euler(0, 0, phi2 * Mathf.Rad2Deg + 90f);
            hand[i].position = s + (e - s) + d2.normalized * L2; hand[i].rotation = Quaternion.Euler(0, 0, phi2 * Mathf.Rad2Deg + 90f);
        }
    }

    // 无相的招式只借用特效池，不消费战斗随机数，也不改变伤害时序。
    internal static class MaskInk
    {
        internal static readonly Color Ruby = new Color(1,.17f,.055f,.86f);
        internal static readonly Color Gold = new Color(1,.66f,.22f,.91f);
        internal static readonly Color Jade = new Color(.28f,.88f,1,.82f);
        static readonly Color Ink = new Color(.044f,.013f,.035f,.83f);

        static void Stroke(Vector2 pos, float angle, float length, float width, Color c, float life)
        {
            var fx = FXManager.Get();
            var brush = Art.Get("ui_brush");
            if (brush == null) return;
            var scale = new Vector2(length/brush.bounds.size.x,width/brush.bounds.size.y);
            fx.SpawnSprite(brush,c==Ink ? fx.AlphaMat : fx.AddMat,pos,angle,.72f,1.16f,life,c,-8,false,scale);
        }

        public static void Bloom(Vector2 p,float width,Color color,bool floor)
        {
            var fx = FXManager.Get();
            var shape = new Vector2(1,floor ? .37f : 1);
            fx.SpawnSprite(fx.Seal,fx.AlphaMat,p,0,width*.43f,width*1.38f,.42f,Ink,-9,false,shape);
            var halo = fx.SpawnSprite(fx.Seal,fx.AddMat,p,0,width*.36f,width*1.23f,.38f,color,-8,false,shape);
            if (!floor) halo.spin = 94;
            fx.SpawnSprite(fx.FlashSprite,fx.AddMat,p,0,.25f,width*.84f,.19f,Gold,-6);
            int count = floor ? 7 : 12;
            for (int j=0;j<count;j++)
            {
                float a = floor ? 15+25*j : 30*j;
                Vector2 dir = new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),Mathf.Sin(a*Mathf.Deg2Rad));
                float reach = width*(j%2==0 ? .43f : .28f);
                if (floor) dir.y *= .66f;
                Stroke(p+dir*reach,a,.61f*reach,.069f,j%2==0 ? color : Gold,.24f);
                FX.Mote(p+dir*.18f,dir*reach*3f,color,.095f,.38f);
            }
        }

        public static void Wheel(Vector2 p,int wave)
        {
            var fx = FXManager.Get();
            float spin = (wave%2==0 ? 1 : -1)*65;
            fx.SpawnSprite(fx.SoftSprite,fx.AlphaMat,p,0,5,8,.72f,Ink,-10);
            fx.SpawnSprite(fx.Seal,fx.AlphaMat,p,0,4.5f,7.3f,.74f,Ink,-9).spin = spin;
            fx.SpawnSprite(fx.Seal,fx.AddMat,p,0,4.4f,7.1f,.66f,Ruby,-8).spin = spin;
            fx.SpawnSprite(fx.Seal,fx.AddMat,p,0,3,5.25f,.61f,Gold,-7).spin = -spin;
            fx.SpawnSprite(fx.FlashSprite,fx.AddMat,p,0,.8f,3.5f,.22f,Gold,-6);
        }

        public static void Fan(Vector2 p,Vector2 dir)
        {
            float angle = Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
            Stroke(p+dir*1.64f,angle,2.6f,.28f,Ink,.38f);
            Stroke(p+dir*1.64f,angle,2.4f,.085f,Ruby,.34f);
        }

        public static void Rake(Vector2 p,float dir)
        {
            var back = Vector2.left*dir;
            Stroke(p+back*1.25f,0,3.4f,.83f,Ink,.16f);
            for (int j=-1;j<=1;j++)
                Stroke(p+back*(1.35f+.23f*j)+Vector2.up*(j*.35f),dir*(3-j*4),3.6f-.55f*j,.115f,j==0 ? Gold : Ruby,.15f);
            FX.Mote(p+Vector2.down*.9f,back*3+Vector2.up*2,Gold,.12f,.21f);
        }

        public static void Drop(Vector2 p,float length)
        {
            Stroke(p,90,length,.63f,Ink,.22f);
            Stroke(p+Vector2.right*.16f,90,length,.12f,Ruby,.20f);
            Stroke(p-Vector2.right*.18f,90,length*.78f,.065f,Gold,.16f);
        }

        public static void Pierce(Vector2 p,float h)
        {
            for (int i=-1;i<=1;i++)
                Stroke(p+Vector2.right*(i*.32f),90-9*i,h*(i==0 ? 1.3f : .9f),.18f,i==0 ? Gold : Ruby,.27f);
            Bloom(p-Vector2.up*(h*.45f),1.65f,Ruby,true);
        }

        public static void Mirror(Transform wall,int side)
        {
            var fx = FXManager.Get();
            for (int i=0;i<4;i++)
            {
                var s = new GameObject("镜纹").AddComponent<SpriteRenderer>();
                s.transform.SetParent(wall,false);
                s.sharedMaterial = fx.AddMat; s.sortingLayerName = "FX"; s.sortingOrder = 3;
                s.color = i==0 ? Jade : new Color(.76f,.94f,1,.95f);
                s.sprite = i==0 ? fx.StreakSprite : fx.Seal;
                s.transform.localPosition = new Vector3(side*.61f,i==0 ? 6 : 4*i-2,0);
                s.transform.localRotation = Quaternion.Euler(0,0,90);
                s.transform.localScale = i==0 ? new Vector3(13,1.65f,1) : Vector3.one*1.28f;
            }
        }
    }
}
