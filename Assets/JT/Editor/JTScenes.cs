#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JT.EditorTools
{
    public static class JTScenes
    {
        const string SceneDir = "Assets/JT/Scenes/";

        [MenuItem("借瞳者/3 构建全部场景")]
        public static void Step3_Scenes()
        {
            try
            {
                SB.Init();
                var list = new List<string>();
                list.Add(BuildTitle());
                list.Add(BuildStory());
                list.Add(BuildAct1());
                list.Add(JTScenes2.BuildAct2());
                list.Add(JTScenes2.BuildAct3());
                EditorBuildSettings.scenes = list.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
                AssetDatabase.SaveAssets();
                Debug.Log("[JTBuilder] 场景完成: " + string.Join(", ", list.Select(Path.GetFileNameWithoutExtension)));
            }
            catch (Exception e) { Debug.LogError("[JTBuilder] Step3 失败: " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static string TryBuild(string type, string method)
        {
            var t = Type.GetType(type + ", Assembly-CSharp-Editor") ?? Type.GetType(type);
            if (t == null) return null;
            var m = t.GetMethod(method, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
            return m == null ? null : (string)m.Invoke(null, null);
        }

        public static Scene NewScene() { return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }
        public static string Save(Scene s, string name) { string p = SceneDir + name + ".unity"; Directory.CreateDirectory(SceneDir); EditorSceneManager.SaveScene(s, p); return p; }

        // ═════════ 标题 ═════════
        static string BuildTitle()
        {
            var sc = NewScene();
            var cam = new GameObject("Main Camera"); cam.tag = "MainCamera";
            var c = cam.AddComponent<Camera>(); c.orthographic = true; c.orthographicSize = 5; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.03f, 0.04f, 0.06f);
            cam.AddComponent<AudioListener>();
            var d = cam.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true;
            SB.BuildVolume();
            new GameObject("Title").AddComponent<TitleScreen>();
            return Save(sc, "Title");
        }

        // ═════════ 剧情幻灯 ═════════
        static string BuildStory()
        {
            var sc = NewScene();
            var cam = new GameObject("Main Camera"); cam.tag = "MainCamera";
            var c = cam.AddComponent<Camera>(); c.orthographic = true; c.orthographicSize = 5; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black;
            cam.AddComponent<AudioListener>();
            var d = cam.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true;
            new GameObject("Story").AddComponent<StoryScene>();
            return Save(sc, "Story");
        }

        // ═════════ 第一幕：钟楼 ═════════
        static string BuildAct1()
        {
            var sc = NewScene();
            var world = new GameObject("World").transform;
            var kit = new LevelKit(world);

            // —— 地形 ——
            kit.Ground(-30, 52);
            kit.Checkpoint(2f, true);
            kit.Hint(8, "按 <b>空格</b> 跳跃　（按住跳得更高，松手跳得矮）");
            kit.Hint(15, "按 <b>J</b> 或鼠标左键：劈开挡路的木箱");
            kit.Crate(26);
            kit.Shard(32, 0.7f); kit.Shard(35, 0.7f);
            kit.Hint(40, "前方断裂——靠近边缘按 <b>空格</b> 起跳");
            kit.ShardArc(53.0f, 55.6f, 3.0f, 3, 1.0f);

            kit.Ground(56.5f, 118);
            kit.Hint(62, "起雾了——障碍隐没在雾里，按住 <b>K</b> / 右键开<b>慧眼</b>才看得见", 4.2f);
            kit.FogZone(64f, 108f);          // 第一段雾：吊牌 ×2 + 木箱
            kit.Sign(72); kit.Shard(72, 0.5f);
            kit.Sign(82, "sign_hang2"); kit.Shard(82, 0.5f);
            kit.Crate(96);
            kit.Shard(99.5f, 2.6f);

            kit.Ground(123.5f, 200);
            kit.Unlock(134, true, false, false, "获得：二段跳");
            kit.Hint(136, "<b>在空中再按一次空格</b>：二段跳");
            kit.Shard(150, 0.7f); kit.Shard(153, 0.7f);
            kit.Hint(184, "宽缺口：起跳后在最高点再按一次空格");
            kit.ShardArc(203, 206, 5.0f, 2, 3.5f);

            kit.Ground(208.5f, 306);
            kit.Checkpoint(216f);
            kit.Unlock(226, false, true, true, "获得：冲刺闪避");
            kit.Hint(228, "<b>Shift</b> 冲刺：0.3 秒无敌。险险穿过危险物会获得「洞察」");
            kit.Gear(248, 1.0f); kit.Shard(240, 0.7f);
            kit.FogZone(252f, 304f);         // 第二段雾：齿轮 ×2 + 摆锤
            kit.Gear(264, 1.2f);
            kit.Gear(280, 0.9f);
            kit.Pendulum(297, 7.6f, 5.7f, 2.8f, 0.4f);

            kit.Ground(311.5f, 322);
            kit.Ground(327.5f, 337);
            kit.Beam(332.2f, 3.4f, 5f); kit.Shard(331, 4.2f); kit.Shard(334, 4.2f);
            kit.Ground(342.5f, 356);
            kit.Beam(346, 3.0f, 3f); kit.Beam(351.5f, 5.6f, 4f); kit.Firefly(351.5f, 6.6f);

            kit.Ground(361.5f, 460);
            kit.Hint(380, "雾墙挡路——按住 <b>K</b> / 鼠标右键：慧眼。真界里雾墙不存在（燃烧生命）");
            kit.Fog(392);
            kit.ShardArc(398, 404, 2.6f, 3, 0.8f);
            kit.FogZone(404f, 454f);         // 第三段雾：木箱 ×2 + 吊牌 + 齿轮
            kit.Crate(412); kit.Crate(418);
            kit.Sign(432);
            kit.Gear(446, 1.0f);
            kit.Hint(448, "断桥！按住 <b>慧眼</b>，被雾吃掉的桥会现形——松开就会坠落");
            kit.Bridge(460f, 480f);
            kit.Cue(455.5f, "eye", 3.1f);
            kit.ShardArc(465, 475, 2.4f, 3, 0.9f);

            kit.SuppressGapCue();
            kit.Ground(480, 570);
            kit.Checkpoint(500f);
            kit.Firefly(520, 1.3f);
            kit.Crate(512); kit.Sign(526); kit.Gear(540, 1.0f); kit.Sign(552); kit.Crate(562);
            kit.Shard(530, 0.5f); kit.Shard(556, 0.5f);

            kit.Ground(575.5f, 650);
            kit.Gear(590, 1.1f); kit.Crate(602); kit.Sign(612);
            kit.ShardArc(618, 624, 2.6f, 3, 0.8f);
            kit.Checkpoint(634f);
            kit.End(646);
            kit.KillZone(kit.minX, kit.maxX);

            // —— 背景 ——
            var bg = new GameObject("Background").transform;
            SB.Parallax("far", "bg_far_act1", bg, "BG_Far", 0, 0.12f, 0.1f, 3.2f, 13f);
            SB.Parallax("mid", "bg_mid_act1", bg, "BG_Mid", 0, 0.42f, 0.25f, 3.0f, 12.5f, new Color(1, 1, 1, 0.48f));
            SB.Parallax("top", "bg_top_act1", bg, "BG_Near", 0, 0.68f, 0.3f, 3.6f, 12.5f, new Color(1, 1, 1, 0.42f));
            SB.FogSprites(bg, 16, 70, 0.2f, 3.5f, new Color(0.7f, 0.8f, 0.92f, 0.10f), "Fog", 0.4f, 0.2f);
            SB.FogSprites(bg, 6, 70, -1.0f, 0.8f, new Color(0.7f, 0.8f, 0.92f, 0.16f), "Behind", 0.6f, 0.5f);

            // —— 玩家 / 相机 / 后处理 ——
            var player = SB.BuildPlayer();
            player.transform.position = new Vector3(0, 0.05f, 0);
            var rig = SB.BuildCamera(player);
            rig.clampX = true; rig.minX = kit.minX; rig.maxX = kit.maxX;
            var vol = SB.BuildVolume();
            var light = new GameObject("ActLighting").AddComponent<ActLighting>(); light.volume = vol;
            var fogGo = new GameObject("FogDirector");
            var fogDir = fogGo.AddComponent<FogDirector>(); fogDir.player = player;

            // —— 总控 ——
            var lmGo = new GameObject("LevelManager");
            var lm = lmGo.AddComponent<LevelManager>();
            lm.act = 1; lm.actTitle = "第一幕 · 钟楼"; lm.actSub = "子时　·　雾起";
            lm.nextScene = "Act2_MirrorStreet";
            lm.player = player; lm.cam = rig; lm.startPoint = kit.checkpoints[0].respawnPoint;
            lm.checkpoints = kit.checkpoints.ToArray();
            lm.levelStartX = 0; lm.levelEndX = 646;
            lm.musicStems = new[] { "mus_act1_bed", "mus_act1_rhythm", "mus_act1_melody" };
            lm.musicVolumes = new[] { 0.9f, 0f, 0.35f };
            lm.startDoubleJump = false; lm.startDash = false; lm.startAirDash = false;
            lm.introSpeaker = "守瞳人"; lm.introLine = "“钟摆还在晃，钟声却哑了……去吧，赶在天亮之前。”"; lm.introDelay = 3.3f; lm.introSeconds = 3.2f;
            ClockTowerArtPass.Apply(sc);
            return Save(sc, "Act1_ClockTower");
        }
    }
}
#endif
