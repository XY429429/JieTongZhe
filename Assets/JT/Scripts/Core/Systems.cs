using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>运行时创建的常驻系统：输入驱动、时间控制、音频、特效池。</summary>
    public static class JTBootstrap
    {
        static GameObject root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Ensure();
        }

        public static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("JT_Systems");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<InputDriver>();
            root.AddComponent<TimeFX>();
            root.AddComponent<AudioManager>();
            Physics2D.autoSyncTransforms = true;
            Physics2D.queriesStartInColliders = false;
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 1;
            Cursor.visible = true;
            JTSettings.Load();
            JTSettings.Apply();
        }
    }

    public static class JTLayers
    {
        public static int Ground, OneWay, Player, Hazard, Pickup, Enemy, Hittable, BossHurt, Trigger;
        public static int SolidMask, OneWayMask, HazardMask, PickupMask, EnemyMask, HittableMask, BossHurtMask;
        static bool init;

        public static void Init()
        {
            if (init) return;
            init = true;
            Ground = L("Ground"); OneWay = L("OneWay"); Player = L("Player"); Hazard = L("Hazard");
            Pickup = L("Pickup"); Enemy = L("Enemy"); Hittable = L("Hittable"); BossHurt = L("BossHurt"); Trigger = L("Trigger");
            SolidMask = M(Ground); OneWayMask = M(OneWay); HazardMask = M(Hazard); PickupMask = M(Pickup);
            EnemyMask = M(Enemy); HittableMask = M(Hittable); BossHurtMask = M(BossHurt);
        }
        static int L(string n) { int i = LayerMask.NameToLayer(n); return i < 0 ? 0 : i; }
        static int M(int layer) => 1 << layer;
    }

    /// <summary>玩家设置（音量、震屏、动态构图、难度…），PlayerPrefs 持久化。</summary>
    public static class JTSettings
    {
        public static float master = 0.9f, music = 0.8f, sfx = 1f;
        public static bool shake = true, dynamicCamera = true;
        public static Difficulty difficulty = Difficulty.Standard;
        public static int subtitleSize = 1; // 0 小 1 中 2 大
        public static event Action Changed;
        public static bool dirty;           // 有未落盘的改动：由 AudioManager 延时写入磁盘

        public static void Load()
        {
            master = PlayerPrefs.GetFloat("jt_master", 0.9f);
            music = PlayerPrefs.GetFloat("jt_music", 0.8f);
            sfx = PlayerPrefs.GetFloat("jt_sfx", 1f);
            shake = PlayerPrefs.GetInt("jt_shake", 1) == 1;
            dynamicCamera = PlayerPrefs.GetInt("jt_dyncam", 1) == 1;
            difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("jt_diff", 1), 0, 2);
            subtitleSize = Mathf.Clamp(PlayerPrefs.GetInt("jt_sub", 1), 0, 2);
            GameSession.difficulty = difficulty;
        }

        /// <summary>标记设置已改动（拖动滑条时每帧调用也不会频繁写盘）。</summary>
        public static void MarkDirty() { dirty = true; }

        public static void Save()
        {
            dirty = false;
            PlayerPrefs.SetFloat("jt_master", master);
            PlayerPrefs.SetFloat("jt_music", music);
            PlayerPrefs.SetFloat("jt_sfx", sfx);
            PlayerPrefs.SetInt("jt_shake", shake ? 1 : 0);
            PlayerPrefs.SetInt("jt_dyncam", dynamicCamera ? 1 : 0);
            PlayerPrefs.SetInt("jt_diff", (int)difficulty);
            PlayerPrefs.SetInt("jt_sub", subtitleSize);
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            AudioListener.volume = master;
            GameSession.difficulty = difficulty;
            Changed?.Invoke();
        }
    }

    /// <summary>单局流程状态（幕次、统计、跨幕携带的洞察/生命）。</summary>
    public static class GameSession
    {
        public static Difficulty difficulty = Difficulty.Standard;
        public static int act = 1;                 // 1 钟楼 2 镜街 3 无相之庭
        public static bool storyIntroSeen;
        public static bool assistedRun;            // 中途调低难度则不记 S
        public static string storyId = "";         // 要播放的剧情幻灯：intro/act2/act3/ending
        public static string storyNext = "";       // 幻灯结束后进入的场景
        public static int startCheckpoint;         // 章节选择：从第几个检查点开始

        // 跨幕携带
        public static float carryHp = -1f;
        public static int carryInsight;

        // 本幕统计
        public static int shards, shardsTotal;
        public static int perfectDodges;
        public static bool tookDamage;
        public static float actStartTime;
        public static float actTime;
        public static int deaths;
        public static float damageDealtToBoss;

        // 全程统计（结算评分用）
        public static int runShards, runShardsTotal, runPerfect;
        public static bool runNoHit = true;
        public static float runTime;
        public static float finalHp;
        public static readonly HashSet<string> collected = new HashSet<string>();

        public static void ResetRun()
        {
            act = 1; carryHp = -1f; carryInsight = 0;
            runShards = runShardsTotal = runPerfect = 0; runNoHit = true; runTime = 0f; finalHp = 0f;
            deaths = 0; collected.Clear(); assistedRun = false;
        }

        public static void BeginAct(int a)
        {
            act = a;
            shards = 0; shardsTotal = 0; perfectDodges = 0; tookDamage = false;
            actStartTime = Time.realtimeSinceStartup;
            damageDealtToBoss = 0f;
        }

        public static void EndAct()
        {
            actTime = Time.realtimeSinceStartup - actStartTime;
            runShards += shards; runShardsTotal += shardsTotal; runPerfect += perfectDodges;
            runTime += actTime;
            if (tookDamage) runNoHit = false;
        }

        /// <summary>S/A/B/C 评级：碎片率30 + 完美闪避25 + 剩余生命20 + 时间15 + 无伤10。</summary>
        public static (int score, string rank) Rate()
        {
            float shardRate = runShardsTotal > 0 ? Mathf.Clamp01((float)runShards / runShardsTotal) : 1f;
            float perfect = Mathf.Clamp01(runPerfect / 12f);
            float hp = Mathf.Clamp01(finalHp / 100f);
            float par = 600f; // 10 分钟为基准
            float time = Mathf.Clamp01(1.5f - runTime / par);
            float score = shardRate * 30f + perfect * 25f + hp * 20f + time * 15f + (runNoHit ? 10f : 0f);
            int s = Mathf.RoundToInt(score);
            string r = s >= 85 ? "S" : s >= 70 ? "A" : s >= 50 ? "B" : "C";
            if (r == "S" && (assistedRun || difficulty == Difficulty.Story)) r = "A";
            return (s, r);
        }
    }
}
