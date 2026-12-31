using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JT
{


    /// <summary>
    /// 跑酷幕（钟楼、镜街）的总控：出生/检查点/死亡重开、HUD、音乐分层、幕标题、通关转场。
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager I;
        internal static PlayerController ResolvePlayer()
        {
            return I != null && I.player != null ? I.player : FindObjectOfType<PlayerController>();
        }

        [Header("幕信息")]
        public int act = 1;
        public string actTitle = "第一幕 · 钟楼";
        public string actSub = "子时";
        public string nextScene = "Act2_MirrorStreet";

        [Header("引用")]
        public PlayerController player;
        public CameraRig cam;
        public Transform startPoint;
        public Checkpoint[] checkpoints;
        public float levelStartX, levelEndX;

        [Header("音乐分轨")]
        public string[] musicStems;
        public float[] musicVolumes;

        [Header("能力（本幕开始时）")]
        public bool startDoubleJump = true, startDash = true, startAirDash = true;

        [Header("开场画外音（幕标题之后）")]
        public string introSpeaker;
        [TextArea] public string introLine;
        public float introDelay = 3.2f, introSeconds = 3.4f;

        public Checkpoint current { get; private set; }
        public float Progress01 => player == null ? 0f : Mathf.Clamp01(Mathf.InverseLerp(levelStartX, levelEndX, player.transform.position.x));
        public bool Completed { get; private set; }
        public bool Paused { get; private set; }

        int shardsAtCheckpoint;
        float hpAtCheckpoint = -1f;
        HUD hud;
        readonly List<GameObject> resettables = new List<GameObject>();
        readonly List<float> resettableX = new List<float>();
        bool dying;
        protected bool cinematic;             // 过场演出期间禁止暂停（Boss 解体）
        float calmTimer;

        protected virtual void Awake() { I = this; }
        protected virtual void OnDestroy()
        {
            if (I == this)
            {
                I = null;
                if (AudioManager.I != null) AudioManager.I.SetAmbience(0);   // 离开关卡时淡出环境声（标题/剧情保持安静）
            }
        }

        protected virtual void Start()
        {
            JTBootstrap.Ensure();
            TimeFX.ResetAll();
            JTLayers.Init();
            Cursor.visible = false;
            GameSession.BeginAct(act);
            GradeBackdrop();
            if (player == null) player = FindObjectOfType<PlayerController>();
            if (cam == null) cam = FindObjectOfType<CameraRig>();
            if (cam != null) { cam.player = player; }

            player.canDoubleJump = startDoubleJump; player.canDash = startDash; player.canAirDash = startAirDash;
            player.Died += OnPlayerDied;

            // 携带的生命/洞察
            if (GameSession.carryHp > 0f) player.SetHp(Mathf.Max(GameSession.carryHp, 60f));
            if (player.insight != null) player.insight.Set(GameSession.carryInsight);

            if (cam != null) SceneArt.Build(cam.transform, act);
            hud = HUD.Create(player, RunnerHud);
            ScreenFX.Get().player = player;
            // 记录可重置对象
            foreach (var h in FindObjectsOfType<Hazard>(true)) { resettables.Add(h.gameObject); resettableX.Add(h.transform.position.x); }
            foreach (var pk in FindObjectsOfType<Pickup>(true)) { resettables.Add(pk.gameObject); resettableX.Add(pk.transform.position.x); if (pk.kind == PickupKind.Shard) GameSession.shardsTotal++; }

            // 进度条节点
            var nodes = new List<float>();
            foreach (var cp in checkpoints) nodes.Add(Mathf.InverseLerp(levelStartX, levelEndX, cp.transform.position.x));
            nodes.Add(1f);
            hud.SetProgressNodes(nodes.ToArray());

            // 出生点
            Vector2 sp = startPoint != null ? (Vector2)startPoint.position : (Vector2)player.transform.position;
            player.RespawnAt(sp, player.Hp, 0.01f);
            if (checkpoints != null && checkpoints.Length > 0) { int si = Mathf.Clamp(GameSession.startCheckpoint, 0, checkpoints.Length - 1); current = checkpoints[si]; current.Reach(true); if (si > 0) player.RespawnAt(current.RespawnPos, player.Hp, 0.01f); }
            hpAtCheckpoint = player.Hp;
            if (cam != null) CameraRig.Snap();
            var scarf = player.GetComponentInChildren<ScarfRibbon>(); if (scarf != null) scarf.Snap();

            // 音乐 + 环境声
            if (AudioManager.I != null && musicStems != null && musicStems.Length > 0) AudioManager.I.PlayMusic(musicStems, musicVolumes, 2f);
            if (AudioManager.I != null) AudioManager.I.SetAmbience(act);

            ScreenFX.FadeTo(0f, 1.1f);
            if (!string.IsNullOrEmpty(actTitle)) HUD.ActTitle(actTitle, actSub, 3.2f);
            OnActStart();
            if (!string.IsNullOrEmpty(introLine)) StartCoroutine(IntroNarration());
        }

        // 只分级装饰层：不改雾区、慧眼显隐、地面或障碍。
        void GradeBackdrop()
        {
            if (act < 1 || act > 3) return;
            var bg = GameObject.Find("Background");
            if (bg == null) return;
            foreach (var sr in bg.GetComponentsInChildren<SpriteRenderer>())
            {
                var c = sr.color;
                if (act == 1)
                {
                    if (sr.sortingLayerName == "BG_Far") sr.color = c * new Color(0.85f, 0.91f, 0.98f);
                    continue;
                }
                switch (sr.sortingLayerName)
                {
                    case "BG_Far":
                        c *= act == 2 ? new Color(0.76f, 0.89f, 0.95f) : new Color(0.49f, 0.46f, 0.62f);
                        break;
                    case "BG_Mid": c *= new Color(0.65f, 0.81f, 0.88f, 0.9f); break;
                    case "BG_Near": c *= new Color(0.78f, 0.90f, 0.95f, 0.76f); break;
                    case "Behind": c.a *= 0.72f; break;
                    case "Fog":
                        c *= act == 2 ? new Color(0.74f, 0.91f, 1f, 0.65f) : new Color(0.91f, 0.81f, 0.96f, 0.52f);
                        break;
                }
                sr.color = c;
            }
        }

        IEnumerator IntroNarration()
        {
            yield return new WaitForSecondsRealtime(introDelay);
            if (!Completed && !dying && !string.IsNullOrEmpty(introLine)) HUD.Subtitle(introLine, introSpeaker, introSeconds);
        }

        protected virtual void OnActStart() { }

        protected virtual void Update()
        {
            if (JTInput.F.pauseDown && !Completed && !dying && !cinematic)
            {
                if (MenuScreens.SettingsOpen) MenuScreens.CloseSettings();   // 设置面板打开时 Esc 只关面板
                else TogglePause();
            }
            UpdateMusic();
        }

        // 音乐随局势分层：开眼/低血量时旋律层变弱，节奏层随速度进入
        protected virtual bool RunnerHud => true;
        protected virtual void UpdateMusic()
        {
            if (AudioManager.I == null || musicStems == null || musicStems.Length < 3 || player == null) return;
            float dist = player.RunDistance;
            AudioManager.I.SetLayer(musicStems[1], dist > 30f ? (player.state == LocoState.Dash ? 1f : 0.85f) : 0f, 2f);
            bool calm = player.Hp > 40f && !EyeSystem.Open;
            AudioManager.I.SetLayer(musicStems[2], calm && dist > 90f ? 0.9f : 0.35f, 2.5f);
        }

        // ───────── 检查点 / 重开 ─────────
        public void SetCheckpoint(Checkpoint cp)
        {
            current = cp;
            shardsAtCheckpoint = GameSession.shards;
            hpAtCheckpoint = player != null ? player.Hp : -1f;
        }

        void OnPlayerDied() { if (!dying) StartCoroutine(DeathRoutine()); }

        IEnumerator DeathRoutine()
        {
            dying = true;
            yield return new WaitForSecondsRealtime(1.25f);
            TimeFX.Paused = true;                 // 死亡菜单期间冻结世界（Boss 不再出招、不再扣血）
            if (AudioManager.I != null) AudioManager.I.SetMuffle(0.75f);   // 音乐像隔着一层水
            ScreenFX.FadeTo(0.0f, 0.1f);
            int choice = -1;
            Cursor.visible = true;
            MenuScreens.ShowDeath(c => choice = c);
            while (choice < 0) yield return null;
            Cursor.visible = false;
            if (choice == 2) { TimeFX.ResetAll(); GameSession.ResetRun(); SceneFlow.Load("Title"); yield break; }
            ScreenFX.FadeTo(1f, 0.3f, new Color(0.03f, 0.035f, 0.05f, 1f));
            yield return new WaitForSecondsRealtime(0.35f);
            RespawnAt(choice == 1 ? checkpoints[0] : current);
            ScreenFX.FadeTo(0f, 0.5f);
            dying = false;
        }

        public virtual void RespawnAt(Checkpoint cp)
        {
            if (cp == null) cp = checkpoints[0];
            current = cp;
            float cx = cp.RespawnPos.x;
            // 重置检查点之后的障碍与拾取物
            for (int i = 0; i < resettables.Count; i++)
                if (resettables[i] != null && resettableX[i] >= cx - 0.5f) resettables[i].SetActive(true);
            GameSession.shards = (cp == checkpoints[0]) ? 0 : shardsAtCheckpoint;
            if (AudioManager.I != null) AudioManager.I.SetMuffle(0f);
            foreach (var s in FindObjectsOfType<MovingShelf>()) s.Restore();
            player.RespawnAt(cp.RespawnPos, JTConfig.I.respawnHp, 2f);
            CameraRig.Snap();
            var scarf = player.GetComponentInChildren<ScarfRibbon>(); if (scarf != null) scarf.Snap();
            TimeFX.ResetAll();
        }

        // ───────── 暂停 ─────────
        public void TogglePause()
        {
            Paused = !Paused;
            TimeFX.Paused = Paused;
            Cursor.visible = Paused;
            if (AudioManager.I != null) AudioManager.I.SetMuffle(Paused ? 0.7f : 0f);
            if (Paused) MenuScreens.ShowPause(this); else MenuScreens.HidePause();
            Sfx.Play("ui_pause");
        }

        public void ResumeFromMenu() { if (Paused) TogglePause(); }

        // ───────── 通关 ─────────
        public virtual void CompleteAct()
        {
            if (Completed) return;
            Completed = true;
            StartCoroutine(CompleteRoutine());
        }

        IEnumerator CompleteRoutine()
        {
            player.Freeze(true);
            GameSession.EndAct();
            GameSession.carryHp = player.Hp;
            GameSession.carryInsight = player.insight != null ? player.insight.Stacks : 0;
            Sfx.Play("bell_toll_far");
            HUD.Toast("钟声 · 第 " + act + " 幕 完", 2.5f);
            if (AudioManager.I != null) AudioManager.I.StopMusic(2.2f);
            yield return new WaitForSecondsRealtime(2.2f);
            GameSession.act = act + 1;
            string target = nextScene;
            if (act == 1) { GameSession.storyId = "act2"; GameSession.storyNext = "Act2_MirrorStreet"; target = "Story"; }
            else if (act == 2) { GameSession.storyId = "act3"; GameSession.storyNext = "Act3_Courtyard"; target = "Story"; }
            SceneFlow.Load(target, 0.8f);
        }
    }
}
