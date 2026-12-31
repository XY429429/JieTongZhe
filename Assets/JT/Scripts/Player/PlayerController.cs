using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    public enum LocoState { Grounded, Air, Slide, Dash, Dead, Frozen }
    public enum MoveMode { Runner, Arena }
    public enum SurfaceKind { Wood, Stone, Water }

    /// <summary>
    /// 澜的跑酷控制器：不使用刚体，而是自定义运动学控制。
    /// 手感要点（对应策划案“跑酷控制器与手感”）：
    ///  · 可变高度跳（按住跳得更高，松手削速）
    ///  · 土狼时间 0.12s、跳跃缓冲 0.15s、顶点滞空
    ///  · 二段跳、滑铲（0.75s）、冲刺闪避（0.3s 无敌帧、1s 冷却、空中一次）
    ///  · 落地/起跳挤压拉伸、受击顿帧与震屏、冲刺残影
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerController : MonoBehaviour
    {
        public MoveMode mode = MoveMode.Runner;
        public PlayerMotor motor;
        public EyeSystem eye;
        public InsightSystem insight;
        public PlayerCombat combat;
        public LanPuppet puppet;

        [Header("能力（随幕解锁）")]
        public bool canDoubleJump = true;
        public bool canDash = true;
        public bool canAirDash = true;

        public LocoState state { get; private set; } = LocoState.Air;
        public int facing { get; private set; } = 1;
        public float Hp { get; private set; } = 100f;
        public float MaxHp => JTConfig.I.maxHp;
        public bool Dead => state == LocoState.Dead;
        public bool Frozen { get; private set; }
        public bool Grounded => motor.grounded;
        public float VelX => motor.velocity.x;
        public Vector2 Center => (Vector2)motor.GetBounds().center;
        public float DashAge => Time.time - lastDashStart;
        public bool DashInvulnerable => Time.time < dashInvulnUntil;
        public bool Invulnerable => Time.time < invulnUntil || DashInvulnerable || Frozen || Dead;
        public bool HurtBlinking => Time.time < invulnUntil && !DashInvulnerable;
        public float StaggerLeft => Mathf.Max(0f, staggerUntil - Time.time);
        public float DashCooldownLeft => Mathf.Max(0f, dashReadyAt - Time.time);
        public float SlideT => slideT;
        public float RunDistance => transform.position.x - runStartX;
        public Vector2 LastSafePos { get; private set; }
        public Collider2D CurrentGround => motor.groundCol;
        public float externalSpeedMul = 1f;          // 水/雾等环境减速

        public event Action<float> Damaged;
        public event Action Died, Respawned, Dashed, Slid, Attacked;
        public event Action<bool> Jumped;            // true = 二段跳
        public event Action<float> Landed;           // 落地时的下落速度
        public event Action<float, float> HpChanged; // hp, max
        public event Action PerfectDodged;

        // ── 内部状态 ──
        float runStartX;
        float coyote, jumpBuf, slideBuf;
        bool usedDouble, airDashUsed, jumpCutDone;
        float jumpTime;
        float dashT, dashDir, lastDashStart = -10f, dashReadyAt, dashInvulnUntil;
        float slideT;
        float invulnUntil, staggerUntil;
        float slowMul = 1f, slowUntil;
        float landLockUntil;
        float lastGroundedTime;
        float prevVy;
        bool wasGrounded;
        Vector2 platformCarry;
        PlatformCarrier carrier;
        float lungeUntil, lungeSpeed;
        float safeTimer;

        // 触碰检测
        readonly HashSet<Collider2D> touching = new HashSet<Collider2D>();
        readonly HashSet<Collider2D> nowSet = new HashSet<Collider2D>();
        readonly List<Collider2D> exitList = new List<Collider2D>();
        readonly Collider2D[] tbuf = new Collider2D[48];
        readonly Dictionary<Collider2D, IPlayerTouchable> touchCache = new Dictionary<Collider2D, IPlayerTouchable>();
        int touchMask;

        void Awake()
        {
            JTLayers.Init();
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (eye == null) eye = GetComponent<EyeSystem>();
            if (insight == null) insight = GetComponent<InsightSystem>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            touchMask = JTLayers.HazardMask | JTLayers.PickupMask | (1 << JTLayers.Trigger);
            if (eye != null) eye.player = this;
            Hp = JTConfig.I.maxHp;
        }

        void Start()
        {
            runStartX = transform.position.x;
            LastSafePos = transform.position;
            HpChanged?.Invoke(Hp, MaxHp);
        }

        // ═════════════════════ 外部接口 ═════════════════════

        public void SetHp(float hp)
        {
            Hp = Mathf.Clamp(hp, 0f, MaxHp);
            HpChanged?.Invoke(Hp, MaxHp);
        }

        public void Heal(float amount)
        {
            if (Dead) return;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            HpChanged?.Invoke(Hp, MaxHp);
        }

        /// <summary>慧眼/残喘等持续燃烧：不触发受击效果，不吃无敌帧。</summary>
        public void DrainHp(float amount)
        {
            if (Dead || Frozen || amount <= 0f) return;
            Hp -= amount;
            if (Hp <= 0f) { Hp = 0f; HpChanged?.Invoke(Hp, MaxHp); Die(); return; }
            HpChanged?.Invoke(Hp, MaxHp);
        }

        public bool TakeDamage(DamageInfo d)
        {
            if (Dead || Frozen) return false;
            if (d.amount <= 0f) return false;      // 零伤害不算受击（不清洞察、不破无伤、不出受击反馈）
            if (!d.unblockable && Invulnerable) return false;

            Hp -= d.amount;
            GameSession.tookDamage = true;
            if (insight != null) insight.Clear();
            invulnUntil = Time.time + JTConfig.I.hurtInvuln;
            staggerUntil = Time.time + 0.22f;
            if (d.slow > 0f) ApplySlow(0.55f, d.slow);
            // 小幅弹跳：让受击有“被撞到”的反馈，同时保证不会打断操作
            if (mode == MoveMode.Runner)
            {
                if (motor.grounded) motor.velocity.y = Mathf.Max(motor.velocity.y, 4.2f);
            }
            else
            {
                float dir = Mathf.Sign(transform.position.x - d.sourcePos.x);
                if (dir == 0) dir = -facing;
                motor.velocity.x = dir * 7f;
                motor.velocity.y = Mathf.Max(motor.velocity.y, 5f);
            }
            if (state == LocoState.Slide) EndSlide();
            if (combat != null) combat.CancelAttack();

            TimeFX.HitStop(d.hitStop > 0f ? d.hitStop : 0.07f);
            CameraRig.Shake(d.shake > 0f ? d.shake : 0.55f);
            Sfx.Play(d.amount >= 20f ? "hurt_heavy" : "hurt");
            FX.InkSplash(Center, new Vector2(-facing, 0.6f), 1.2f);
            Damaged?.Invoke(d.amount);
            ScreenFX.Flash(new Color(0.85f, 0.1f, 0.1f, 0.35f), 0.25f);

            if (Hp <= 0f) { Hp = 0f; HpChanged?.Invoke(Hp, MaxHp); Die(); return true; }
            HpChanged?.Invoke(Hp, MaxHp);
            return true;
        }

        public void ApplySlow(float mul, float duration)
        {
            slowMul = Mathf.Min(Time.time < slowUntil ? slowMul : 1f, mul);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }

        public void Freeze(bool f)
        {
            Frozen = f;
            if (f) { motor.velocity = Vector2.zero; if (state != LocoState.Dead) state = motor.grounded ? LocoState.Grounded : LocoState.Air; }
        }

        public void SetFacing(int f) { if (f != 0) facing = f > 0 ? 1 : -1; }

        public void GrantInvulnerable(float seconds) { invulnUntil = Mathf.Max(invulnUntil, Time.time + seconds); }

        public void Impulse(Vector2 v) { motor.velocity += v; }

        /// <summary>攻击时的前冲（跑酷段也给一点额外速度，让出刀有推进感）。</summary>
        public void Lunge(float speed, float duration) { lungeSpeed = speed; lungeUntil = Time.time + duration; }

        public void NotifyAttacked() { Attacked?.Invoke(); }

        public void Die()
        {
            if (Dead) return;
            state = LocoState.Dead;
            motor.velocity = new Vector2(0f, Mathf.Max(motor.velocity.y, 0f));
            motor.SetCrouch(false);
            if (eye != null) eye.Close(false);
            if (combat != null) combat.CancelAttack();
            GameSession.deaths++;
            Sfx.Play("death_snuff");
            CameraRig.Shake(0.4f);
            Died?.Invoke();
        }

        /// <summary>在指定位置复活。</summary>
        public void RespawnAt(Vector2 pos, float hp, float invuln = 1.6f)
        {
            motor.Teleport(pos);
            motor.SetCrouch(false);
            state = LocoState.Air;
            Hp = Mathf.Clamp(hp, 1f, MaxHp);
            invulnUntil = Time.time + invuln;
            staggerUntil = 0f; slowUntil = 0f; slowMul = 1f;
            dashT = 0f; dashInvulnUntil = 0f; dashReadyAt = 0f; slideT = 0f;
            coyote = 0; jumpBuf = 0; slideBuf = 0; usedDouble = false; airDashUsed = false;
            lungeUntil = 0f;
            touching.Clear();
            if (eye != null) eye.ResetState();
            if (combat != null) combat.CancelAttack();
            HpChanged?.Invoke(Hp, MaxHp);
            Respawned?.Invoke();
        }

        /// <summary>坠入雾中：扣血并回到最近的安全落脚点。</summary>
        public void FallIntoFog(Func<Vector2> respawnProvider = null)
        {
            if (Dead || Frozen) return;
            var d = new DamageInfo { amount = JTConfig.I.fallDamage, sourcePos = transform.position, unblockable = true, hitStop = 0.05f, shake = 0.4f };
            Vector2 target = respawnProvider != null ? respawnProvider() : LastSafePos;
            bool died = false;
            Hp -= d.amount;
            GameSession.tookDamage = true;
            if (insight != null) insight.Clear();
            Damaged?.Invoke(d.amount);
            Sfx.Play("splash");
            ScreenFX.Flash(new Color(0.05f, 0.05f, 0.08f, 0.55f), 0.35f);
            if (Hp <= 0f) { Hp = 0f; died = true; }
            HpChanged?.Invoke(Hp, MaxHp);
            if (died) { Die(); return; }
            float hp = Hp;
            RespawnAt(target, hp, 1.8f);
            CameraRig.Snap();
        }

        /// <summary>完美闪避：冲刺无敌帧恰好吃下一次攻击（命中前 0.25s 内起手）。</summary>
        public void NotifyPerfectDodge(Vector2 at)
        {
            GameSession.perfectDodges++;
            if (insight != null) insight.Add(1);
            TimeFX.SlowMo(0.28f, 0.16f);
            Sfx.Play("dash_perfect");
            FX.Ripple(at, new Color(0.75f, 0.95f, 1f, 0.9f), 2.6f);
            ScreenFX.Flash(new Color(0.9f, 0.97f, 1f, 0.35f), 0.2f);
            CameraRig.Punch(0.04f);
            PerfectDodged?.Invoke();
        }

        // ═════════════════════ 主循环 ═════════════════════

        void Update()
        {
            var cfg = JTConfig.I;
            var inp = JTInput.F;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);

            // 循环音效：滑铲摩擦声、低血量心跳（目标音量每帧刷新，内部做淡入淡出）
            Sfx.SetLoop("slide_loop", state == LocoState.Slide && !Dead ? 0.5f : 0f, 0.08f);
            float hpK = Hp / Mathf.Max(1f, MaxHp);
            Sfx.SetLoop("heartbeat_loop", !Dead && hpK < 0.3f ? Mathf.Lerp(0.8f, 0.35f, Mathf.Clamp01(hpK / 0.3f)) : 0f, 0.3f);

            if (state == LocoState.Dead)
            {
                if (dt > 0f) { motor.velocity.x = Mathf.MoveTowards(motor.velocity.x, 0f, 30f * dt); ApplyGravityAndMove(dt, cfg); }
                return;
            }
            if (Frozen) { UpdateTouches(); return; }

            // 输入边沿 → 缓冲（即使顿帧 dt=0 也要记录，避免丢键）
            if (inp.jumpDown) jumpBuf = cfg.jumpBuffer;
            if (inp.slideDown) slideBuf = 0.14f;

            if (dt <= 0f) return;

            coyote -= dt; jumpBuf -= dt; slideBuf -= dt;

            // 平台携带
            platformCarry = Vector2.zero;
            carrier = motor.groundCol != null ? motor.groundCol.GetComponentInParent<PlatformCarrier>() : null;
            if (carrier != null) platformCarry = carrier.Delta;

            if (mode == MoveMode.Arena && state != LocoState.Slide && state != LocoState.Dash && (combat == null || !combat.Locking))
            {
                if (Mathf.Abs(inp.move) > 0.1f) facing = inp.move > 0 ? 1 : -1;
            }
            else if (mode == MoveMode.Runner) facing = 1;

            // 冲刺
            if (inp.dashDown) TryDash(inp);

            switch (state)
            {
                case LocoState.Dash: UpdateDash(dt, cfg); break;
                case LocoState.Slide: UpdateSlide(dt, cfg, inp); break;
                default: UpdateLocomotion(dt, cfg, inp); break;
            }

            // 记录安全落脚点（用于坠崖复位）
            if (motor.grounded && state != LocoState.Dash && motor.groundCol != null && motor.groundCol.bounds.size.x >= 3f && !HazardNearby())
            {
                safeTimer += dt;
                if (safeTimer > 0.25f)
                {
                    var gb = motor.groundCol.bounds;
                    float sx = Mathf.Max(gb.min.x + 1.0f, transform.position.x - 2.5f);
                    LastSafePos = new Vector2(sx, gb.max.y + 0.02f);
                }
            }
            else safeTimer = 0f;

            UpdateTouches();
        }

        bool HazardNearby() { return touching.Count > 0; }

        // ───────── 常规移动（地面/空中） ─────────
        void UpdateLocomotion(float dt, JTConfig cfg, InputFrame inp)
        {
            bool grounded = motor.grounded;

            // 落地/离地事件
            if (grounded && !wasGrounded) OnLand(prevVy);
            if (!grounded && wasGrounded && state != LocoState.Dash)
            {
                if (!(jumpTime > 0f && motor.velocity.y > 0f)) coyote = cfg.coyoteTime;   // 走下平台边缘才吃土狼
            }
            if (grounded) { coyote = cfg.coyoteTime; usedDouble = false; airDashUsed = false; lastGroundedTime = Time.time; }
            wasGrounded = grounded;

            state = grounded ? LocoState.Grounded : LocoState.Air;

            // 跳
            bool stagger = Time.time < staggerUntil;
            if (jumpBuf > 0f)
            {
                if (coyote > 0f && Time.time >= landLockUntil) { DoJump(false); jumpBuf = 0f; }
                else if (!grounded && canDoubleJump && !usedDouble && HeightAboveGround() > 0.85f && coyote <= 0f)
                {
                    DoJump(true); jumpBuf = 0f;
                }
            }
            // 可变跳高：松手削速
            if (inp.jumpUp && motor.velocity.y > 0f && !jumpCutDone && jumpTime > cfg.minJumpTime)
            {
                motor.velocity.y *= cfg.jumpCutMul; jumpCutDone = true;
            }
            if (!inp.jumpHeld && motor.velocity.y > 0f && !jumpCutDone && jumpTime > cfg.minJumpTime && jumpTime > 0f)
            {
                motor.velocity.y *= cfg.jumpCutMul; jumpCutDone = true;
            }
            if (jumpTime > 0f) jumpTime += dt;

            // 滑铲
            if (slideBuf > 0f && grounded && !stagger) { StartSlide(); slideBuf = 0f; UpdateSlide(dt, cfg, inp); return; }

            // 水平速度
            HorizontalControl(dt, cfg, inp, grounded);
            ApplyGravityAndMove(dt, cfg);
        }

        void HorizontalControl(float dt, JTConfig cfg, InputFrame inp, bool grounded)
        {
            float slow = (Time.time < slowUntil ? slowMul : 1f) * externalSpeedMul;
            if (Time.time < staggerUntil) slow *= 0.5f;

            float vx = motor.velocity.x;
            if (mode == MoveMode.Runner)
            {
                float baseSpeed = Mathf.Min(cfg.runSpeedMax, cfg.runSpeedStart + cfg.runSpeedRamp * Mathf.Max(0f, RunDistance));
                float target = baseSpeed * (1f + inp.move * cfg.runInputRange) * slow;
                if (Time.time < lungeUntil) target += lungeSpeed;
                float accel = grounded ? 55f : 40f;
                if (target < vx) accel *= 1.6f;
                vx = Mathf.MoveTowards(vx, target, accel * dt);
            }
            else
            {
                float target = inp.move * cfg.arenaMaxSpeed * slow;
                if (Time.time < staggerUntil) target = vx;
                if (combat != null && combat.Locking) target *= 0.25f;
                if (Time.time < lungeUntil) target = facing * lungeSpeed;
                float accel = Mathf.Abs(target) > 0.01f ? cfg.arenaAccel : cfg.arenaDecel;
                if (!grounded) accel *= cfg.airControl;
                vx = Mathf.MoveTowards(vx, target, accel * dt);
            }
            motor.velocity.x = vx;
        }

        void ApplyGravityAndMove(float dt, JTConfig cfg)
        {
            float vy = motor.velocity.y;
            float g = cfg.Gravity;
            if (vy < 0f) g *= cfg.fallGravityMul;
            else if (Mathf.Abs(vy) < cfg.apexThreshold && JTInput.F.jumpHeld) g *= cfg.apexGravityMul;
            if (!motor.grounded || vy > 0f) vy = Mathf.Max(vy - g * dt, -cfg.terminalVelocity);
            else vy = Mathf.Max(vy, -2f);
            motor.velocity.y = vy;
            prevVy = vy;

            Vector2 delta = motor.velocity * dt + platformCarry;
            motor.Move(delta);
            if (motor.grounded && motor.velocity.y < 0f) motor.velocity.y = 0f;
        }

        void DoJump(bool dbl)
        {
            var cfg = JTConfig.I;
            if (state == LocoState.Slide) EndSlide();
            jumpCutDone = false;
            jumpTime = 0.0001f;
            coyote = 0f;
            if (dbl)
            {
                usedDouble = true;
                motor.velocity.y = cfg.DoubleJumpVelocity;
                Sfx.Play("jump_double");
                FX.Ripple(transform.position + Vector3.up * 0.2f, new Color(0.8f, 0.9f, 1f, 0.7f), 1.4f);
            }
            else
            {
                motor.velocity.y = cfg.JumpVelocity;
                Sfx.Play("jump");
                FX.Dust(transform.position, 0.9f, true);
            }
            motor.grounded = false;
            state = LocoState.Air;
            Jumped?.Invoke(dbl);
        }

        float HeightAboveGround()
        {
            var hit = Physics2D.Raycast(transform.position, Vector2.down, 6f, JTLayers.SolidMask | JTLayers.OneWayMask);
            return hit.collider != null ? hit.distance : 6f;
        }

        void OnLand(float vy)
        {
            jumpTime = 0f;
            float impact = Mathf.Abs(vy);
            bool hard = impact > 14f;
            Landed?.Invoke(impact);
            var surf = SurfaceNow();
            Sfx.Play(hard ? "land_hard" : "land_soft", hard ? 1f : 0.8f);
            if (surf == SurfaceKind.Water) Sfx.Play("splash", 0.6f);
            FX.Dust(transform.position, hard ? 1.5f : 0.9f, false);
            if (hard) CameraRig.Shake(0.18f);
            // 落地缓冲：缓冲的跳跃在这一帧立刻起跳
            if (jumpBuf > 0f) { coyote = JTConfig.I.coyoteTime; }
        }

        public SurfaceKind SurfaceNow()
        {
            var c = motor.groundCol;
            if (c == null) return SurfaceKind.Wood;
            var s = c.GetComponentInParent<SurfaceType>();
            return s != null ? s.kind : SurfaceKind.Wood;
        }

        // ───────── 滑铲 ─────────
        void StartSlide()
        {
            state = LocoState.Slide;
            slideT = 0f;
            motor.SetCrouch(true);
            Sfx.Play("slide_start");
            FX.Dust(transform.position, 1.1f, false);
            Slid?.Invoke();
        }

        void UpdateSlide(float dt, JTConfig cfg, InputFrame inp)
        {
            slideT += dt;
            float slow = (Time.time < slowUntil ? slowMul : 1f) * externalSpeedMul;
            float speed;
            if (mode == MoveMode.Runner)
            {
                float baseSpeed = Mathf.Min(cfg.runSpeedMax, cfg.runSpeedStart + cfg.runSpeedRamp * Mathf.Max(0f, RunDistance));
                speed = baseSpeed * cfg.slideSpeedMul * slow;
            }
            else
            {
                float k = 1f - Mathf.Clamp01(slideT / cfg.slideDuration);
                speed = facing * Mathf.Lerp(cfg.arenaMaxSpeed * 0.8f, cfg.arenaMaxSpeed * 1.35f, k);
            }
            motor.velocity.x = mode == MoveMode.Runner ? Mathf.MoveTowards(motor.velocity.x, speed, 70f * dt) : speed;
            wasGrounded = motor.grounded;

            // 滑铲中起跳 = 滑跳（取消滑铲）
            if (jumpBuf > 0f && motor.grounded && motor.CanStand())
            {
                EndSlide();
                DoJump(false); jumpBuf = 0f;
                return;
            }

            ApplyGravityAndMove(dt, cfg);

            if (!motor.grounded) { state = LocoState.Slide; }
            if (slideT >= cfg.slideDuration && motor.CanStand()) EndSlide();
            else if (slideT >= cfg.slideDuration * 2.5f) EndSlide();
        }

        void EndSlide()
        {
            if (state == LocoState.Slide) state = motor.grounded ? LocoState.Grounded : LocoState.Air;
            motor.SetCrouch(false);
            slideT = 0f;
        }

        // ───────── 冲刺 ─────────
        void TryDash(InputFrame inp)
        {
            var cfg = JTConfig.I;
            if (!canDash || state == LocoState.Dash || Time.time < dashReadyAt) return;
            if (!motor.grounded && (airDashUsed || !canAirDash)) return;
            if (Time.time < staggerUntil - 0.08f) return;
            if (combat != null) combat.CancelAttack();
            if (state == LocoState.Slide) EndSlide();

            state = LocoState.Dash;
            dashT = 0f;
            dashDir = mode == MoveMode.Runner ? 1f : (Mathf.Abs(inp.move) > 0.1f ? Mathf.Sign(inp.move) : facing);
            facing = dashDir > 0 ? 1 : -1;
            lastDashStart = Time.time;
            dashInvulnUntil = Time.time + cfg.dashDuration;
            dashReadyAt = Time.time + cfg.dashCooldown;
            if (!motor.grounded) airDashUsed = true;
            motor.velocity.y = 0f;
            jumpBuf = 0f;
            Sfx.Play("dash");
            FX.Dust(transform.position, 1.2f, false);
            CameraRig.Kick(new Vector2(dashDir * 0.25f, 0f));
            Dashed?.Invoke();
        }

        void UpdateDash(float dt, JTConfig cfg)
        {
            dashT += dt;
            float k = dashT / cfg.dashDuration;
            // 起手快、收尾缓：前 70% 全速，后 30% 衰减
            float speedK = k < 0.7f ? 1f : Mathf.Lerp(1f, 0.45f, (k - 0.7f) / 0.3f);
            motor.velocity.x = dashDir * cfg.DashSpeed * speedK;
            motor.velocity.y = 0f;
            Vector2 delta = motor.velocity * dt + new Vector2(platformCarry.x, 0f);
            motor.Move(delta);
            if (motor.hitWall) { dashT = cfg.dashDuration; }
            if (dashT >= cfg.dashDuration)
            {
                state = motor.grounded ? LocoState.Grounded : LocoState.Air;
                float baseSpeed = mode == MoveMode.Runner ? Mathf.Min(cfg.runSpeedMax, cfg.runSpeedStart + cfg.runSpeedRamp * Mathf.Max(0f, RunDistance)) : cfg.arenaMaxSpeed;
                motor.velocity.x = dashDir * baseSpeed * (mode == MoveMode.Runner ? 1.0f : 0.8f);
                wasGrounded = motor.grounded;
            }
        }

        // ───────── 触碰检测（危险物/拾取物/触发器） ─────────
        void UpdateTouches()
        {
            Bounds b = motor.GetBounds();
            int n = Physics2D.OverlapBoxNonAlloc(b.center, new Vector2(b.size.x, b.size.y), 0f, tbuf, touchMask);
            nowSet.Clear();
            for (int i = 0; i < n; i++)
            {
                var c = tbuf[i];
                if (c == null) continue;
                nowSet.Add(c);
                IPlayerTouchable t = GetTouchable(c);
                if (t == null) continue;
                if (touching.Add(c)) t.OnPlayerEnter(this); else t.OnPlayerStay(this);
            }
            exitList.Clear();
            foreach (var c in touching) if (c == null || !nowSet.Contains(c)) exitList.Add(c);
            for (int i = 0; i < exitList.Count; i++)
            {
                var c = exitList[i];
                touching.Remove(c);
                if (c != null) GetTouchable(c)?.OnPlayerExit(this);
            }
        }

        IPlayerTouchable GetTouchable(Collider2D c)
        {
            if (touchCache.TryGetValue(c, out var t)) return t;
            t = c.GetComponentInParent<IPlayerTouchable>();
            touchCache[c] = t;
            return t;
        }

        void OnDrawGizmosSelected()
        {
            if (motor != null && motor.box != null) { Gizmos.color = Color.green; var b = motor.GetBounds(); Gizmos.DrawWireCube(b.center, b.size); }
        }

        void OnDestroy()
        {
            Sfx.SetLoop("slide_loop", 0f, 0.03f);
            Sfx.SetLoop("heartbeat_loop", 0f, 0.03f);
        }
    }
}
