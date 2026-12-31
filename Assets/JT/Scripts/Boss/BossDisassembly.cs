using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 无相解体演出（第三阶段击败后由 BossController.Die 启动）：
    ///   0.00–0.85  裂缝过载：定格慢镜、假黎明褪去、巨面震颤、裂缝烧红并溢出火星
    ///   0.85       裂颅：巨面沿竖裂锯齿一分为二，白热光柱 + 冲击波 + 瓷片四溅
    ///   0.93–1.4   崩解：冲击波自上而下扫过身体，二百余张面具与断臂、手掌如雨坠落，身躯带余烬边溶解
    ///   1.5–2.5    落定：断臂、手掌、巨面两半依次砸地扬尘、余震；原地露出空无一物的雾柱
    ///   2.1–6.6    余韵：落地未散的面具逐一带着余烬边溶解成金色光点升起；真黎明自地平线升起
    ///   6.60       回调 onFinished（BossController.OnDefeated → CompleteAct）
    /// 整段由真实时间驱动（不受慢动作 / 顿帧影响），在单个 Update 里推进物理与视觉。
    /// </summary>
    public class BossDisassembly : MonoBehaviour
    {
        const float GroundY = 0.04f;
        const float WallX = 16.1f;
        const float TSplit = 0.85f;
        const float TBody = 1.03f;
        const float TFreeze = 0.55f;
        const float FinishAt = 6.6f;

        // ───────── 碎片 ─────────
        class Frag
        {
            public GameObject go;
            public Transform tr;
            public SpriteRenderer sr;
            public Material mat;
            public Vector2 pos, vel;
            public float angle, angVel;
            public float hx, hy;        // 盒式碰撞半宽/半高（米，已含缩放）
            public float radius;        // 圆式碰撞半径（米）
            public bool circle;
            public bool big;
            public float gravity, bounce, drag;
            public float launchAt;
            public bool launched, resting, dead, firstImpact;
            public int bounces;
            public float disStart = -1f, disDur = 1f;
            public bool keep;
            public string tag;
            public float scale;
        }

        class Limb
        {
            public Transform tr;
            public int side, kind;     // kind 0 上臂 1 前臂 2 手掌
            public string spriteName;
            public float at;
            public bool broken;
        }

        class Mist
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 basePos;
            public Vector3 baseScale;
            public Color col;
            public float alpha, appear, rise, sway, phase, fadeStart, fadeAmt;
        }

        BossController boss;
        System.Action onFinished;
        System.Random rnd;
        readonly List<Frag> frags = new List<Frag>();
        readonly List<Mist> mists = new List<Mist>();
        readonly List<Limb> limbs = new List<Limb>();
        Transform fragRoot;
        Material dissolveBase;
        Material bodyMat;
        GameObject bodyGo;
        SpriteRenderer bodySr;
        Vector2 bodyOrigin;
        float startDawn;
        bool started, finished, headGone, splitDone;
        float t;
        int keepLeft = 18;
        float clackTimer, rumbleTimer, crackFxTimer, moteTimer;

        // 头部
        Transform headTr;
        SpriteRenderer crackSr, crackGlowSr;
        Vector3 headBaseLocal;
        Color crackBaseColor;
        // 背景红雾（随真黎明转金）
        SpriteRenderer[] fogSrs;
        Color[] fogBase;

        // ───────── 启动 ─────────
        public void Begin(BossController b, System.Action finished)
        {
            boss = b; onFinished = finished;
            rnd = new System.Random(20261215);
            fragRoot = new GameObject("BossDebris").transform;
            dissolveBase = FXManager.Get().DissolveMat;

            var player = boss.player != null ? boss.player : FindObjectOfType<PlayerController>();
            if (player != null)
            {
                boss.player = player;
                player.SetFacing(player.transform.position.x <= boss.transform.position.x ? 1 : -1);
            }

            // 头部
            headTr = boss.head;
            crackSr = boss.crack;
            if (headTr != null) headBaseLocal = headTr.localPosition;
            if (crackSr != null)
            {
                crackSr.enabled = true;   // 若恰在“闭目”弹幕中击杀，裂缝可能被关掉，这里恢复
                crackBaseColor = crackSr.color;
                // 裂缝的加色辉光副本：过载时越烧越亮
                var go = new GameObject("crackGlow");
                go.transform.SetParent(crackSr.transform.parent, false);
                go.transform.localPosition = crackSr.transform.localPosition;
                go.transform.localRotation = Quaternion.identity;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = crackSr.sprite; sr.sharedMaterial = FXManager.Get().AddMat;
                sr.sortingLayerName = crackSr.sortingLayerName; sr.sortingOrder = crackSr.sortingOrder + 1;
                sr.color = new Color(1f, 0.55f, 0.3f, 0f);
                crackGlowSr = sr;
            }

            // 身体
            if (boss.bodyVisual != null)
            {
                bodyGo = boss.bodyVisual.gameObject;
                bodySr = boss.bodyVisual.GetComponent<SpriteRenderer>();
                if (bodySr == null) bodySr = boss.bodyVisual.GetComponentInChildren<SpriteRenderer>();
            }
            bodyOrigin = bodySr != null ? (Vector2)bodySr.transform.position : (Vector2)boss.transform.position;
            if (bodySr != null && dissolveBase != null)
            {
                bodyMat = new Material(dissolveBase);
                bodyMat.SetFloat("_NoiseScale", 3.3f);
                bodyMat.SetFloat("_EdgeWidth", 0.13f);
                bodyMat.SetColor("_EdgeColor", new Color(1f, 0.56f, 0.22f, 1f));
                bodyMat.SetVector("_Seed", new Vector4(3.7f, 1.9f, 0f, 0f));
                bodyMat.SetFloat("_Dissolve", 0f);
            }

            // 断肢时间表
            for (int s = 0; s < 2; s++)
            {
                if (boss.armUp != null && s < boss.armUp.Length) limbs.Add(new Limb { tr = boss.armUp[s], side = s, kind = 0, spriteName = "boss_arm_up", at = 1.00f + R(0f, 0.04f) });
                if (boss.armLow != null && s < boss.armLow.Length) limbs.Add(new Limb { tr = boss.armLow[s], side = s, kind = 1, spriteName = "boss_arm_low", at = 1.08f + R(0f, 0.05f) });
                if (boss.hand != null && s < boss.hand.Length) limbs.Add(new Limb { tr = boss.hand[s], side = s, kind = 2, spriteName = "boss_hand", at = 1.17f + R(0f, 0.05f) });
            }

            SpawnBodyMasks();
            SetupMist();

            var fogRoot = GameObject.Find("FogRoot_Fog");
            if (fogRoot != null)
            {
                fogSrs = fogRoot.GetComponentsInChildren<SpriteRenderer>(true);
                fogBase = new Color[fogSrs.Length];
                for (int i = 0; i < fogSrs.Length; i++) fogBase[i] = fogSrs[i].color;
            }

            startDawn = Mathf.Max(InkEyeState.Dawn, 0.3f);
            InkEyeState.Sunrise = 0f;

            // 开场冲击
            Sfx.Play("boss_die");
            Sfx.Play("boss_voice_low", 0.55f, 0.74f);
            TimeFX.HitStop(0.06f);
            TimeFX.SlowMo(0.16f, 1.25f);
            ScreenFX.Flash(new Color(1f, 0.95f, 0.88f, 0.78f), 0.34f);
            ScreenFX.Invert(0.05f);
            CameraRig.Shake(1f);
            CameraRig.Punch(0.05f);
            if (AudioManager.I != null)
            {
                AudioManager.I.SetLayer("mus_boss_rhythm", 0f, 1.1f);
                AudioManager.I.SetLayer("mus_boss_chant", 0f, 0.8f);
                AudioManager.I.SetLayer("mus_boss_melody", 0f, 0.8f);
            }
            started = true;
        }

        float R(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
        static float SS(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

        static float MoundHalf(float y)
        {
            if (y <= 0f) return 4.2f;
            if (y < 2.2f) return Mathf.Lerp(4.2f, 3.6f, y / 2.2f);
            if (y < 4.6f) return Mathf.Lerp(3.6f, 2.6f, (y - 2.2f) / 2.4f);
            if (y < 6.6f) return Mathf.Lerp(2.6f, 1.5f, (y - 4.6f) / 2.0f);
            return Mathf.Lerp(1.5f, 0.3f, Mathf.Clamp01((y - 6.6f) / 0.8f));
        }

        // 与 make_boss.py 中巨面竖裂的折线一致（本地坐标，用于在没有头顶贴图时定位火星）
        static float CrackLocalX(float y)
        {
            if (y >= 1.9f) return 0f;
            if (y >= 1.1f) return Mathf.Lerp(0.06f, 0.0f, (y - 1.1f) / 0.8f);
            if (y >= 0.2f) return Mathf.Lerp(-0.08f, 0.06f, (y - 0.2f) / 0.9f);
            if (y >= -0.7f) return Mathf.Lerp(0.07f, -0.08f, (y + 0.7f) / 0.9f);
            if (y >= -1.5f) return Mathf.Lerp(-0.02f, 0.07f, (y + 1.5f) / 0.8f);
            return Mathf.Lerp(0f, -0.02f, Mathf.Clamp01((y + 1.95f) / 0.45f));
        }

        // ───────── 生成：碎片 ─────────
        Frag AddFrag(string spriteName, Vector2 centroid, float angleDeg, float scale, Color tint, float hx, float hy, bool circle, float radius,
                     string layer, int order, Vector2? centerLocal, float noiseScale, float edgeWidth, string tag, bool big)
        {
            var sp = boss.paintedParts?.Part(spriteName) ?? Art.Get(spriteName);
            if (sp == null) return null;
            Vector2 cl = centerLocal ?? (Vector2)sp.bounds.center;
            var root = new GameObject("df_" + spriteName);
            root.transform.SetParent(fragRoot, false);
            root.transform.localScale = Vector3.one * scale;
            var child = new GameObject("s");
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = -(Vector3)cl;
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingLayerName = layer; sr.sortingOrder = order; sr.color = tint;
            Material mat = null;
            if (dissolveBase != null)
            {
                mat = new Material(dissolveBase);
                mat.SetFloat("_NoiseScale", noiseScale);
                mat.SetFloat("_EdgeWidth", edgeWidth);
                mat.SetColor("_EdgeColor", new Color(1f, 0.55f, 0.22f, 1f));
                mat.SetVector("_Seed", new Vector4(R(0f, 30f), R(0f, 30f), 0f, 0f));
                mat.SetFloat("_Dissolve", 0f);
                sr.sharedMaterial = mat;
            }
            else sr.sharedMaterial = FXManager.Get().AlphaMat;
            var f = new Frag
            {
                go = root, tr = root.transform, sr = sr, mat = mat,
                pos = centroid, angle = angleDeg, hx = hx * scale, hy = hy * scale,
                circle = circle, radius = radius * scale, scale = scale, tag = tag, big = big
            };
            root.transform.position = new Vector3(centroid.x, centroid.y, 0f);
            root.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            frags.Add(f);
            return f;
        }

        Frag NewMask(Vector2 pos, float scale, Color tint, Vector2 vel, float angVel, float launchAt, bool startHidden)
        {
            bool fg = rnd.NextDouble() < 0.10;
            string layer = fg ? "FX" : "Enemy";
            int order = fg ? 1 + Mathf.Clamp(Mathf.RoundToInt((7.8f - pos.y) * 0.7f), 0, 6)
                           : 18 + Mathf.Clamp(Mathf.RoundToInt((7.8f - pos.y) * 2.3f), 0, 20);
            // 半径 0.5（未乘缩放）：略小于面具视觉半高，落地时微微下陷进尘里
            var f = AddFrag("mask_small", pos, R(0f, 360f), scale, tint, 0f, 0f, true, 0.5f, layer, order, null, R(4.2f, 6.5f), 0.22f, "mask", false);
            if (f == null) return null;
            f.launchAt = launchAt;
            if (startHidden) { f.go.SetActive(false); f.launched = false; }
            else f.launched = true;
            f.vel = vel; f.angVel = angVel; f.gravity = 17f; f.bounce = 0.34f; f.drag = 0.10f;
            f.disDur = R(0.75f, 1.1f);
            return f;
        }

        void SpawnBodyMasks()
        {
            const int n = 210;
            for (int i = 0; i < n; i++)
            {
                float y = 7.4f * Mathf.Pow(R(0f, 1f), 0.85f);
                float half = MoundHalf(y);
                float x = R(-1f, 1f) * half * 0.95f;
                float scale = R(0.46f, 1.12f);
                float tone = R(0f, 1f);
                Color tint = Color.Lerp(new Color(0.50f, 0.52f, 0.60f), new Color(1f, 0.99f, 0.96f), tone);
                float side = x >= 0f ? 1f : -1f;
                if (Mathf.Abs(x) < 0.25f) side = R(0f, 1f) < 0.5f ? -1f : 1f;
                float boost = R(0f, 1f) < 0.26f ? R(1.5f, 2.3f) : 1f;       // 一部分被冲击波甩得更远
                Vector2 vel = new Vector2(side * R(0.5f, 2.9f) * boost + R(-0.7f, 0.7f), R(-1.4f, 1.2f) + (y > 4.2f ? R(0f, 1.6f) : 0f));
                float launchAt = 0.93f + (7.4f - y) / 7.4f * 0.40f + R(0f, 0.10f);
                NewMask(bodyOrigin + new Vector2(x, y), scale, tint, vel, R(-1f, 1f) * R(140f, 560f), launchAt, true);
            }
        }

        // ───────── 生成：空雾 ─────────
        void AddMist(string sprite, Vector2 pos, float w, float h, float alpha, Color col, string layer, int order, float appear, float rise, float sway, float fadeStart, float fadeAmt)
        {
            var sp = Art.Get(sprite);
            if (sp == null) return;
            var go = new GameObject("dmist");
            go.transform.SetParent(fragRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sharedMaterial = FXManager.Get().AlphaMat;
            sr.sortingLayerName = layer; sr.sortingOrder = order;
            var c = col; c.a = 0f; sr.color = c;
            var sz = sp.bounds.size;
            var m = new Mist
            {
                tr = go.transform, sr = sr, basePos = pos, baseScale = new Vector3(w / sz.x, h / sz.y, 1f),
                col = col, alpha = alpha, appear = appear, rise = rise, sway = sway,
                phase = R(0f, 6.28f), fadeStart = fadeStart, fadeAmt = fadeAmt
            };
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = m.baseScale * 0.6f;
            mists.Add(m);
        }

        void SetupMist()
        {
            Color cool = new Color(0.80f, 0.86f, 0.96f, 1f);
            Color warm = new Color(0.93f, 0.88f, 0.82f, 1f);
            // 身躯原位：一根淡淡的高雾柱 + 十二个翻滚雾团
            AddMist("mist_a", bodyOrigin + new Vector2(0f, 4.8f), 6.2f, 11.5f, 0.16f, cool, "Enemy", 1, 0.95f, 0.10f, 0.30f, 6.0f, 0.25f);
            AddMist("mist_b", bodyOrigin + new Vector2(0.3f, 3.6f), 4.8f, 8.6f, 0.14f, cool, "Enemy", 1, 1.08f, 0.12f, 0.35f, 6.0f, 0.25f);
            for (int i = 0; i < 12; i++)
            {
                AddMist(i % 2 == 0 ? "mist_a" : "mist_b", bodyOrigin + new Vector2(R(-2.5f, 2.5f), R(1.0f, 6.6f)),
                    R(4.0f, 6.6f), R(2.8f, 4.6f), R(0.15f, 0.25f), cool, "Enemy", 2, 1.0f + R(0f, 0.45f), R(0.10f, 0.34f), R(0.2f, 0.55f), R(5.5f, 6.1f), 0.32f);
            }
            // 前景薄雾（压在角色与部分碎片之前）
            for (int i = 0; i < 4; i++)
            {
                AddMist(i % 2 == 0 ? "mist_b" : "mist_a", new Vector2(R(-8f, 8f), R(0.3f, 2.2f)),
                    R(4.5f, 7.5f), R(1.5f, 2.5f), R(0.07f, 0.115f), warm, "FX", 7, 1.6f + R(0f, 0.9f), R(0.12f, 0.3f), R(0.4f, 0.8f), 5.4f, 0.5f);
            }
        }

        // ───────── 事件：裂颅 ─────────
        void SplitHead()
        {
            splitDone = true; headGone = true;
            Vector2 hp = headTr != null ? (Vector2)headTr.position : (Vector2)boss.transform.position + new Vector2(0f, 8.7f);
            if (headTr != null) headTr.gameObject.SetActive(false);
            if (HUD.I != null) HUD.I.ShowBossBar(false);

            // 巨面两半
            Color paper = new Color(1f, 0.97f, 0.93f, 1f);
            var l = AddFrag("boss_head_l", hp, 0f, 1f, paper, 0.82f, 1.95f, false, 0f, "Enemy", 30, Vector2.zero, 3.6f, 0.16f, "head", true);
            var r = AddFrag("boss_head_r", hp, 0f, 1f, paper, 0.82f, 1.95f, false, 0f, "Enemy", 30, Vector2.zero, 3.6f, 0.16f, "head", true);
            if (l != null) { l.launched = true; l.vel = new Vector2(-4.7f, 2.5f); l.angVel = -132f; l.gravity = 17f; l.bounce = 0.20f; l.drag = 0.04f; l.disDur = 1.65f; }
            if (r != null) { r.launched = true; r.vel = new Vector2(4.7f, 2.5f); r.angVel = 132f; r.gravity = 17f; r.bounce = 0.20f; r.drag = 0.04f; r.disDur = 1.65f; }

            // 裂缝喷出的白热光柱 + 冲击波环
            var fx = FXManager.Get();
            if (fx != null)
            {
                fx.SpawnSprite(fx.SoftSprite, fx.AddMat, hp, 0f, 1f, 4.6f, 0.42f, new Color(1f, 0.92f, 0.76f, 1f), 1, false, new Vector2(0.42f, 1.9f), true);
                fx.SpawnSprite(fx.RingSprite, fx.AddMat, hp, 0f, 0.4f, 12f, 0.55f, new Color(1f, 0.72f, 0.42f, 0.95f), 2, false, null, true);
                fx.SpawnSprite(fx.RingSprite, fx.AddMat, hp, 0f, 0.3f, 6.5f, 0.32f, new Color(1f, 0.93f, 0.80f, 0.9f), 3, false, null, true);
            }
            FX.TrueHit(hp, 2.6f);
            FX.InkSplash(hp, Vector2.up, 1.6f);
            Sfx.Play("mask_break", 1f, 0.72f);
            Sfx.Play("ink_burst", 0.9f, 0.8f);
            ScreenFX.Flash(new Color(1f, 0.96f, 0.88f, 0.72f), 0.24f);
            CameraRig.Shake(1f);
            CameraRig.Punch(0.07f);

            // 瓷片四溅
            string[] shards = { "shard_a", "shard_b", "shard_c" };
            for (int i = 0; i < 18; i++)
            {
                float ang = R(-0.35f, Mathf.PI + 0.35f);
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float spd = R(5.0f, 12.5f);
                Vector2 pos = hp + new Vector2(R(-0.8f, 0.8f), R(-1.3f, 1.5f));
                float sc = R(0.42f, 0.98f);
                bool fg = i % 5 == 0;
                var f = AddFrag(shards[i % 3], pos, R(0f, 360f), sc, new Color(0.98f, 0.96f, 0.92f), 0f, 0f, true, 0.44f, fg ? "FX" : "Enemy", fg ? 2 + (i % 3) : 24 + (i % 8), null, 6f, 0.22f, "shard", false);
                if (f == null) continue;
                f.launched = true;
                f.vel = new Vector2(dir.x * spd, dir.y * spd + R(1.0f, 3.2f));
                f.angVel = R(-1f, 1f) * R(240f, 760f);
                f.gravity = 17f; f.bounce = 0.30f; f.drag = 0.08f;
                f.disDur = R(0.6f, 0.9f);
            }
        }

        // ───────── 事件：断肢 ─────────
        void BreakLimb(Limb lb)
        {
            lb.broken = true;
            var tr = lb.tr;
            if (tr == null) return;
            float side = lb.side == 0 ? -1f : 1f;
            Vector2 vel; float angVel, hx, hy, bounce;
            if (lb.kind == 0) { hx = 0.36f; hy = 2.42f; vel = new Vector2(side * R(0.4f, 1.4f), R(0.2f, 0.9f)); angVel = side * R(28f, 70f); bounce = 0.14f; }
            else if (lb.kind == 1) { hx = 0.32f; hy = 2.45f; vel = new Vector2(side * R(1.2f, 2.6f), R(-0.3f, 0.6f)); angVel = side * R(60f, 130f); bounce = 0.18f; }
            else { hx = 1.05f; hy = 1.15f; vel = new Vector2(side * R(1.8f, 3.6f), R(0.6f, 1.8f)); angVel = side * R(110f, 200f); bounce = 0.20f; }

            var sp = boss.paintedParts?.Part(lb.spriteName) ?? Art.Get(lb.spriteName);
            Vector2 centroid = tr.position;
            float ang = Mathf.DeltaAngle(0f, tr.eulerAngles.z);
            if (sp != null)
            {
                Vector2 cl = sp.bounds.center;
                centroid = tr.TransformPoint(new Vector3(cl.x, cl.y, 0f));
            }
            int order = lb.kind == 0 ? 13 : lb.kind == 1 ? 15 : 17;
            var f = AddFrag(lb.spriteName, centroid, ang, 1f, new Color(1f, 0.98f, 0.96f, 1f), hx, hy, false, 0f, "Enemy", order, null, 4.2f, 0.14f, lb.kind == 2 ? "hand" : "arm", true);
            if (f != null)
            {
                f.launched = true; f.vel = vel; f.angVel = angVel; f.gravity = 17f; f.bounce = bounce; f.drag = 0.06f;
                f.disDur = 1.35f;
            }
            tr.gameObject.SetActive(false);

            // 从断肢上剥落的面具
            int peel = lb.kind == 2 ? 7 : 15;
            float len = lb.kind == 0 ? 4.9f : lb.kind == 1 ? 5.0f : 2.0f;
            for (int i = 0; i < peel; i++)
            {
                Vector3 lp = lb.kind == 2 ? new Vector3(R(-1.2f, 1.2f), R(-1.9f, 0f), 0f) : new Vector3(R(-0.28f, 0.28f), R(-len, -0.15f), 0f);
                Vector3 wp = tr.TransformPoint(lp);
                float sc = R(0.42f, 0.92f);
                float tone = R(0f, 1f);
                Color tint = Color.Lerp(new Color(0.52f, 0.54f, 0.62f), new Color(1f, 0.99f, 0.96f), tone);
                Vector2 pv = vel * 0.55f + new Vector2(R(-2.0f, 2.0f) + side * R(0f, 1.2f), R(-0.4f, 2.4f));
                NewMask(wp, sc, tint, pv, R(-1f, 1f) * R(180f, 520f), 0f, false);
            }
            FX.InkSplash(centroid, Vector2.up, lb.kind == 2 ? 1.0f : 1.4f);
            if (lb.kind != 2) FX.Dust(centroid, 0.7f, false);
        }

        // ───────── 事件调度 ─────────
        bool evCamera, evFreeze, evBody, evRain, evMusic, evSubtitle, evSubtitle2;

        void TickEvents(float now)
        {
            if (!evCamera && now >= 0.12f)
            {
                evCamera = true;
                if (CameraRig.Current != null) CameraRig.Current.SetFixed(new Vector2(0f, 4.15f), 7.9f);
            }
            if (!evFreeze && now >= TFreeze)
            {
                evFreeze = true;
                var p = boss.player;
                if (p != null && !p.Dead)
                {
                    if (p.combat != null) p.combat.CancelAttack();
                    p.Freeze(true);
                    if (p.eye != null)
                    {
                        p.eye.inputEnabled = false;
                        if (p.eye.IsOpen) p.eye.Close(false);
                    }
                }
            }
            if (!splitDone && now >= TSplit) SplitHead();
            if (!evBody && now >= TBody - 0.03f)
            {
                evBody = true;
                if (bodySr != null && bodyMat != null) bodySr.sharedMaterial = bodyMat;
            }
            if (!evRain && now >= 0.96f)
            {
                evRain = true;
                Sfx.Play("boss_mask_rain", 0.8f, 0.95f);
                CameraRig.Shake(0.55f);
                FX.Dust(bodyOrigin + new Vector2(0f, 0.4f), 2.2f, false);
                FX.InkSplash(bodyOrigin + new Vector2(0f, 4.2f), Vector2.up, 1.8f);
            }
            if (!evMusic && now >= 2.3f)
            {
                evMusic = true;
                if (AudioManager.I != null) AudioManager.I.SetLayer("mus_boss_bed", 0f, 3.0f);
                Sfx.SetLoop("amb_wind_arena", 0.46f, 2.5f);
            }
            if (!evSubtitle && now >= 2.55f)
            {
                evSubtitle = true;
                HUD.Subtitle("所有面具同时落地，露出里面空无一物的雾。", "", 3.0f);
            }
            if (!evSubtitle2 && now >= 5.55f)
            {
                evSubtitle2 = true;      // 真黎明升至最亮时收束的一句
                HUD.Subtitle("天，亮了。", "", 2.2f);
            }
            for (int i = 0; i < limbs.Count; i++)
            {
                var lb = limbs[i];
                if (!lb.broken && now >= lb.at) BreakLimb(lb);
            }
        }

        // ───────── 物理步进 ─────────
        void TickSim(float dt)
        {
            if (clackTimer > 0f) clackTimer -= dt;
            for (int i = 0; i < frags.Count; i++)
            {
                var f = frags[i];
                if (f.dead) continue;
                if (!f.launched)
                {
                    if (t >= f.launchAt) { f.launched = true; f.go.SetActive(true); }
                    else continue;
                }
                StepFrag(f, dt);
            }
        }

        void StepFrag(Frag f, float dt)
        {
            // 溶解
            if (f.disStart >= 0f && t >= f.disStart)
            {
                float k = Mathf.Clamp01((t - f.disStart) / f.disDur);
                if (f.mat != null) f.mat.SetFloat("_Dissolve", k);
                else { var c = f.sr.color; c.a = 1f - k; f.sr.color = c; }
                if (k >= 1f) { KillFrag(f); return; }
            }
            if (f.resting) return;

            f.vel.y -= f.gravity * dt;
            if (f.drag > 0f) f.vel /= 1f + f.drag * dt;
            f.pos += f.vel * dt;
            f.angle += f.angVel * dt;

            // 侧墙（只拦大件与飞出很远的碎片）
            if (f.pos.x < -WallX + f.hx) { f.pos.x = -WallX + f.hx; if (f.vel.x < 0f) f.vel.x = -f.vel.x * 0.35f; }
            else if (f.pos.x > WallX - f.hx) { f.pos.x = WallX - f.hx; if (f.vel.x > 0f) f.vel.x = -f.vel.x * 0.35f; }

            // 地面
            float rad = f.angle * Mathf.Deg2Rad;
            float ext = f.circle ? f.radius : (Mathf.Abs(Mathf.Sin(rad)) * f.hx + Mathf.Abs(Mathf.Cos(rad)) * f.hy);
            if (f.pos.y - ext <= GroundY)
            {
                f.pos.y = GroundY + ext;
                if (f.vel.y < 0f)
                {
                    float impact = -f.vel.y;
                    if (impact > (f.big ? 1.3f : 1.6f) && f.bounces < 4)
                    {
                        f.vel.y = impact * f.bounce;
                        f.bounces++;
                        f.vel.x *= 0.82f;
                        f.angVel *= 0.72f;
                        if (!f.firstImpact) { f.firstImpact = true; OnLanded(f, impact); }
                        else if (f.big && impact > 2.2f) OnLanded(f, impact * 0.45f);
                    }
                    else
                    {
                        f.vel.y = 0f;
                        if (!f.firstImpact) { f.firstImpact = true; OnLanded(f, impact); }
                        f.vel.x = Mathf.MoveTowards(f.vel.x, 0f, f.gravity * 1.15f * dt);
                        f.angVel = Mathf.MoveTowards(f.angVel, 0f, (f.big ? 240f : 700f) * dt);
                        if (Mathf.Abs(f.vel.x) < 0.08f && Mathf.Abs(f.angVel) < 12f)
                        {
                            f.vel.x = 0f; f.angVel = 0f; f.resting = true;
                            OnRest(f);
                        }
                    }
                }
            }
            f.tr.position = new Vector3(f.pos.x, f.pos.y, 0f);
            f.tr.rotation = Quaternion.Euler(0f, 0f, f.angle);
        }

        string ShardName(int i)
        {
            int k = (i + rnd.Next(0, 3)) % 3;
            return k == 0 ? "shard_a" : k == 1 ? "shard_b" : "shard_c";
        }

        void OnLanded(Frag f, float impact)
        {
            Vector2 p = f.pos;
            if (p.y > 3.2f) return;
            if (f.big)
            {
                float k = f.tag == "head" ? 1f : 0.72f;
                CameraRig.Shake(Mathf.Clamp(impact * 0.15f, 0.22f, 0.8f) * k);
                FX.Dust(new Vector2(p.x, 0.1f), 1.7f * k, false);
                FX.Dust(new Vector2(p.x + R(-0.9f, 0.9f), 0.1f), 1.2f * k, false);
                // 砸地溅起的碎瓷（会真实弹跳、留在地面，而不是穿透地面）
                int nShard = f.tag == "head" ? 5 : 3;
                for (int i = 0; i < nShard; i++)
                {
                    float sc = R(0.28f, 0.52f);
                    bool fg = rnd.NextDouble() < 0.2;
                    string sn = ShardName(i);
                    var sf = AddFrag(sn, new Vector2(p.x + R(-0.8f, 0.8f), 0.3f + R(0f, 0.3f)), R(0f, 360f), sc, new Color(0.97f, 0.94f, 0.88f, 1f),
                        0f, 0f, true, 0.44f, fg ? "FX" : "Enemy", fg ? 3 : 26 + i, null, 6f, 0.22f, "shard", false);
                    if (sf == null) continue;
                    sf.launched = true;
                    sf.vel = new Vector2(R(-3.4f, 3.4f) + Mathf.Sign(p.x) * R(0f, 1.4f), R(2.6f, 5.6f));
                    sf.angVel = R(-1f, 1f) * R(200f, 600f);
                    sf.gravity = 17f; sf.bounce = 0.32f; sf.drag = 0.08f;
                    sf.disDur = R(0.6f, 0.9f);
                }
                if (f.tag == "head")
                {
                    Sfx.PlayAt("boss_slam", new Vector2(p.x, 0f), 0.9f, 1.08f);
                    Sfx.PlayAt("mask_break", new Vector2(p.x, 0f), 0.8f, 0.66f);
                }
                else Sfx.PlayAt("boss_mask_fall", new Vector2(p.x, 0f), 0.7f, 0.62f);
            }
            else if (clackTimer <= 0f && impact > 1.1f)
            {
                clackTimer = 0.045f;
                Sfx.PlayAt("boss_mask_fall", new Vector2(p.x, 0f), Mathf.Clamp(0.09f + impact * 0.028f, 0.07f, 0.26f), R(0.75f, 1.4f));
                if (R(0f, 1f) < 0.42f) FX.Dust(new Vector2(p.x, 0.1f), 0.32f, false);
            }
        }

        void OnRest(Frag f)
        {
            // 留十几张面具一直散落在地面（幕落前不溶解），其余在真黎明里依次化光
            if (!f.big && f.tag == "mask" && keepLeft > 0 && Mathf.Abs(f.pos.x) < 8.5f && R(0f, 1f) < 0.16f)
            {
                f.keep = true; keepLeft--;
                return;
            }
            if (f.disStart >= 0f) return;
            if (f.big)
            {
                // 巨面两半留到真黎明里慢慢化光，一直框住雾柱；断臂与手掌先化
                if (f.tag == "head") f.disStart = Mathf.Max(t + 2.0f, 4.35f + R(0f, 0.35f));
                else f.disStart = Mathf.Max(t + 1.0f, 3.25f + R(0f, 0.45f));
            }
            else f.disStart = Mathf.Max(t + 0.3f, 3.0f + R(0f, 0.9f) + Mathf.Abs(f.pos.x) * 0.045f);
        }

        void KillFrag(Frag f)
        {
            f.dead = true;
            f.go.SetActive(false);
            if (f.mat != null) { Destroy(f.mat); f.mat = null; }
            // 化光：名字回到城里
            Color gold = new Color(1f, R(0.78f, 0.92f), R(0.45f, 0.66f), R(0.55f, 0.95f));
            if (f.big)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p = f.pos + new Vector2(R(-f.hx, f.hx), R(-f.hy * 0.5f, f.hy * 0.5f));
                    FX.Mote(p, new Vector2(R(-0.35f, 0.35f), R(0.6f, 1.5f)), gold, R(0.16f, 0.34f), R(1.6f, 2.6f));
                }
            }
            else FX.Mote(f.pos + Vector2.up * 0.25f, new Vector2(R(-0.3f, 0.3f), R(0.5f, 1.45f)), gold, R(0.10f, 0.26f), R(1.4f, 2.5f));
        }

        // ───────── 每帧视觉 ─────────
        void TickVisual(float dt)
        {
            // 假黎明褪去，真黎明升起
            InkEyeState.Dawn = startDawn * (1f - SS(0f, 0.9f, t));
            float sun = SS(1.25f, 6.05f, t);
            InkEyeState.Sunrise = sun;

            for (int i = 0; i < mists.Count; i++) UpdateMist(mists[i], sun);
            if (fogSrs != null)
            {
                for (int i = 0; i < fogSrs.Length; i++)
                {
                    if (fogSrs[i] == null) continue;
                    var g = new Color(1f, 0.76f, 0.48f, fogBase[i].a * 0.7f);
                    fogSrs[i].color = Color.Lerp(fogBase[i], g, sun);
                }
            }

            // 裂颅之前：巨面震颤、裂缝过载
            if (!headGone && headTr != null)
            {
                float k = Mathf.Clamp01(t / TSplit);
                float amp = 0.02f + k * k * 0.13f;
                float nx = (Mathf.PerlinNoise(t * 57f, 1.3f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(5.7f, t * 57f) - 0.5f) * 2f;
                headTr.localPosition = headBaseLocal + new Vector3(nx * amp, ny * amp * 0.75f + Mathf.Sin(t * 38f) * amp * 0.3f, 0f);
                headTr.localRotation = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t * 44f, 9.1f) - 0.5f) * 5f * k);
                if (bodyGo != null && bodyGo.activeSelf)
                {
                    float bx = (Mathf.PerlinNoise(t * 62f, 3.3f) - 0.5f) * 2f * amp * 0.5f;
                    bodyGo.transform.localPosition = new Vector3(bx, 0f, 0f);
                }
                if (crackSr != null)
                {
                    float flick = 0.82f + 0.18f * Mathf.Sin(t * 73f) + 0.08f * Mathf.Sin(t * 131f);
                    var c = Color.Lerp(new Color(1f, 0.40f, 0.24f, 1f), new Color(1f, 0.86f, 0.62f, 1f), k * k);
                    c.a = Mathf.Clamp01(crackBaseColor.a + k * 1.15f) * flick;
                    crackSr.color = c;
                }
                if (crackGlowSr != null)
                {
                    float ga = Mathf.Clamp01((t - 0.06f) / 0.5f) * (0.5f + 0.5f * k) * (0.75f + 0.25f * Mathf.Sin(t * 67f));
                    crackGlowSr.color = new Color(1f, 0.55f, 0.30f, ga * 0.85f);
                    crackGlowSr.transform.localScale = Vector3.one * (1f + 0.10f * k + 0.05f * Mathf.Sin(t * 88f));
                }
                if (t > 0.05f && t < TSplit)
                {
                    crackFxTimer -= dt;
                    int guard = 0;
                    while (crackFxTimer <= 0f && guard++ < 4)
                    {
                        crackFxTimer += R(0.035f, 0.075f);
                        float ly = R(-1.5f, 1.5f);
                        Vector2 p = headTr.TransformPoint(new Vector3(CrackLocalX(ly), ly, 0f));
                        FX.Mote(p, new Vector2(R(-0.9f, 0.9f), R(0.9f, 3.0f)), new Color(1f, R(0.55f, 0.8f), 0.35f, 0.95f), R(0.08f, 0.22f), R(0.25f, 0.55f));
                        if (R(0f, 1f) < 0.22f) FX.Sparks(p, true, 0.42f);
                    }
                }
            }

            // 身躯溶解
            if (bodySr != null && bodyGo != null && bodyGo.activeSelf)
            {
                float bk = Mathf.Clamp01((t - TBody) / 0.85f);
                if (bodyMat != null) bodyMat.SetFloat("_Dissolve", bk);
                else { var c = bodySr.color; c.a = 1f - bk; bodySr.color = c; }
                if (bk >= 1f) bodyGo.SetActive(false);
            }

            // 崩解期余震
            if (t > 0.95f && t < 2.4f)
            {
                rumbleTimer -= dt;
                if (rumbleTimer <= 0f) { rumbleTimer = R(0.12f, 0.2f); CameraRig.Shake(R(0.06f, 0.16f)); }
            }

            // 升起的金色光点
            if (t > 2.1f)
            {
                moteTimer -= dt;
                int guard = 0;
                while (moteTimer <= 0f && guard++ < 4)
                {
                    moteTimer += R(0.05f, 0.12f) * Mathf.Lerp(1f, 0.7f, sun);
                    Vector2 p = new Vector2(R(-12f, 12f), R(0.05f, 0.6f));
                    Color c = Color.Lerp(new Color(1f, 0.78f, 0.42f, 1f), new Color(1f, 0.9f, 0.66f, 1f), R(0f, 1f));
                    c.a = R(0.45f, 0.9f);
                    FX.Mote(p, new Vector2(R(-0.3f, 0.3f), R(0.45f, 1.35f)), c, R(0.08f, 0.26f), R(1.6f, 3.2f));
                }
            }
        }

        void UpdateMist(Mist m, float sun)
        {
            float k = SS(0f, 1f, Mathf.Clamp01((t - m.appear) / 0.85f));
            float outK = 1f - m.fadeAmt * SS(m.fadeStart, m.fadeStart + 2.6f, t);
            float a = m.alpha * k * outK * (0.86f + 0.14f * Mathf.Sin(t * 0.9f + m.phase));
            var c = Color.Lerp(m.col, new Color(1f, 0.92f, 0.80f, 1f), sun * 0.4f);
            c.a = Mathf.Clamp01(a); m.sr.color = c;
            float px = m.basePos.x + Mathf.Sin(t * 0.55f + m.phase) * m.sway + Mathf.Sin(t * 0.23f + m.phase * 2f) * m.sway * 0.4f;
            float py = m.basePos.y + (t - m.appear) * m.rise;
            m.tr.position = new Vector3(px, py, 0f);
            float sc = Mathf.Lerp(0.62f, 1.06f, k) * (1f + 0.05f * Mathf.Sin(t * 0.7f + m.phase * 1.7f));
            m.tr.localScale = new Vector3(m.baseScale.x * sc, m.baseScale.y * sc, 1f);
        }

        void Update()
        {
            if (!started) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            int steps = dt > 0.028f ? 2 : 1;
            float sdt = dt / steps;
            for (int s = 0; s < steps; s++)
            {
                t += sdt;
                TickEvents(t);
                TickSim(sdt);
            }
            TickVisual(dt);
            if (!finished && t >= FinishAt)
            {
                finished = true;
                onFinished?.Invoke();
            }
        }

        void OnDestroy()
        {
            if (InkEyeState.Sunrise > 0f) { InkEyeState.Sunrise = 0f; InkEyeState.Dawn = 0f; }
            for (int i = 0; i < frags.Count; i++) if (frags[i].mat != null) Destroy(frags[i].mat);
            if (bodyMat != null) Destroy(bodyMat);
        }

        /// <summary>测试/日志用：当前演出状态快照。</summary>
        public string DebugState()
        {
            int active = 0, resting = 0, dead = 0;
            for (int i = 0; i < frags.Count; i++)
            {
                var f = frags[i];
                if (f.dead) dead++;
                else if (f.launched && !f.resting) active++;
                else if (f.resting) resting++;
            }
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "t={0:F2} frags={1} air={2} rest={3} dead={4} keepLeft={5} mist={6} split={7}", t, frags.Count, active, resting, dead, keepLeft, mists.Count, splitDone);
        }
    }
}
