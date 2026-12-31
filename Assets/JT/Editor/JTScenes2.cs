#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JT.EditorTools
{
    /// <summary>第二幕（镜街）与第三幕（无相之庭）的场景构建。</summary>
    public static class JTScenes2
    {
        static void Common(LevelKit kit, string farSprite, string midSprite, string topSprite, Color fog)
        {
            var bg = new GameObject("Background").transform;
            SB.Parallax("far", farSprite, bg, "BG_Far", 0, 0.12f, 0.1f, 3.2f, 13f);
            SB.Parallax("mid", midSprite, bg, "BG_Mid", 0, 0.42f, 0.25f, 3.0f, 12.5f, new Color(1, 1, 1, 0.55f));
            SB.Parallax("top", topSprite, bg, "BG_Near", 0, 0.68f, 0.3f, 3.2f, 12.5f, new Color(1, 1, 1, 0.5f));
            SB.FogSprites(bg, 18, 70, 0.2f, 3.5f, fog, "Fog", 0.5f, 0.2f);
            SB.FogSprites(bg, 8, 70, -1.0f, 0.8f, new Color(fog.r, fog.g, fog.b, 0.18f), "Behind", 0.7f, 0.5f);
        }

        // ═════════ 第二幕：镜街 ═════════
        public static string BuildAct2()
        {
            var sc = JTScenes.NewScene();
            var world = new GameObject("World").transform;
            var kit = new LevelKit(world);
            kit.Ground(-30, 70, 0, true);
            kit.Checkpoint(2f, true);
            kit.Hint(10, "镜街：雾更浓了——障碍隐没，按 <b>K</b> / 右键开<b>慧眼</b>才现形", 4.2f);
            kit.Lantern(6, 5.5f, "lantern_cyan"); kit.Lantern(40, 5.2f); kit.Lantern(60, 5.6f, "lantern_cyan");
            kit.Sign(24, "sign_hang2"); kit.Shard(24, 0.5f);
            kit.FogZone(30f, 62f);           // 雾一：木箱 + 齿轮
            kit.Crate(38); kit.Shard(46, 0.7f); kit.Gear(54, 1.0f);
            kit.Ground(75.5f, 150, 0, true);
            kit.FogZone(82f, 124f);          // 雾二：吊牌 + 木箱 ×2 + 吊牌
            kit.Sign(88); kit.Crate(100); kit.Crate(105); kit.Sign(118, "sign_hang2"); kit.Shard(118, 0.5f);
            kit.Hint(124, "雾墙加断桥：按住 K / 右键，睁着眼穿过去", 3f);
            kit.Fog(132); kit.ShardArc(138, 144, 2.6f, 3, 0.8f);
            kit.Ground(155.5f, 235, 0, true);
            kit.FogZone(160f, 214f);         // 雾三：齿轮 ×2 + 摆锤
            kit.Gear(170, 1.0f); kit.Gear(186, 1.2f); kit.Pendulum(204, 7.6f, 5.7f, 2.6f, 0.2f);
            kit.Shard(215, 0.7f); kit.Firefly(222, 1.2f);
            kit.Hint(228, "断桥：按住慧眼——倒影里先出现的路，才是真的路", 3f);
            kit.Bridge(235f, 262f);
            kit.Cue(231f, "eye", 3.6f); kit.SuppressGapCue();
            kit.ShardArc(240, 257, 2.4f, 4, 0.9f);
            kit.Ground(262, 360, 0, true);
            kit.Checkpoint(285f);
            kit.FogZone(292f, 334f);         // 雾四：齿轮 + 吊牌 + 木箱
            kit.Gear(300, 1.0f); kit.Sign(314); kit.Crate(326); kit.Fog(340);
            kit.Beam(318, 3.4f, 5f); kit.Shard(318, 4.2f);
            kit.Ground(365.5f, 450, 0, true);
            kit.FogZone(374f, 432f);         // 雾五：木箱 + 吊牌 + 齿轮 + 摆锤
            kit.Crate(380); kit.Sign(392); kit.Gear(406, 1.0f); kit.Pendulum(424, 7.6f, 5.7f, 2.6f, 1.0f);
            kit.Shard(436, 0.7f); kit.Shard(440, 0.7f);
            kit.Ground(455.5f, 560, 0, true);
            kit.Checkpoint(470f);
            kit.FogZone(480f, 518f);         // 雾六：木箱 + 吊牌 + 齿轮
            kit.Crate(486); kit.Sign(498); kit.Gear(512, 1.1f); kit.Fog(526);
            kit.ShardArc(536, 544, 2.6f, 3, 0.8f);
            kit.End(552); kit.KillZone(kit.minX, kit.maxX);

            Common(kit, "bg_far_act2", "bg_mid_act2", "bg_roof_act2", new Color(0.65f, 0.75f, 0.95f, 0.10f));
            var player = SB.BuildPlayer(); player.transform.position = new Vector3(0, 0.05f, 0);
            var rig = SB.BuildCamera(player); rig.clampX = true; rig.minX = kit.minX; rig.maxX = kit.maxX;
            var vol = SB.BuildVolume(); var light = new GameObject("ActLighting").AddComponent<ActLighting>(); light.volume = vol;
            var fogDir = new GameObject("FogDirector").AddComponent<FogDirector>(); fogDir.player = player;
            var lm = new GameObject("LevelManager").AddComponent<LevelManager>();
            lm.act = 2; lm.actTitle = "第二幕 · 镜街"; lm.actSub = "丑时　·　雾浓"; lm.nextScene = "Story";
            lm.player = player; lm.cam = rig; lm.startPoint = kit.checkpoints[0].respawnPoint; lm.checkpoints = kit.checkpoints.ToArray();
            lm.levelStartX = 0; lm.levelEndX = 552;
            lm.musicStems = new[] { "mus_act2_bed", "mus_act2_rhythm", "mus_act2_melody" }; lm.musicVolumes = new[] { 0.9f, 0f, 0.35f };
            lm.startDoubleJump = lm.startDash = lm.startAirDash = true;
            lm.introSpeaker = "守瞳人"; lm.introLine = "“镜街到了。水里的倒影，有时比岸上的路更诚实。”"; lm.introDelay = 3.2f; lm.introSeconds = 3.2f;
            return JTScenes.Save(sc, "Act2_MirrorStreet");
        }

        // ═════════ 第三幕：无相之庭 ═════════
        public static string BuildAct3()
        {
            var sc = JTScenes.NewScene();
            var world = new GameObject("World").transform;
            var kit = new LevelKit(world);
            kit.Ground(-22, 22, 0, true);
            kit.Checkpoint(-9f, true);
            for (int i = 0; i < 2; i++)
            {
                var wall = SB.Go("Wall", world, new Vector3(i == 0 ? -17f : 17f, 7f, 0), "Ground"); SB.Box(wall, new Vector2(1.5f, 16f), Vector2.zero, false);
            }
            kit.Shard(-14, 0.7f); kit.Shard(-12, 0.7f); kit.Shard(13, 0.7f); kit.Shard(15, 0.7f); kit.Shard(-15.5f, 3.5f); kit.Shard(15.5f, 3.5f);

            var bg = new GameObject("Background").transform;
            var arena = SB.Spr("arena", "bg_arena", bg, new Vector3(0, 6.5f, 0), "BG_Far", 0, new Color(1, 1, 1, 1), false, Vector3.one * 1.8f);
            SB.FogSprites(bg, 14, 60, 0.2f, 4f, new Color(0.9f, 0.4f, 0.35f, 0.10f), "Fog", 0.5f, 0.1f);

            // —— 无相 ——
            var bossGo = new GameObject("Boss"); var boss = bossGo.AddComponent<BossController>();
            var bodyT = SB.Spr("body", "boss_body", bossGo.transform, Vector3.zero, "Enemy", 0).transform;
            var headGo = SB.Go("head", bossGo.transform, new Vector3(0, 8.7f, 0));
            SB.Spr("v", "boss_head", headGo.transform, Vector3.zero, "Enemy", 3);
            var crack = SB.Spr("crack", "boss_crack", headGo.transform, Vector3.zero, "Enemy", 4, new Color(1, 1, 1, 0), true);
            var hh = SB.Go("hurt", headGo.transform, Vector3.zero, "BossHurt"); SB.Box(hh, new Vector2(2.8f, 4.2f), Vector2.zero, true);
            hh.AddComponent<BossHurtbox>().boss = boss; hh.GetComponent<BossHurtbox>().isHead = true;
            boss.head = headGo.transform; boss.crack = crack; boss.bodyVisual = bodyT;
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -3.3f : 3.3f;
                boss.shoulder[i] = SB.Go("shoulder" + i, bossGo.transform, new Vector3(sx, 6.3f, 0)).transform;
                boss.armUp[i] = SB.Spr("armUp" + i, "boss_arm_up", bossGo.transform, Vector3.zero, "Enemy", 5 + i).transform;
                boss.armLow[i] = SB.Spr("armLow" + i, "boss_arm_low", bossGo.transform, Vector3.zero, "Enemy", 6 + i).transform;
                var hand = SB.Spr("hand" + i, "boss_hand", bossGo.transform, Vector3.zero, "Enemy", 8);
                boss.hand[i] = hand.transform;
                boss.handWeakGlow[i] = SB.Spr("weak", "boss_hand_weak", hand.transform, Vector3.zero, "Enemy", 9, new Color(1, 1, 1, 0), true);
                var hb = SB.Go("hurt", hand.transform, new Vector3(0, -1.4f, 0), "BossHurt"); SB.Box(hb, new Vector2(3.0f, 2.8f), Vector2.zero, true);
                var bh = hb.AddComponent<BossHurtbox>(); bh.boss = boss; bh.side = i;
            }

            var player = SB.BuildPlayer(); player.transform.position = new Vector3(-9, 0.05f, 0);
            var rig = SB.BuildCamera(player, 9f); rig.mode = CameraRig.RigMode.Arena; rig.arenaSize = 9f; rig.arenaCenter = new Vector2(0, 5.6f);
            var vol = SB.BuildVolume(); var light = new GameObject("ActLighting").AddComponent<ActLighting>(); light.volume = vol;
            var lm = new GameObject("LevelManager").AddComponent<BossLevel>();
            lm.boss = boss;
            lm.act = 3; lm.actTitle = "第三幕 · 无相之庭"; lm.actSub = "卯时将至　·　雾锁重楼"; lm.nextScene = "Story";
            lm.player = player; lm.cam = rig; lm.startPoint = kit.checkpoints[0].respawnPoint; lm.checkpoints = kit.checkpoints.ToArray();
            lm.levelStartX = -10; lm.levelEndX = 10;
            lm.musicStems = new[] { "mus_boss_bed", "mus_boss_rhythm", "mus_boss_melody", "mus_boss_chant" }; lm.musicVolumes = new[] { 0.9f, 0.7f, 0f, 0f };
            lm.startDoubleJump = lm.startDash = lm.startAirDash = true;
            lm.introSpeaker = "澜"; lm.introLine = "“……汐，我来带你回家。”"; lm.introDelay = 0.6f; lm.introSeconds = 1.2f;
            return JTScenes.Save(sc, "Act3_Courtyard");
        }
    }
}
#endif
