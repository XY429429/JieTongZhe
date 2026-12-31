#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JT.EditorTools
{
    /// <summary>关卡工具箱：用几行代码拼出一段跑酷，并自动生成机器人提示点（相当于策划案里的“路段预制件”工具）。</summary>
    public class LevelKit
    {
        public Transform root;
        public List<Checkpoint> checkpoints = new List<Checkpoint>();
        public float minX = 1e9f, maxX = -1e9f;
        float prevEnd = float.NaN; float prevY;
        public float botSpeed = 9.4f;
        public int shardCount;
        bool suppressNext;
        public void SuppressGapCue() { suppressNext = true; }

        public LevelKit(Transform r) { root = r; }

        void Track(float x0, float x1) { minX = Mathf.Min(minX, x0); maxX = Mathf.Max(maxX, x1); }

        public void Cue(float x, string action, float hold = 0.3f, float value = 0f)
        {
            var go = SB.Go("cue_" + action, root, new Vector3(x, 0, 0));
            var c = go.AddComponent<BotCue>(); c.action = action; c.hold = hold; c.value = value;
        }

        // ───── 地形 ─────
        public void Ground(float x0, float x1, float y = 0f, bool stone = false)
        {
            float len = x1 - x0; float cx = (x0 + x1) * 0.5f;
            var go = SB.Go("Ground", root, new Vector3(cx, y, 0), "Ground");
            SB.Box(go, new Vector2(len, 3f), new Vector2(0, -1.5f), false);
            go.AddComponent<SurfaceType>().kind = stone ? SurfaceKind.Stone : SurfaceKind.Wood;
            var body = SB.Spr("body", stone ? "ground_body_stone" : "ground_body", go.transform, new Vector3(0, -2.0f, 0), "Ground", 0);
            body.drawMode = SpriteDrawMode.Tiled; body.size = new Vector2(len, 3f); body.tileMode = SpriteTileMode.Continuous;
            var top = SB.Spr("top", stone ? "ground_stone" : "ground_plank", go.transform, new Vector3(0, -0.25f, 0), "Ground", 1);
            top.drawMode = SpriteDrawMode.Tiled; top.size = new Vector2(len, 0.5f); top.tileMode = SpriteTileMode.Continuous;
            Track(x0, x1);
            // 自动：与上一块之间有缺口 → 跳（宽缺口二段跳）
            if (!suppressNext && !float.IsNaN(prevEnd) && x0 > prevEnd + 0.5f && Mathf.Abs(y - prevY) < 0.1f)
            {
                float gap = x0 - prevEnd;
                float jx = prevEnd - 0.4f;
                Cue(jx, "jump", gap > 6.6f ? 0.22f : 0.45f);
                if (gap > 6.6f) Cue(jx + 0.33f * botSpeed + Mathf.Max(0f, (gap - 8.4f) * 0.1f), "jump2", 0.4f);
            }
            prevEnd = x1; prevY = y; suppressNext = false;
        }

        public void Beam(float x, float y, float w)
        {
            var go = SB.Go("Beam", root, new Vector3(x, y, 0), "OneWay");
            SB.Box(go, new Vector2(w, 0.3f), new Vector2(0, -0.15f), false);
            var sr = SB.Spr("v", "platform_beam", go.transform, new Vector3(0, -0.2f, 0), "Ground", 2);
            sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(w, 0.4f);
            Track(x - w / 2, x + w / 2);
        }

        public void Hidden(float x, float y, float w)
        {
            var go = SB.Go("HiddenPlank", root, new Vector3(x, y, 0), "OneWay");
            var col = SB.Box(go, new Vector2(w, 0.3f), new Vector2(0, -0.15f), false); col.enabled = false;
            var sr = SB.Spr("v", "hidden_plank", go.transform, Vector3.zero, "Props", 3);
            sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(w, 0.6f);
            var er = go.AddComponent<EyeRevealable>(); er.sprites = new[] { sr }; er.colliders = new Collider2D[] { col }; er.ghostAlpha = 0.14f;
            Track(x - w / 2, x + w / 2);
        }

        /// <summary>首尾相接的隐形桥面（只在慧眼下存在），覆盖整个缺口。</summary>
        public void Bridge(float x0, float x1)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 4f)); float w = (x1 - x0) / n;
            for (int i = 0; i < n; i++) Hidden(x0 + w * (i + 0.5f), 0f, w + 0.02f);
        }

        public void Shelf(float x, float y, float w, Vector2? amp = null, float phase = 0f)
        {
            var go = SB.Go("Shelf", root, new Vector3(x, y, 0), "OneWay");
            var col = SB.Box(go, new Vector2(w, 0.3f), new Vector2(0, -0.15f), false);
            var carrier = go.AddComponent<PlatformCarrier>();
            var vis = SB.Go("visual", go.transform, Vector3.zero);
            var sr = SB.Spr("v", "shelf", vis.transform, Vector3.zero, "Props", 2, null, false, new Vector3(w / 3.2f, 1f, 1f));
            var m = go.AddComponent<MovingShelf>(); m.carrier = carrier; m.col = col; m.visual = vis.transform; m.amplitude = amp ?? new Vector2(0, 1.0f); m.phase = phase;
            Track(x - w / 2, x + w / 2);
        }

        // ───── 障碍 ─────
        GameObject Hz(string name, Vector3 pos)
        {
            return SB.Go(name, root, pos);
        }

        public void Crate(float x, float y = 0f, bool cue = true)
        {
            var go = Hz("Crate", new Vector3(x, y, 0));
            var sr = SB.Spr("v", "crate", go.transform, Vector3.zero, "Props", 3, null, false, new Vector3(0.92f, 0.92f, 1));
            var touch = SB.Go("touch", go.transform, new Vector3(0, 0.55f, 0), "Hazard"); var tc = SB.Box(touch, new Vector2(1.0f, 1.0f), Vector2.zero, true);
            var hit = SB.Go("hit", go.transform, new Vector3(0, 0.55f, 0), "Hittable"); SB.Box(hit, new Vector2(1.3f, 1.2f), Vector2.zero, true);
            var hz = go.AddComponent<Hazard>();
            hz.kind = HazardKind.Crate; hz.damage = JTConfig.I.crateDamage; hz.slowTime = 0.4f; hz.breakable = true; hz.breaksOnTouch = true; hz.touchCollider = tc;
            hz.sprites = new[] { sr };
            go.AddComponent<FogHidden>();       // 迷雾中隐没，开慧眼才现形
            if (cue) Cue(x - 2.4f, "attack");
        }

        public void Sign(float x, string sprite = "sign_hang", bool cue = true)
        {
            var go = Hz("Sign", new Vector3(x, 0.85f, 0));
            var sr = SB.Spr("v", sprite, go.transform, Vector3.zero, "Props", 4);
            var touch = SB.Go("touch", go.transform, new Vector3(0, 0.63f, 0), "Hazard"); var tc = SB.Box(touch, new Vector2(1.7f, 0.8f), Vector2.zero, true);
            var hit = SB.Go("hit", go.transform, new Vector3(0, 0.63f, 0), "Hittable"); SB.Box(hit, new Vector2(1.9f, 1.0f), Vector2.zero, true);
            var hz = go.AddComponent<Hazard>();
            hz.kind = HazardKind.Sign; hz.damage = JTConfig.I.signDamage; hz.slowTime = 0.5f; hz.breakable = true; hz.breaksOnTouch = true; hz.touchCollider = tc;
            hz.debrisColor = new Color(0.3f, 0.23f, 0.17f); hz.sprites = new[] { sr };
            go.AddComponent<FogHidden>();       // 迷雾中隐没，开慧眼才现形
            if (cue) Cue(x - 1.9f, "slide");
        }

        public void Gear(float x, float yc, float r = 1.2f, bool cue = true)
        {
            var go = Hz("Gear", new Vector3(x, yc, 0));
            var sr = SB.Spr("v", "gear", go.transform, Vector3.zero, "Props", 5, null, false, Vector3.one * (r / 1.25f));
            var touch = SB.Go("touch", go.transform, Vector3.zero, "Hazard"); var tc = touch.AddComponent<CircleCollider2D>(); tc.radius = r * 0.88f; tc.isTrigger = true;
            var hit = SB.Go("hit", go.transform, Vector3.zero, "Hittable"); var hc = hit.AddComponent<CircleCollider2D>(); hc.radius = r * 1.0f; hc.isTrigger = true;
            var hz = go.AddComponent<Hazard>();
            hz.kind = HazardKind.Gear; hz.damage = JTConfig.I.gearDamage; hz.stoppable = true; hz.perfectDodgeable = true; hz.touchCollider = tc; hz.sprites = new[] { sr };
            var sp = sr.gameObject.AddComponent<SpinGear>(); sp.rpm = 36f; sp.hazard = hz;
            go.AddComponent<FogHidden>();       // 迷雾中隐没，开慧眼才现形
            if (cue) Cue(x - 2.6f, "dash");
        }

        public void Pendulum(float x, float pivotY, float len = 5.4f, float period = 2.8f, float phase = 0f, float amp = 46f, bool cue = true)
        {
            var go = Hz("Pendulum", new Vector3(x, pivotY, 0));
            var arm = SB.Go("arm", go.transform, Vector3.zero);
            SB.Spr("rod", "pendulum_rod", arm.transform, Vector3.zero, "Props", 4, null, false, new Vector3(1, len / 5.4f, 1));
            var bob = SB.Go("bob", arm.transform, new Vector3(0, -len, 0));
            SB.Spr("v", "pendulum_bob", bob.transform, Vector3.zero, "Props", 5);
            var touch = SB.Go("touch", bob.transform, Vector3.zero, "Hazard"); var tc = touch.AddComponent<CircleCollider2D>(); tc.radius = 0.7f; tc.isTrigger = true;
            var hz = go.AddComponent<Hazard>(); hz.kind = HazardKind.Pendulum; hz.damage = JTConfig.I.pendulumDamage; hz.perfectDodgeable = true; hz.touchCollider = tc;
            var pd = go.AddComponent<Pendulum>(); pd.arm = arm.transform; pd.amplitude = amp; pd.period = period; pd.phase = phase; pd.length = len; pd.hazard = hz; pd.bob = bob.transform;
            go.AddComponent<FogHidden>();       // 迷雾中隐没，开慧眼才现形（杆与锤一起淡出）
            Track(x - 5, x + 5);
            if (cue) Cue(x - 3.6f, "dash");
        }

        // ───── 迷雾区 ─────
        /// <summary>一段浓雾区 [x0, x1]：屏幕朦胧、区间内障碍隐没（见 FogHidden / FogDirector）。</summary>
        public void FogZone(float x0, float x1, float density = 1f, float ramp = 5f)
        {
            var go = SB.Go("FogZone", root, new Vector3((x0 + x1) * 0.5f, 0f, 0f));
            var z = go.AddComponent<FogZone>(); z.xMin = x0; z.xMax = x1; z.density = density; z.ramp = ramp;
        }

        public void Fog(float x, bool cue = true)
        {
            var go = Hz("FogWall", new Vector3(x, 0, 0));
            var sr = SB.Spr("v", "fogwall", go.transform, Vector3.zero, "Props", 6);
            var glow = SB.Spr("glow", "fogwall_glow", go.transform, Vector3.zero, "Props", 7, new Color(1, 1, 1, 0), true);
            var touch = SB.Go("touch", go.transform, new Vector3(0, 2.2f, 0), "Hazard"); var tc = SB.Box(touch, new Vector2(1.8f, 4.4f), Vector2.zero, true);
            var hz = go.AddComponent<Hazard>(); hz.kind = HazardKind.FogWall; hz.damage = JTConfig.I.fogWallDamage; hz.slowTime = 0.6f; hz.eyeNegates = true; hz.touchCollider = tc; hz.sprites = new[] { sr };
            var er = go.AddComponent<EyeRevealable>(); er.sprites = new[] { sr }; er.hideWhenOpen = true; er.ghostAlpha = 0.18f;
            var er2 = glow.gameObject.AddComponent<EyeRevealable>(); er2.sprites = new[] { glow }; er2.ghostAlpha = 0f;
            // 模拟倒影：地面线以下镜像一块竖向翻转的雾墙（水波扰动 + 模糊 + 越深越淡）；只在未开慧眼时可见
            var refl = SB.Spr("reflection", "fogwall", go.transform, new Vector3(0, -0.02f, 0), "Props", 5, new Color(0.86f, 0.93f, 1f, 0.80f), false, new Vector3(1.05f, -0.62f, 1f));
            if (SB.FogReflectMat != null) refl.sharedMaterial = SB.FogReflectMat;
            var fr = go.AddComponent<FogWallReflection>(); fr.refl = refl;
            Track(x - 2, x + 2);
            if (cue) Cue(x - 4.6f, "eye", 1.15f);
        }

        // ───── 拾取 / 检查点 / 触发 ─────
        public void Shard(float x, float y)
        {
            var go = SB.Go("Shard", root, new Vector3(x, y, 0), "Pickup");
            var c = go.AddComponent<CircleCollider2D>(); c.radius = 0.55f; c.isTrigger = true;
            var vis = SB.Go("visual", go.transform, Vector3.zero);
            SB.Spr("v", "shard", vis.transform, Vector3.zero, "Props", 8, null, false, Vector3.one * 0.9f);
            var glow = SB.Spr("glow", "glow_soft", go.transform, Vector3.zero, "Props", 7, new Color(0.6f, 0.85f, 1f, 0.6f), true, Vector3.one * 1.4f);
            var pk = go.AddComponent<Pickup>(); pk.kind = PickupKind.Shard; pk.id = "s" + (shardCount++); pk.visual = vis.transform; pk.glow = glow;
        }

        public void ShardArc(float x0, float x1, float apex, int n, float baseY = 0.6f)
        {
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0.5f : (float)i / (n - 1);
                Shard(Mathf.Lerp(x0, x1, t), baseY + (apex - baseY) * Mathf.Sin(t * Mathf.PI));
            }
        }

        public void Firefly(float x, float y)
        {
            var go = SB.Go("Firefly", root, new Vector3(x, y, 0), "Pickup");
            var c = go.AddComponent<CircleCollider2D>(); c.radius = 0.7f; c.isTrigger = true;
            var vis = SB.Go("visual", go.transform, Vector3.zero);
            SB.Spr("v", "firefly", vis.transform, Vector3.zero, "Props", 8, null, true, Vector3.one * 1.1f);
            var glow = SB.Spr("glow", "glow_soft", go.transform, Vector3.zero, "Props", 7, new Color(0.85f, 1f, 0.5f, 0.55f), true, Vector3.one * 2.2f);
            var pk = go.AddComponent<Pickup>(); pk.kind = PickupKind.Firefly; pk.visual = vis.transform; pk.glow = glow;
        }

        public Checkpoint Checkpoint(float x, bool start = false, float groundY = 0f)
        {
            var go = SB.Go("Checkpoint", root, new Vector3(x, groundY, 0));
            SB.Spr("post", "bell_post", go.transform, Vector3.zero, "Props", 2);
            var bell = SB.Go("bell", go.transform, new Vector3(0.55f, 2.62f, 0));
            SB.Spr("v", "bell_body", bell.transform, Vector3.zero, "Props", 3);
            var glow = SB.Spr("glow", "glow_soft", go.transform, new Vector3(0.55f, 1.9f, 0), "Props", 1, new Color(1f, 0.8f, 0.45f, 0.1f), true, Vector3.one * 3f);
            var trig = SB.Go("trigger", go.transform, new Vector3(0, 3f, 0), "Trigger"); SB.Box(trig, new Vector2(3f, 7f), Vector2.zero, true);
            var rp = SB.Go("respawn", go.transform, new Vector3(-0.5f, 0.05f, 0));
            var cp = go.AddComponent<Checkpoint>(); cp.respawnPoint = rp.transform; cp.bellVisual = bell.transform; cp.glow = glow; cp.isStart = start; cp.index = checkpoints.Count;
            checkpoints.Add(cp);
            return cp;
        }

        public void Hint(float x, string text, float seconds = 3.6f)
        {
            var go = SB.Go("Hint", root, new Vector3(x, 4f, 0), "Trigger"); SB.Box(go, new Vector2(1.5f, 18f), Vector2.zero, true);
            var h = go.AddComponent<HintTrigger>(); h.text = text; h.seconds = seconds;
        }

        public void Unlock(float x, bool dj, bool dash, bool air, string toast)
        {
            var go = SB.Go("Unlock", root, new Vector3(x, 4f, 0), "Trigger"); SB.Box(go, new Vector2(1.5f, 18f), Vector2.zero, true);
            var a = go.AddComponent<AbilityUnlock>(); a.doubleJump = dj; a.dash = dash; a.airDash = air; a.toast = toast;
        }

        public void End(float x)
        {
            var go = SB.Go("LevelEnd", root, new Vector3(x, 4f, 0), "Trigger"); SB.Box(go, new Vector2(3f, 20f), Vector2.zero, true);
            go.AddComponent<LevelEnd>();
        }

        public void KillZone(float x0, float x1, float y = -9f)
        {
            var go = SB.Go("KillZone", root, new Vector3((x0 + x1) / 2, y, 0), "Trigger");
            SB.Box(go, new Vector2(x1 - x0 + 80f, 6f), Vector2.zero, true);
            go.AddComponent<KillZone>();
        }

        public void Lantern(float x, float y, string sprite = "lantern_red")
        {
            var go = SB.Go("Lantern", root, new Vector3(x, y, 0));
            SB.Spr("v", sprite, go.transform, Vector3.zero, "Behind", 5);
            var c = sprite == "lantern_cyan" ? new Color(0.4f, 0.9f, 1f, 0.45f) : new Color(1f, 0.45f, 0.3f, 0.5f);
            var g = SB.Spr("glow", "glow_soft", go.transform, new Vector3(0, -0.6f, 0), "Behind", 4, c, true, Vector3.one * 2.6f);
            go.AddComponent<FlickerGlow>().sprites = new[] { g };
        }
    }
}
#endif
