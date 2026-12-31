using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 澜的木偶式骨骼动画：身体拆成 头/躯干/双臂(上臂+前臂)/双腿(大腿+小腿)/断刃，
    /// 每帧由代码按状态摆姿势（跑步周期、跳跃、二段跳翻滚、滑铲、冲刺、三连斩、受击、慧眼、死亡），
    /// 再叠加挤压拉伸弹簧。比逐帧动画更跟手：任何状态之间都能平滑混合，也不受帧数限制。
    /// 角度约定（面朝右）：肢体从“垂直向下”算起，朝前摆为正；躯干/头朝前倾为正。
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class LanPuppet : MonoBehaviour
    {
        [Header("骨骼")]
        public Transform visual;       // 挤压拉伸/翻转的根（脚底为原点）
        public Transform hips, torso, head;
        public Transform armF, foreF, armB, foreB;
        public Transform legF, shinF, legB, shinB;
        public Transform blade, scarfAnchor;
        public SpriteRenderer eyeGlow, eyePattern, bladeGlow;
        public SpriteRenderer[] allRenderers;

        [Header("引用")]
        public PlayerController player;
        public PlayerCombat combat;
        public EyeSystem eye;

        [Header("尺寸（米）")]
        public float hipHeight = 0.80f;

        // 状态
        public float runPhase;
        float sx = 1f, sy = 1f, sxv, syv;
        float flip, flipT; bool flipping;
        float idleT, nextTouchEye = 4f, touchEyeT = -1f;
        float lastPhaseSign, bladeAngle = -115f, bladeVelocity, tuck;
        float startArm, startFore, startLean;
        bool winding;
        float landT = 9f, landWeight, jumpT = 9f, dashGhostAt;
        float dashStretch;
        float eyeGrow;
        float deathT;
        bool wasDead;
        Transform ponytail, hem;
        float hairAngle, hemAngle, hairVelocity, hemVelocity;

        internal bool FitCostume(PaintedSet art)
        {
            if (ponytail != null) return true;
            var tunic = art.Garment("Jacket", 80,20,272,470,214,364,555);
            if (tunic == null) return false;
            var sleeve = art.Garment("Sleeve",460,48,220,394,571,141,915);
            var wrist = art.Garment("Bracer",890,48,150,420,954,112,1040);
            var thigh = art.Garment("Trousers",1210,35,260,440,1343,118,745);
            var boot = art.Garment("Boot",80,530,255,450,176,599,830);
            var sword = art.Garment("Wufeng",1280,518,130,480,1345,600,510);
            var far = new Color(0.64f,0.70f,0.82f);
            var near = new Color(1.12f,1.14f,1.16f);
            void Fit(Transform bone, Sprite image, Color tint, int order)
            {
                var sr = bone.GetComponent<SpriteRenderer>();
                sr.sprite = image;
                sr.color = tint;
                sr.sortingOrder = order;
            }
            Fit(legB, thigh, far, 0);
            Fit(shinB, boot, far, 1);
            Fit(armB, sleeve, far, 2);
            Fit(foreB, wrist, far, 3);
            Fit(legF, thigh, near, 5);
            Fit(shinF, boot, near, 6);
            Fit(torso, tunic, near, 7);
            Fit(head, head.GetComponent<SpriteRenderer>().sprite, Color.white, 9);
            Fit(armF, sleeve, near, 10);
            Fit(blade, sword, Color.white, 11);
            Fit(foreF, wrist, Color.white, 12);

            // 衣摆、发束加入同一渲染列表，跟随受伤闪烁和冲刺剪影。
            var renderers = new List<SpriteRenderer>(allRenderers);
            var body = torso.GetComponent<SpriteRenderer>();
            Transform Attach(Transform parent, Sprite sprite, float x, float y, int order)
            {
                var sr = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent, false);
                sr.transform.localPosition = new Vector3(x, y, 0);
                sr.sprite = sprite;
                sr.sharedMaterial = body.sharedMaterial;
                sr.sortingLayerID = body.sortingLayerID;
                sr.sortingOrder = order;
                renderers.Add(sr);
                return sr.transform;
            }
            ponytail = Attach(head, art.Garment("Ponytail",772,530,390,468,1090,609,775), -0.13f,0.257f,8);
            hem = Attach(torso, art.Garment("Hem",384,533,368,470,692,607,655), -0.10f,0.115f,-1);
            allRenderers = renderers.ToArray();
            if (eyeGlow != null) eyeGlow.transform.localPosition = new Vector3(0.114f,0.18f,0);
            if (eyePattern != null) eyePattern.transform.localPosition = new Vector3(0.114f,0.18f,0);
            return true;
        }

        void AnimateCostume(float dt)
        {
            if (ponytail == null) return;
            float flow = Mathf.Clamp01(Mathf.Abs(player.VelX) / 9f);
            float lift = Mathf.Clamp(player.motor.velocity.y * 1.9f, -24f, 23f);
            float sway = Mathf.Sin(idleT * 3.6f) * 3f + Mathf.Sin(runPhase * 2f) * flow * 6f;
            float hairTarget = 13f - flow * 51f + lift + sway + 0.45f * (aTorso + aHead);
            float hemTarget = 26f - flow * 45f + lift * 0.54f - sway + aTorso * 0.63f;
            hairTarget += 10*tuck - 14*dashStretch;
            hemTarget -= 12*tuck + 17*dashStretch;
            if (player.Dead) { hairTarget = 24f; hemTarget = 30f; }
            hairAngle = Mathf.SmoothDamp(hairAngle, hairTarget, ref hairVelocity, 0.115f, 540f, dt);
            hemAngle = Mathf.SmoothDamp(hemAngle, hemTarget, ref hemVelocity, 0.075f, 540f, dt);
            ponytail.localRotation = Quaternion.Euler(0,0,hairAngle);
            hem.localRotation = Quaternion.Euler(0,0,hemAngle);
        }

        // 平滑后的实际角度
        float aTorso, aHead, aArmF, aForeF, aArmB, aForeB, aLegF, aShinF, aLegB, aShinB, aHipsY, aBladeBlend;

        struct Pose
        {
            public float torso, head, armF, foreF, armB, foreB, legF, shinF, legB, shinB, hipsY, bladeBlend;
            public float flight;
            public float rate;
        }

        void Awake()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (combat == null && player != null) combat = player.GetComponent<PlayerCombat>();
            if (eye == null && player != null) eye = player.GetComponent<EyeSystem>();
            aHipsY = hipHeight;
            aBladeBlend = 0f;
        }

        void OnEnable()
        {
            if (player == null) return;
            player.Jumped += OnJumped;
            player.Landed += OnLanded;
            player.Dashed += OnDashed;
            player.Slid += OnSlid;
            player.Damaged += OnDamaged;
            player.Respawned += ResetMotion;
        }

        void OnDisable()
        {
            if (player == null) return;
            player.Jumped -= OnJumped;
            player.Landed -= OnLanded;
            player.Dashed -= OnDashed;
            player.Slid -= OnSlid;
            player.Damaged -= OnDamaged;
            player.Respawned -= ResetMotion;
        }

        void OnJumped(bool dbl)
        {
            jumpT = 0f; landT = 9f;
            flipping = dbl; flip = flipT = 0f;
            sxv = syv = 0f;
            sx = dbl ? .96f : .94f; sy = dbl ? 1.05f : 1.09f;
        }
        void OnLanded(float impact)
        {
            float k = Mathf.Clamp01(impact / 22f);
            sxv = syv = 0f;
            sx = 1f + 0.025f + 0.08f * k; sy = 1f - 0.025f - 0.09f * k;
            landWeight = Mathf.Lerp(0.25f, 0.83f, k);
            landT = 0f; flipping = false; flip = 0f;
        }
        void OnDashed()
        {
            sxv = syv = 0f; sx = 1.08f; sy = .94f; dashStretch = 1f;
            flipping = false; flip = 0f; dashGhostAt = 0f;
            var fx = FXManager.Get();
            Color c = eye != null && eye.Amount > 0.5f ? new Color(1f, 0.48f, 0.24f, 0.65f) : new Color(0.65f, 0.84f, 1f, 0.66f);
            fx.SpawnSprite(fx.StreakSprite, fx.AddMat, player.Center - Vector2.right * player.facing * 0.48f,
                0f, 0.7f, 1.65f, 0.13f, c, -2, false, new Vector2(1.65f, 0.55f));
        }

        void ResetMotion()
        {
            bladeAngle = -115f; bladeVelocity = tuck = 0; winding = false;
            touchEyeT = -1f; nextTouchEye = idleT + 4f;
            hairAngle = hemAngle = hairVelocity = hemVelocity = 0f;
            flipping = false; flip = flipT = dashStretch = 0f;
            sx = sy = 1f; sxv = syv = runPhase = lastPhaseSign = 0f;
            landT = jumpT = 9f;
            aHipsY = hipHeight;
            aTorso = aHead = aArmF = aForeF = aArmB = aForeB = aLegF = aShinF = aLegB = aShinB = aBladeBlend = 0f;
            ApplyTransforms();
        }
        void OnSlid() { sx = 1.08f; sy = .93f; }
        void OnDamaged(float a) { sx = .9f; sy = 1.07f; }

        void LateUpdate()
        {
            if (player == null || visual == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) { ApplyTransforms(); return; }
            dt = Mathf.Min(dt, 0.05f);
            idleT += dt; landT += dt; jumpT += dt;

            if (combat == null || combat.phase != PlayerCombat.Phase.Windup) winding = false;
            tuck = flipping ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((flipT + dt/.40f))) : 0;
            Pose p = ComputePose(dt);

            float k = 1f - Mathf.Exp(-p.rate * dt);
            aTorso = Mathf.Lerp(aTorso, p.torso, k);
            aHead = Mathf.Lerp(aHead, p.head, k);
            aArmF = Mathf.Lerp(aArmF, p.armF, k);
            aForeF = Mathf.Lerp(aForeF, p.foreF, k);
            aArmB = Mathf.Lerp(aArmB, p.armB, k);
            aForeB = Mathf.Lerp(aForeB, p.foreB, k);
            aLegF = Mathf.Lerp(aLegF, p.legF, k);
            aShinF = Mathf.Lerp(aShinF, p.shinF, k);
            aLegB = Mathf.Lerp(aLegB, p.legB, k);
            aShinB = Mathf.Lerp(aShinB, p.shinB, k);
            // 以已插值的腿骨求支撑点。两脚交替时平滑取高，腾空阶段允许鞋底离地。
            if (player.Grounded && player.state == LocoState.Grounded && !player.Dead)
            {
                float l = FootDrop(aLegF,aShinF), r = FootDrop(aLegB,aShinB);
                float support = .5f * (l+r+Mathf.Sqrt((l-r)*(l-r)+.0009f));
                p.hipsY = Mathf.Lerp(support, Mathf.Max(support,.84f),p.flight);
                aHipsY = Mathf.Max(aHipsY,support);
            }
            aHipsY = Mathf.Lerp(aHipsY, p.hipsY, k);
            aBladeBlend = Mathf.Lerp(aBladeBlend, p.bladeBlend, 1f - Mathf.Exp(-30f * dt));

            // 挤压拉伸弹簧
            sx = Mathf.SmoothDamp(sx, 1f, ref sxv, 0.09f, Mathf.Infinity, dt);
            sy = Mathf.SmoothDamp(sy, 1f, ref syv, 0.09f, Mathf.Infinity, dt);
            dashStretch = Mathf.MoveTowards(dashStretch, 0f, dt * 4f);

            // 二段跳翻滚
            if (flipping)
            {
                flipT += dt / 0.40f;
                flip = 360f * Mathf.SmoothStep(0f, 1f, flipT);
                if (flipT >= 1f || player.Grounded) { flipping = false; flip = 0f; }
            }

            // 刀尖保留惯性，跨越 ±180° 时沿当前角度连续转动。
            float carried = -115f + .21f*aArmF + 3f*Mathf.Sin(idleT*2.2f);
            float edge = -aTorso + aArmF + aForeF + 8f;
            float desired = Mathf.LerpAngle(bladeAngle,carried,1-aBladeBlend);
            desired += Mathf.DeltaAngle(bladeAngle,edge)*aBladeBlend;
            bladeAngle = Mathf.SmoothDampAngle(bladeAngle,desired,ref bladeVelocity,
                aBladeBlend > .65f ? .018f : .065f, 3600f,dt);
            bladeAngle = Mathf.DeltaAngle(0,bladeAngle);
            ApplyTransforms();
            AnimateCostume(dt);
            UpdateEyeFx();
            UpdateBlink();
            if (player.state == LocoState.Dash && Time.time >= dashGhostAt)
            {
                PlayerAfterImage.Emit(player);
                dashGhostAt = Time.time + 0.045f;
            }
        }

        // ───────────────────── 姿势 ─────────────────────
        Pose ComputePose(float dt)
        {
            Pose p = new Pose();
            p.hipsY = hipHeight; p.rate = 22f; p.bladeBlend = 0f;
            float speed = Mathf.Abs(player.VelX);

            if (player.Dead) { DeathPose(ref p, dt); return p; }
            wasDead = false; deathT = 0f;

            bool attacking = combat != null && combat.Attacking;

            switch (player.state)
            {
                case LocoState.Grounded:
                    if (speed > 0.8f && !player.Frozen) RunPose(ref p, speed, dt);
                    else IdlePose(ref p, dt);
                    break;
                case LocoState.Air:
                    AirPose(ref p, dt);
                    break;
                case LocoState.Slide:
                    SlidePose(ref p);
                    break;
                case LocoState.Dash:
                    DashPose(ref p);
                    break;
                default:
                    IdlePose(ref p, dt);
                    break;
            }

            // 落地先屈膝承重，再跟回原有步态；战斗姿势保持优先。
            if (player.state == LocoState.Grounded && !attacking && !player.Frozen)
            {
                float land = landWeight * (1f - Mathf.SmoothStep(0f, 1f, landT / 0.22f));
                p.legF = Mathf.Lerp(p.legF, 26f, land); p.shinF = Mathf.Lerp(p.shinF, -57f, land);
                p.legB = Mathf.Lerp(p.legB, 20f, land); p.shinB = Mathf.Lerp(p.shinB, -55f, land);
                p.torso += 13f * land; p.head -= 7f * land;
            }
            else lastPhaseSign = 0f;
            if (speed <= 0.8f) lastPhaseSign = 0f;

            if (player.StaggerLeft > 0f && player.state != LocoState.Slide && player.state != LocoState.Dash) HurtPose(ref p);
            if (attacking && player.state != LocoState.Slide && player.state != LocoState.Dash) AttackPose(ref p);

            // 慧眼：微微抬头，反噬时低头捂眼的倾向
            if (eye != null && eye.Amount > 0.01f)
            {
                p.head -= 8f * eye.Amount;
                if (eye.IsBacklash) { p.head += 18f; p.torso += 6f; }
            }
            return p;
        }

        void RunPose(ref Pose p, float speed, float dt)
        {
            float stride = Mathf.Lerp(2.4f,4.42f,Mathf.SmoothStep(0,1,speed/9f));
            runPhase += (speed / stride) * Mathf.PI * 2f * dt;
            if (runPhase > Mathf.PI * 2f) runPhase -= Mathf.PI * 2f;
            float ph = runPhase;
            float f = Mathf.Clamp01(speed / 8f);              // 速度越高摆幅越大
            float amp = Mathf.Lerp(0.55f, 1f, f);

            float sF = Mathf.Sin(ph), sB = Mathf.Sin(ph + Mathf.PI);
            float cF = Mathf.Cos(ph), cB = Mathf.Cos(ph + Mathf.PI);
            // 后蹬、折膝、前送、着地。大腿先行，小腿延迟展开。
            float liftF = .5f + .5f*Mathf.Cos(ph+.34f);
            float liftB = 1f-liftF;
            p.legF = amp*(9f+48f*sF+5f*Mathf.Sin(2f*ph));
            p.legB = amp*(9f+48f*sB+5f*Mathf.Sin(2f*ph));
            p.shinF = -12f-amp*(95f*liftF*liftF + 11f*cF*cF);
            p.shinB = -12f-amp*(95f*liftB*liftB + 11f*cB*cB);
            float swing = Mathf.Sin(ph-.17f);
            p.armF = 6f-52f*amp*swing;
            p.armB = 6f+52f*amp*swing;
            p.foreF = 54f+amp*(17f*cF-9f*sF);
            p.foreB = 54f+amp*(17f*cB-9f*sB);
            p.torso = Mathf.Lerp(4f,16f,f)+2.4f*amp*Mathf.Sin(ph*2f-.6f);
            p.head = -p.torso*.61f + 1.5f*Mathf.Sin(ph*2f-1.1f);
            p.flight = f * (.5f-.5f*Mathf.Cos(2f*ph)) * Mathf.SmoothStep(0,1,landT/.2f);
            p.rate = 43f;

            // 脚步：前腿回收开始承重时落脚，每周期两次
            float tick = Mathf.Cos(ph-.54f);
            if (lastPhaseSign != 0f && Mathf.Sign(tick) != Mathf.Sign(lastPhaseSign) && player.Grounded) Footstep(speed);
            lastPhaseSign = tick;
        }

        void Footstep(float speed)
        {
            string s = player.SurfaceNow() == SurfaceKind.Stone ? "step_stone_" : player.SurfaceNow() == SurfaceKind.Water ? "step_water_" : "step_wood_";
            int n = s == "step_water_" ? 3 : 4;
            Sfx.Play(s + Random.Range(1, n + 1), Mathf.Lerp(0.35f, 0.7f, Mathf.Clamp01(speed / 9f)), 1f);
            FX.RunDust(player.transform.position, player.facing);
        }

        void IdlePose(ref Pose p, float dt)
        {
            float b = Mathf.Sin(idleT * 2.2f);
            p.legF = 6f; p.shinF = -8f; p.legB = -8f; p.shinB = -10f;
            p.armF = 10f + 2f * b; p.foreF = 24f; p.armB = 4f - 2f * b; p.foreB = 22f;
            p.torso = 3f + 1.2f * b; p.head = -1f + 1.5f * Mathf.Sin(idleT * 1.1f);
            p.hipsY = hipHeight - 0.012f + 0.006f * b;
            p.rate = 12f;
            // 每隔几秒下意识摸一下左眼
            if (touchEyeT < 0f && idleT > nextTouchEye) { touchEyeT = 0f; }
            if (touchEyeT >= 0f)
            {
                touchEyeT += dt;
                float k = Mathf.Sin(Mathf.Clamp01(touchEyeT / 1.1f) * Mathf.PI);
                p.armF = Mathf.Lerp(p.armF, 150f, k); p.foreF = Mathf.Lerp(p.foreF, 125f, k);
                p.head += 4f * k;
                if (touchEyeT > 1.1f) { touchEyeT = -1f; nextTouchEye = idleT + Random.Range(4f, 8f); }
            }
        }

        void AirPose(ref Pose p, float dt)
        {
            float vy = player.motor.velocity.y;
            float up = Mathf.Clamp01(vy / 12f);
            float down = Mathf.Clamp01(-vy / 18f);
            // 上升：前腿屈膝提起，后腿后蹬；下落：双腿伸展准备落地
            p.legF = Mathf.Lerp(30f, 58f, up);
            p.shinF = Mathf.Lerp(-30f, -92f, up);
            p.legB = Mathf.Lerp(-22f, -6f, up) - 14f * down;
            p.shinB = Mathf.Lerp(-30f, -62f, up);
            p.armF = Mathf.Lerp(70f, 110f, up);
            p.foreF = 26f;
            p.armB = Mathf.Lerp(-34f, -62f, up) - 10f * down;
            p.foreB = 30f;
            p.torso = Mathf.Lerp(8f, 5f, up) - 6f * down;
            p.head = -Mathf.Lerp(4f, 10f, up) + 4f * down;
            float push = 1f - Mathf.SmoothStep(0f, 1f, jumpT / 0.15f);
            p.legB -= 25f * push; p.shinB = Mathf.Lerp(p.shinB, -12f, push);
            p.torso += 6f * push;
            p.hipsY = hipHeight + 0.02f;
            p.rate = Mathf.Lerp(20f, 36f, push);
            if (flipping)
            {
                float fold = Mathf.SmoothStep(0,1,tuck*1.55f);
                p.legF = Mathf.Lerp(p.legF,78,fold); p.shinF = Mathf.Lerp(p.shinF,-116,fold);
                p.legB = Mathf.Lerp(p.legB,49,fold); p.shinB = Mathf.Lerp(p.shinB,-99,fold);
                p.armF = Mathf.Lerp(p.armF,64,fold); p.armB = Mathf.Lerp(p.armB,44,fold);
                p.foreF += 46*fold; p.foreB += 30*fold; p.torso += 17*fold; p.head += 15*fold;
                p.rate = 36f;
            }
        }

        void SlidePose(ref Pose p)
        {
            p.hipsY = 0.34f;
            p.torso = -72f; p.head = 62f;
            p.legF = 84f; p.shinF = -6f; p.legB = 34f; p.shinB = -92f;
            p.armF = 52f; p.foreF = 20f; p.armB = -34f; p.foreB = 40f;
            p.rate = 34f;
        }

        void DashPose(ref Pose p)
        {
            p.hipsY = hipHeight - 0.10f;
            p.torso = 40f; p.head = -26f;
            p.legF = -18f; p.shinF = -38f; p.legB = -44f; p.shinB = -64f;
            p.armF = -76f; p.foreF = 18f; p.armB = -62f; p.foreB = 22f;
            p.rate = 40f;
        }

        void HurtPose(ref Pose p)
        {
            p.torso = -22f; p.head = -18f;
            p.armF = 130f; p.foreF = 40f; p.armB = -52f; p.foreB = 30f;
            p.legF = 24f; p.legB = -26f; p.shinF = -30f; p.shinB = -40f;
            p.rate = 36f;
        }

        void DeathPose(ref Pose p, float dt)
        {
            if (!wasDead) { wasDead = true; deathT = 0f; }
            deathT += dt;
            float k = Mathf.Clamp01(deathT / 0.5f);
            p.hipsY = Mathf.Lerp(hipHeight, 0.30f, k * k);
            p.torso = Mathf.Lerp(0f, 42f, k);
            p.head = Mathf.Lerp(0f, 40f, k);
            p.legF = Mathf.Lerp(0f, 100f, k); p.shinF = Mathf.Lerp(0f, -118f, k);
            p.legB = Mathf.Lerp(0f, 60f, k); p.shinB = Mathf.Lerp(0f, -130f, k);
            p.armF = Mathf.Lerp(0f, 20f, k); p.foreF = Mathf.Lerp(20f, 6f, k);
            p.armB = Mathf.Lerp(0f, 8f, k); p.foreB = 10f;
            p.rate = 14f;
        }

        void AttackPose(ref Pose p)
        {
            int c = combat.comboIndex;
            float t = combat.PhaseDuration > 0f ? Mathf.Clamp01(combat.phaseT / combat.PhaseDuration) : 1f;
            float aStart, aEnd, fStart, fEnd, lean0, lean1, crouch;
            switch (c)
            {
                case 0: aStart = 205f; aEnd = 72f; fStart = 40f; fEnd = 8f; lean0 = -6f; lean1 = 18f; crouch = 0.03f; break;
                case 1: aStart = -72f; aEnd = 142f; fStart = 36f; fEnd = 6f; lean0 = 8f; lean1 = -4f; crouch = 0.0f; break;
                default: aStart = 238f; aEnd = 58f; fStart = 22f; fEnd = 4f; lean0 = -14f; lean1 = 26f; crouch = 0.11f; break;
            }
            float a, f, lean, bb = 1f;
            switch (combat.phase)
            {
                case PlayerCombat.Phase.Windup:
                    if (!winding) { startArm=aArmF; startFore=aForeF; startLean=aTorso; winding=true; }
                    float draw = Mathf.SmoothStep(0,1,t*1.32f);
                    a = Mathf.Lerp(startArm,aStart,draw); f = Mathf.Lerp(startFore,fStart,draw);
                    lean = Mathf.Lerp(startLean,lean0,draw); crouch *= draw; p.rate = 66f; bb = draw;
                    break;
                case PlayerCombat.Phase.Active:
                    float e = Mathf.SmoothStep(0,1,t*1.42f);
                    a = Mathf.Lerp(aStart, aEnd, e); f = Mathf.Lerp(fStart, fEnd, e); lean = Mathf.Lerp(lean0, lean1, e); p.rate = 90f;
                    break;
                default:
                    float settle = Mathf.SmoothStep(0,1,(t-.12f)/.88f);
                    float carry = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t*2f));
                    a = Mathf.Lerp(aEnd + Mathf.Sign(aEnd-aStart)*14*carry,p.armF,settle);
                    f = Mathf.Lerp(fEnd + 9*carry,p.foreF,settle);
                    lean = Mathf.Lerp(lean1,p.torso,settle); crouch *= 1-settle;
                    p.rate = 28f; bb = 1-settle;
                    break;
            }
            p.armF = a; p.foreF = f; p.torso = Mathf.Lerp(p.torso, lean, 0.9f);
            p.armB = Mathf.Lerp(p.armB, -40f + lean, .72f*bb);
            // 重劈时屈膝下蹲（地面状态下髋高由“落脚贴地”按腿的姿态自动算出）
            float w = Mathf.Clamp01(crouch / 0.11f);
            if (w > 0.01f)
            {
                p.legF = Mathf.Lerp(p.legF, 36f, w); p.shinF = Mathf.Lerp(p.shinF, -64f, w);
                p.legB = Mathf.Lerp(p.legB, -32f, w); p.shinB = Mathf.Lerp(p.shinB, -56f, w);
            }
            p.hipsY -= crouch;
            p.bladeBlend = bb;
            if (player.Grounded && player.mode == MoveMode.Arena)
            {
                p.legF = Mathf.Lerp(p.legF,Mathf.Max(p.legF,24),bb);
                p.legB = Mathf.Lerp(p.legB,Mathf.Min(p.legB,-30),bb);
                p.shinF = Mathf.Lerp(p.shinF,Mathf.Min(p.shinF,-22),bb);
                p.shinB = Mathf.Lerp(p.shinB,Mathf.Min(p.shinB,-26),bb);
            }
        }

        /// <summary>髋到鞋底的垂直距离（腿越直越大）。用于让最低的脚正好踩地。</summary>
        static float FootDrop(float legDeg, float shinDeg)
        {
            float a1 = legDeg * Mathf.Deg2Rad, a2 = (legDeg + shinDeg) * Mathf.Deg2Rad;
            return 0.41f * Mathf.Cos(a1) + 0.425f * Mathf.Cos(a2);
        }

        // ───────────────────── 应用到骨骼 ─────────────────────
        void ApplyTransforms()
        {
            if (hips == null) return;
            // 翻滚在髋部旋转；翻滚时整体略抬高
            float flipOffset = .09f * tuck;
            hips.localPosition = new Vector3(0f, aHipsY + flipOffset, 0f);
            hips.localRotation = Quaternion.Euler(0f, 0f, -flip);
            torso.localRotation = Quaternion.Euler(0f, 0f, -aTorso);
            head.localRotation = Quaternion.Euler(0f, 0f, -aHead);
            armF.localRotation = Quaternion.Euler(0f, 0f, aArmF);
            foreF.localRotation = Quaternion.Euler(0f, 0f, aForeF);
            armB.localRotation = Quaternion.Euler(0f, 0f, aArmB);
            foreB.localRotation = Quaternion.Euler(0f, 0f, aForeB);
            legF.localRotation = Quaternion.Euler(0f, 0f, aLegF);
            shinF.localRotation = Quaternion.Euler(0f, 0f, aShinF);
            legB.localRotation = Quaternion.Euler(0f, 0f, aLegB);
            shinB.localRotation = Quaternion.Euler(0f, 0f, aShinB);
            if (blade != null)
            {
                // 断刃平时反手握持：不论手臂怎么摆，刀尖始终指向身后偏上；出刀时与前臂同线
                float forearmWorld = -aTorso + aArmF + aForeF;
                blade.localRotation = Quaternion.Euler(0,0,bladeAngle - forearmWorld);
            }

            float face = player.facing;
            float stretchX = 1f + dashStretch * 0.12f;
            visual.localScale = new Vector3(face * sx * stretchX, sy, 1f);
        }

        void UpdateEyeFx()
        {
            float a = eye != null ? eye.Amount : 0f;
            bool bl = eye != null && eye.IsBacklash;
            eyeGrow = Mathf.MoveTowards(eyeGrow, a, Time.deltaTime * 3.2f);
            if (eyeGlow != null)
            {
                var c = eyeGlow.color; c.a = a * (bl ? (0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 24f)) : 1f); eyeGlow.color = c;
                // 朱砂瞳孔亮起时由小到大「燃」起来
                float gs = Mathf.Lerp(0.72f, 1.08f, eyeGrow);
                eyeGlow.transform.localScale = new Vector3(gs, gs, 1f);
            }
            if (eyePattern != null)
            {
                var c = eyePattern.color; c.a = Mathf.Clamp01(a * 0.9f); eyePattern.color = c;
                // 墨纹从眼周向外蔓延（0.45→1），反噬时再涨一圈
                float s = Mathf.Lerp(0.45f, 1f, eyeGrow) * (bl ? 1.35f : 1f);
                eyePattern.transform.localScale = Vector3.Lerp(eyePattern.transform.localScale, new Vector3(s, s, 1f), 0.25f);
            }
            if (bladeGlow != null)
            {
                var c = bladeGlow.color; c.a = a * 0.9f; bladeGlow.color = c;
            }
        }

        void UpdateBlink()
        {
            if (allRenderers == null) return;
            bool blink = player.HurtBlinking && !player.Dead;
            float al = 1f;
            if (blink) al = (Mathf.FloorToInt(Time.time * 16f) % 2 == 0) ? 0.35f : 1f;
            if (player.Dead) al = 1f;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null) continue;
                var c = r.color; c.a = al; r.color = c;
            }
        }

        public Vector2 ScarfAnchorWorld => scarfAnchor != null ? (Vector2)scarfAnchor.position : (Vector2)transform.position + Vector2.up * 1.3f;
    }
}
