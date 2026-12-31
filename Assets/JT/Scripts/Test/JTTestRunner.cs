using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JT
{

    /// <summary>
    /// 命令行测试驱动（打包后的 exe 也能用）：
    ///   -jt-scene 名称   直接进入某个场景
    ///   -jt-bot          机器人试玩（跑酷幕按提示点）
    ///   -jt-shots 目录   定时截图  -jt-shot-every 秒
    ///   -jt-ui [tour]    界面巡检：依次打开 章节选择 / 设置，截图并导出 UI 布局与音频状态
    ///   -jt-ui fogwall   雾墙倒影巡检：未开眼 / 按住慧眼 / 松开后 三连拍并输出 reflVis
    ///   -jt-timescale N  加速  -jt-quit 秒  超时退出  -jt-log 文件
    /// </summary>
    public class JTTestRunner : MonoBehaviour
    {
        static JTTestRunner inst;
        string shotDir, logPath; float shotEvery = 3f, nextShot, quitAt = 0f, nextLog, nextClick;
        bool bot; BotInput botInput; string sceneArg; int shotIndex; float timeScale = 1f;
        string uiMode; bool holdEye;
        readonly StringBuilder log = new StringBuilder();
        string lastScene = "";
        float sceneStart;

        static string Arg(string key)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return null;
        }
        static bool Has(string key) { foreach (var s in System.Environment.GetCommandLineArgs()) if (s == key) return true; return false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_WEBGL
            return;   // WebGL 网页版没有命令行测试钩子，直接不启用测试驱动
#else
            if (!Has("-jt-test") && Arg("-jt-scene") == null && !Has("-jt-bot")) return;
            if (inst != null) return;
            var go = new GameObject("JT_TestRunner");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<JTTestRunner>();
#endif
        }

        void Start()
        {
            shotDir = Arg("-jt-shots"); logPath = Arg("-jt-log");
            if (shotDir != null) Directory.CreateDirectory(shotDir);
            float v; if (float.TryParse(Arg("-jt-shot-every"), out v)) shotEvery = v;
            if (float.TryParse(Arg("-jt-quit"), out v)) quitAt = v;
            if (float.TryParse(Arg("-jt-timescale"), out v)) { timeScale = v; TimeFX.Speed = v; }
            bot = Has("-jt-bot");
            holdEye = Has("-jt-hold-eye");
            sceneArg = Arg("-jt-scene");
            uiMode = Arg("-jt-ui");
            nextShot = shotEvery;
            if (!string.IsNullOrEmpty(sceneArg)) SceneManager.LoadScene(sceneArg);
            sceneStart = Time.realtimeSinceStartup;
            Application.logMessageReceived += OnLog;
            if (uiMode == "pause") StartCoroutine(PauseTour());
            else if (uiMode == "sweep") StartCoroutine(SweepTest());
            else if (uiMode == "death") StartCoroutine(DeathTest());
            else if (uiMode == "storytour") StartCoroutine(StoryTour());
            else if (uiMode == "storyskip") StartCoroutine(StorySkipTest());
            else if (uiMode == "fogwall") StartCoroutine(FogWallTest());
            else if (!string.IsNullOrEmpty(uiMode)) StartCoroutine(UiTour());
        }

        void OnLog(string msg, string stack, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert)
                log.AppendLine("[" + t + "] " + msg + (t == LogType.Exception ? "\n" + stack : ""));
        }

        void Update()
        {
            float rt = Time.realtimeSinceStartup;
            string sc = SceneManager.GetActiveScene().name;
            if (sc != lastScene)
            {
                lastScene = sc; sceneStart = rt; nextShot = shotEvery; log.AppendLine("== scene " + sc + " @" + rt.ToString("F1"));
                if (bot) { botInput = new BotInput(); botInput.HoldEye = holdEye; botInput.Refresh(); JTInput.Source = botInput; }
                if (timeScale != 1f) Time.timeScale = timeScale;
            }
            if (timeScale != 1f && !TimeFX.Paused && Time.timeScale > 0.001f && Time.timeScale < timeScale) { /* TimeFX 会写 timeScale，这里用 captureFrameRate 之外的方式加速 */ }

            var player = FindObjectOfType<PlayerController>();
            if (rt >= nextLog)
            {
                nextLog = rt + 1f;
                if (player != null)
                {
                    var eye = player.eye;
                    log.AppendLine(string.Format("t={0:F1} x={1:F1} y={2:F1} hp={3:F0} shards={4} state={5} eye={6} dm={7}", rt - sceneStart, player.transform.position.x, player.transform.position.y, player.Hp, GameSession.shards, player.state, eye != null ? eye.state.ToString() : "-", GameSession.deaths));
                }
                if (AudioManager.I != null) log.AppendLine("audio: " + AudioManager.I.DebugSummary());
                if (FogField.Any)
                {
                    var hs = FindObjectsOfType<FogHidden>();
                    int hidden = 0; foreach (var h in hs) if (h.Visibility < 0.05f) hidden++;
                    var eyeCur = EyeSystem.Current;
                    var rs = FindObjectsOfType<FogWallReflection>();
                    float reflVis = -1f, reflDist = 1e9f;
                    foreach (var r in rs) { float dx = Mathf.Abs(r.transform.position.x - player.transform.position.x); if (dx < reflDist) { reflDist = dx; reflVis = r.Visibility; } }
                    log.AppendLine(string.Format("fog: screen={0:F2} shader={1:F2} eye={2:F2} {3} hidden={4}/{5} refl={6:F2}", FogField.Screen, InkEyeState.Fog, eyeCur != null ? eyeCur.Amount : 0f, eyeCur != null ? eyeCur.state.ToString() : "-", hidden, hs.Length, reflVis));
                }
                Flush();
            }
            // 机器人：自动点“立即重试”
            if (bot && rt >= nextClick)
            {
                nextClick = rt + 0.5f;
                var btn = GameObject.Find("retry");
                if (btn != null) { var b = btn.GetComponent<Button>(); if (b != null) { b.onClick.Invoke(); log.AppendLine("bot: click retry"); } }
            }
            if (shotDir != null && rt >= nextShot)
            {
                nextShot = rt + shotEvery;
                string name = Path.Combine(shotDir, string.Format("{0}_{1:000}.png", sc, shotIndex++));
                ScreenCapture.CaptureScreenshot(name);
            }
            var lm = LevelManager.I;
            if (lm != null && lm.Completed && !finished) { finished = true; log.AppendLine("RESULT: act " + lm.act + " completed. shards=" + GameSession.shards + "/" + GameSession.shardsTotal + " perfect=" + GameSession.perfectDodges + " deaths=" + GameSession.deaths + " time=" + (rt - sceneStart).ToString("F1")); Flush(); if (Has("-jt-quit-on-complete")) Invoke(nameof(Quit), 2f); }
            if (quitAt > 0f && rt >= quitAt) Quit();
        }

        // ───────────── 界面巡检（-jt-ui） ─────────────
        IEnumerator UiTour()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("ui_01_title");
            DumpUI("title");
            yield return Click("chapter");
            yield return new WaitForSecondsRealtime(0.45f);
            yield return Shot("ui_02_chapters");
            DumpUI("chapters");
            yield return Click("back");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Click("settings");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("ui_03_settings");
            DumpUI("settings");
            if (AudioManager.I != null) log.AppendLine("audio: " + AudioManager.I.DebugSummary());
            yield return Click("close");
            yield return new WaitForSecondsRealtime(0.5f);
            log.AppendLine("settingsOpenAfterClose=" + MenuScreens.SettingsOpen);
            if (AudioManager.I != null) log.AppendLine("audio: " + AudioManager.I.DebugSummary());
            Flush();
        }

        // 暂停菜单 + 暂停内设置面板巡检（配合 -jt-scene 关卡场景）
        IEnumerator PauseTour()
        {
            yield return new WaitForSecondsRealtime(2.6f);
            var lm = LevelManager.I;
            if (lm == null) { log.AppendLine("pause: no LevelManager"); Flush(); yield break; }
            yield return Shot("ui_04_play");
            lm.TogglePause();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("ui_05_pause"); DumpUI("pause");
            yield return Click("settings");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("ui_06_pause_settings"); DumpUI("pause_settings");
            if (AudioManager.I != null) log.AppendLine("audio: " + AudioManager.I.DebugSummary());
            yield return Click("close");
            yield return new WaitForSecondsRealtime(0.5f);
            log.AppendLine("afterCloseSettings: paused=" + lm.Paused + " settingsOpen=" + MenuScreens.SettingsOpen);
            yield return Click("resume");
            yield return new WaitForSecondsRealtime(0.4f);
            log.AppendLine("afterResume: paused=" + lm.Paused + " settingsOpen=" + MenuScreens.SettingsOpen);
            if (AudioManager.I != null) log.AppendLine("audio: " + AudioManager.I.DebugSummary());
            Flush();
        }

        // Boss 横扫巡检：停掉常规出招，只放一次 Sweep，验证地面红线（0 伤害）不造成受击、只有手掌判定才伤人
        IEnumerator SweepTest()
        {
            yield return new WaitForSecondsRealtime(2.7f);
            var boss = FindObjectOfType<BossController>();
            var player = FindObjectOfType<PlayerController>();
            if (boss == null || player == null) { log.AppendLine("sweep: missing boss/player"); Flush(); yield break; }
            float hp0 = player.Hp; int stacks0 = player.insight != null ? player.insight.Stacks : 0;
            GameSession.tookDamage = false;
            var fight = typeof(BossController).GetField("fight", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(boss) as Coroutine;
            if (fight != null) boss.StopCoroutine(fight);
            player.RespawnAt(new Vector2(-2f, 0.05f), player.Hp, 0.05f);   // 站到场地中间的手掌路径上
            hp0 = player.Hp;
            var sweep = typeof(BossController).GetMethod("Sweep", BindingFlags.NonPublic | BindingFlags.Instance);
            boss.StartCoroutine((IEnumerator)sweep.Invoke(boss, null));
            log.AppendLine(string.Format("sweep: start x={0:F1} hp={1:F1} tookDamage={2}", player.transform.position.x, player.Hp, GameSession.tookDamage));
            yield return new WaitForSecondsRealtime(0.45f);
            log.AppendLine(string.Format("sweep: t=0.45（红线未出） hp={0:F1} tookDamage={1} stagger={2:F2}", player.Hp, GameSession.tookDamage, player.StaggerLeft));
            yield return new WaitForSecondsRealtime(0.55f);
            log.AppendLine(string.Format("sweep: t=1.00（红线窗口内、手掌未到） hp={0:F1} tookDamage={1} stagger={2:F2} invuln={3}", player.Hp, GameSession.tookDamage, player.StaggerLeft, player.Invulnerable));
            yield return new WaitForSecondsRealtime(0.50f);
            log.AppendLine(string.Format("sweep: t=1.50（红线已灭、手掌刚到） hp={0:F1} tookDamage={1} stagger={2:F2}", player.Hp, GameSession.tookDamage, player.StaggerLeft));
            yield return new WaitForSecondsRealtime(0.40f);
            log.AppendLine(string.Format("sweep: t=1.90（手掌已扫过玩家） hp={0:F1} (hp0={1:F1}) tookDamage={2} stagger={3:F2} ins0={4} insNow={5}", player.Hp, hp0, GameSession.tookDamage, player.StaggerLeft, stacks0, player.insight != null ? player.insight.Stacks : -1));
            Flush();
        }

        // Boss 解体演出巡检：模拟第三阶段最后一击，按时间点截图并输出演出状态
        IEnumerator DeathTest()
        {
            yield return new WaitForSecondsRealtime(3.0f);
            var boss = FindObjectOfType<BossController>();
            var player = FindObjectOfType<PlayerController>();
            var lm = LevelManager.I;
            if (boss == null) { log.AppendLine("death: missing boss"); Flush(); yield break; }
            if (player != null) player.GrantInvulnerable(120f);
            var fight = typeof(BossController).GetField("fight", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(boss) as Coroutine;
            if (fight != null) boss.StopCoroutine(fight);
            foreach (var z in FindObjectsOfType<DangerZone>()) Destroy(z.gameObject);
            yield return Shot("death_00_alive");
            boss.DebugKill();
            float t0 = Time.realtimeSinceStartup;
            float[] marks = { 0.30f, 0.65f, 0.92f, 1.08f, 1.30f, 1.60f, 1.95f, 2.25f, 2.60f, 3.00f, 3.50f, 4.10f, 4.80f, 5.60f, 6.40f, 7.20f, 8.00f };
            int idx = 1;
            foreach (float m in marks)
            {
                while (Time.realtimeSinceStartup - t0 < m && SceneManager.GetActiveScene().name == "Act3_Courtyard") yield return null;
                float tt = Time.realtimeSinceStartup - t0;
                var dis = boss != null ? boss.GetComponent<BossDisassembly>() : null;
                log.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "death: t={0:F2} (mark {1:F2}) completed={2} scene={3} dawn={4:F2} sunrise={5:F2} [{6}]",
                    tt, m, lm != null && lm.Completed, SceneManager.GetActiveScene().name, InkEyeState.Dawn, InkEyeState.Sunrise, dis != null ? dis.DebugState() : "-"));
                Flush();
                if (shotDir != null && SceneManager.GetActiveScene().name == "Act3_Courtyard")
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, string.Format("death_{0:00}_{1:F1}s.png", idx, tt)));
                    yield return null; yield return null;
                }
                idx++;
            }
            float until = Time.realtimeSinceStartup + 8f;
            while (SceneManager.GetActiveScene().name != "Story" && Time.realtimeSinceStartup < until) yield return null;
            log.AppendLine("death: final scene=" + SceneManager.GetActiveScene().name + " elapsed=" + (Time.realtimeSinceStartup - t0).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            Flush();
            yield return new WaitForSecondsRealtime(0.6f);
            Quit();
        }

        // 雾墙倒影巡检：把玩家放到关卡里第一面雾墙前一段，依次截图「未开慧眼 / 按住慧眼 / 松开后」
        IEnumerator FogWallTest()
        {
            // 从第一帧起接管输入：Override 把移动/动作清零（注意 Action<InputFrame> 按值传结构体，改不到调用方），
            // 慧眼用 BotInput.HoldEye（Poll 里直接写 ref 帧）
            var bot = new BotInput();
            bot.Override = f =>
            {
                f.move = 0f; f.jumpDown = f.jumpHeld = f.jumpUp = false; f.slideDown = f.slideHeld = false;
                f.dashDown = false; f.attackDown = f.attackHeld = false;
            };
            JTInput.Source = bot;
            PlayerController player = null;
            for (int i = 0; i < 30 && player == null; i++) { player = FindObjectOfType<PlayerController>(); if (player == null) yield return null; }
            if (player != null) player.Freeze(true);                // 跑酷幕默认自动向前跑，冻住角色才能站定拍雾墙
            yield return new WaitForSecondsRealtime(7.0f);          // 等开场画外音与幕名淡出
            var walls = FindObjectsOfType<FogWallReflection>();
            if (player == null || walls.Length == 0) { log.AppendLine("fogwall: missing player/wall"); Flush(); yield break; }
            System.Array.Sort(walls, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            var wall = walls[0];
            player.RespawnAt(new Vector2(wall.transform.position.x - 7.5f, 0.05f), player.Hp, 0.05f);
            player.Freeze(true);
            yield return new WaitForSecondsRealtime(1.4f);
            yield return FogWallShot("fogwall_01_closed", wall);
            bot.HoldEye = true;
            yield return new WaitForSecondsRealtime(0.75f);
            yield return FogWallShot("fogwall_02_eye_open", wall);
            bot.HoldEye = false;
            yield return new WaitForSecondsRealtime(2.2f);           // 等目眩结束、慧眼归零
            yield return FogWallShot("fogwall_03_closed_again", wall);
            log.AppendLine("fogwall: walls=" + walls.Length);
            Flush();
            yield return new WaitForSecondsRealtime(0.3f);
            Quit();
        }

        IEnumerator FogWallShot(string name, FogWallReflection wall)
        {
            var eye = EyeSystem.Current;
            log.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "fogwall: {0} eye={1:F2} state={2} reflVis={3:F2} reflAlpha={4:F2} reflOn={5}",
                name, eye != null ? eye.Amount : 0f, eye != null ? eye.state.ToString() : "-", wall.Visibility,
                wall.refl != null ? wall.refl.color.a : -1f, wall.refl != null && wall.refl.enabled));
            Flush();
            yield return Shot(name);
        }

        // 过场巡检：跑完当前剧情（-jt-scene Story -jt-story <id> -jt-story-noload），定时截图由 -jt-shots/-jt-shot-every 负责，这里记录状态直到结束
        IEnumerator StoryTour()
        {
            float until = Time.realtimeSinceStartup + 240f;
            while (StoryScene.I == null && Time.realtimeSinceStartup < until) yield return null;
            float nextLog = 0f;
            while (StoryScene.I != null && Time.realtimeSinceStartup < until)
            {
                string st = StoryScene.I.DebugState();
                bool done = st.Contains("mode=done");
                if (Time.realtimeSinceStartup >= nextLog || done)
                {
                    nextLog = Time.realtimeSinceStartup + 0.6f;
                    log.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "story: t={0:F1} {1}", Time.realtimeSinceStartup - sceneStart, st));
                    Flush();
                }
                if (done) break;
                yield return null;
            }
            log.AppendLine("story: tour finished t=" + (Time.realtimeSinceStartup - sceneStart).ToString("F1"));
            Flush();
            yield return new WaitForSecondsRealtime(0.3f);
            Quit();
        }

        // 过场跳过巡检：进入剧情 1.6 秒后按 Esc（DebugSkip），确认能直接进入下一场景
        IEnumerator StorySkipTest()
        {
            while (StoryScene.I == null && Time.realtimeSinceStartup - sceneStart < 10f) yield return null;
            yield return new WaitForSecondsRealtime(1.6f);
            log.AppendLine("storyskip: before " + (StoryScene.I != null ? StoryScene.I.DebugState() : "no story"));
            if (StoryScene.I != null) StoryScene.I.DebugSkip();
            float until = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < until)
            {
                if (SceneManager.GetActiveScene().name != "Story") break;        // 非结局：跳过后进入下一场景
                if (GameObject.Find("ResultCanvas") != null) break;              // 结局：跳过后直接进入结算
                yield return null;
            }
            log.AppendLine("storyskip: after scene=" + SceneManager.GetActiveScene().name + " results=" + (GameObject.Find("ResultCanvas") != null ? "yes" : "no") + " t=" + (Time.realtimeSinceStartup - sceneStart).ToString("F2"));
            Flush();
            yield return new WaitForSecondsRealtime(1.2f);
            Quit();
        }

        IEnumerator Shot(string name)
        {
            if (shotDir == null) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, name + ".png"));
            yield return null; yield return null;
            yield return new WaitForSecondsRealtime(0.15f);
        }

        IEnumerator Click(string n)
        {
            var go = GameObject.Find(n);
            if (go == null) { log.AppendLine("click: not found " + n); yield break; }
            var b = go.GetComponent<Button>();
            if (b == null) { log.AppendLine("click: no Button on " + n); yield break; }
            log.AppendLine("click: " + n);
            b.onClick.Invoke();
            yield return null;
        }

        void DumpUI(string tag)
        {
            foreach (var cv in FindObjectsOfType<Canvas>())
            {
                if (cv.name == "overlay") continue;
                foreach (var rt in cv.GetComponentsInChildren<RectTransform>(true))
                {
                    if (!rt.gameObject.activeInHierarchy) continue;
                    if (rt.GetComponent<Graphic>() == null) continue;
                    string txt = "";
                    var t = rt.GetComponent<TextMeshProUGUI>();
                    if (t != null) { txt = (t.text ?? "").Replace("\n", "\\n").Replace("|", "/"); if (txt.Length > 36) txt = txt.Substring(0, 36); }
                    var c = new Vector3[4]; rt.GetWorldCorners(c);
                    Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]);
                    Vector2 b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
                    log.AppendLine(string.Format("UI|{0}|{1}|{2}|{3}|{4:F0},{5:F0},{6:F0},{7:F0}|{8}", tag, cv.name, rt.name, txt, a.x, a.y, b.x, b.y, cv.scaleFactor.ToString("F3")));
                }
            }
            Flush();
        }

        bool finished;
        void Quit() { log.AppendLine("quit"); Flush(); Application.Quit(); }
        void Flush() { if (logPath != null) File.WriteAllText(logPath, log.ToString()); }
        void OnApplicationQuit() { Flush(); }
    }
}
