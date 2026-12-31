using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>死亡 / 暂停 / 设置 / 结算 等覆盖界面（代码构建，统一“墨霓”风格）。</summary>
    public static class MenuScreens
    {
        static GameObject deathGo, pauseGo, resultGo, settingsGo, settingsDim;

        static readonly System.Collections.Generic.Dictionary<Selectable, Navigation> suspended = new System.Collections.Generic.Dictionary<Selectable, Navigation>();
        static Button opener;

        static readonly Color Dim = new Color(0.02f, 0.025f, 0.035f, 0.78f);

        // 设置面板版式（参考分辨率 1920×1080）
        const float PanelW = 1160f, PanelH = 740f;
        const float ColLabelX = 96f, ColCtrlX = 430f, RowFirst = 170f, RowStep = 68f, SliderW = 604f;

        static Canvas NewCanvas(string name, int order)
        {
            var c = UIKit.MakeCanvas(name, order);
            UIKit.EnsureEventSystem();
            return c;
        }

        // ═════════════ 死亡：烛火熄了 ═════════════
        public static void ShowDeath(Action<int> onChoice)
        {
            if (deathGo != null) UnityEngine.Object.Destroy(deathGo);
            var c = NewCanvas("DeathCanvas", 400);
            deathGo = c.gameObject;
            var root = (RectTransform)c.transform;
            var bg = UIKit.Img(root, "dim", null, new Color(0.02f, 0.02f, 0.03f, 0f), Vector2.zero, Vector2.zero, Vector2.zero);
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one; bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            var cg = deathGo.AddComponent<CanvasGroup>(); cg.alpha = 0f;
            var title = UIKit.Text(root, "title", "烛 火 熄 了", 150, new Color(0.88f, 0.22f, 0.14f, 1f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1400, 220), TextAlignmentOptions.Center, JTFonts.Brush);
            var sub = UIKit.Text(root, "sub", DeathQuote(), 34, new Color(0.82f, 0.84f, 0.88f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1300, 60), TextAlignmentOptions.Center, JTFonts.Narrative);
            Action<int> pick = i => { if (deathGo != null) { UnityEngine.Object.Destroy(deathGo); deathGo = null; } onChoice(i); };
            UIKit.InkButton(root, "retry", "立即重试", new Vector2(0.5f, 0.5f), new Vector2(-340, -150), new Vector2(300, 84), () => pick(0)).Select();
            UIKit.InkButton(root, "section", "回到幕首", new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(300, 84), () => pick(1));
            UIKit.InkButton(root, "quit", "退出", new Vector2(0.5f, 0.5f), new Vector2(340, -150), new Vector2(300, 84), () => pick(2), 40f, "ui_back");
            bg.StartCoroutineFade(c, cg);
        }

        static string DeathQuote()
        {
            string[] q = {
                "借来的力量，每一秒都在燃烧。",
                "多看一秒，就少一分挨刀的余地。",
                "看清真相，从来不是免费的。",
                "雾又吃掉了一个名字。",
                "再睁眼之前，先学会躲。",
                "眼睛可以借，命只有一条。",
                "天还没亮，别在这里停下。",
                "雾吃得掉名字，吃不掉记得她的人。",
                "灯要灭了——先闭眼，再找下一次睁开的时机。"
            };
            return q[UnityEngine.Random.Range(0, q.Length)];
        }

        static void StartCoroutineFade(this Image img, Canvas c, CanvasGroup cg)
        {
            var runner = c.gameObject.AddComponent<FadeIn>();
            runner.cg = cg;
        }

        class FadeIn : MonoBehaviour
        {
            public CanvasGroup cg; float t;
            void Update() { t += Time.unscaledDeltaTime; cg.alpha = Mathf.Clamp01(t / 0.6f); var img = GetComponentInChildren<Image>(); if (img != null) { var col = img.color; col.a = 0.6f * cg.alpha; img.color = col; } if (t > 0.7f) enabled = false; }
        }

        // ═════════════ 暂停 ═════════════
        public static void ShowPause(LevelManager lm)
        {
            HidePause();
            var c = NewCanvas("PauseCanvas", 450);
            pauseGo = c.gameObject;
            var root = (RectTransform)c.transform;
            var dim = UIKit.Img(root, "dim", null, Dim, Vector2.zero, Vector2.zero, Vector2.zero);
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one; dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            UIKit.Text(root, "title", "暂　停", 120, UIKit.Paper, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(900, 160), TextAlignmentOptions.Center, JTFonts.Brush);
            UIKit.InkButton(root, "resume", "继　续", new Vector2(0.5f, 0.5f), new Vector2(-300, 150), new Vector2(380, 84), () => { lm.ResumeFromMenu(); }).Select();
            UIKit.InkButton(root, "restart", "重新开始本幕", new Vector2(0.5f, 0.5f), new Vector2(300, 150), new Vector2(380, 84), () => { lm.ResumeFromMenu(); TimeFX.ResetAll(); SceneFlow.Load(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name); });
            UIKit.InkButton(root, "settings", "设　置", new Vector2(0.5f, 0.5f), new Vector2(-300, 40), new Vector2(380, 84), () => ShowSettings(root));
            UIKit.InkButton(root, "title", "返回主菜单", new Vector2(0.5f, 0.5f), new Vector2(300, 40), new Vector2(380, 84), () => { lm.ResumeFromMenu(); GameSession.ResetRun(); SceneFlow.Load("Title"); }, 40f, "ui_back");
            UIKit.Img(root, "controlsWash", Art.Get("ui_brush"), new Color(0.01f, 0.02f, 0.04f, 0.93f),
                Vector2.one * 0.5f, new Vector2(0, -150), new Vector2(1280, 164));
            UIKit.Text(root, "keys",
                "<color=#d8c9a0>A / D</color> 移动　<color=#d8c9a0>空格</color> 跳跃（可二段）　<color=#d8c9a0>S</color> 滑铲　<color=#d8c9a0>Shift</color> 冲刺闪避\n" +
                "<color=#d8c9a0>J / 鼠标左键</color> 三连斩　<color=#e0553a>按住 K / 鼠标右键</color> 慧眼（燃烧生命）　<color=#d8c9a0>Esc</color> 暂停",
                31, new Color(0.92f, 0.94f, 0.98f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(1500, 120), TextAlignmentOptions.Center, JTFonts.Narrative);
        }

        public static void HidePause()
        {
            DestroySettingsObjects();
            if (JTSettings.dirty) JTSettings.Save();
            if (pauseGo != null) { UnityEngine.Object.Destroy(pauseGo); pauseGo = null; }
        }

        // ═════════════ 设置面板（标题/暂停共用） ═════════════
        static void DestroySettingsObjects()
        {
            if (settingsGo != null) UnityEngine.Object.Destroy(settingsGo);
            if (settingsDim != null) UnityEngine.Object.Destroy(settingsDim);
            settingsGo = null; settingsDim = null;
            foreach (var pair in suspended)
                if (pair.Key != null) pair.Key.navigation = pair.Value;
            suspended.Clear();
            if (opener != null && opener.isActiveAndEnabled) opener.Select();
            opener = null;
        }

        public static bool SettingsOpen => settingsGo != null;

        public static void CloseSettings()
        {
            if (settingsGo == null && settingsDim == null) return;
            DestroySettingsObjects();
            if (JTSettings.dirty) JTSettings.Save();
            Sfx.Play("ui_back");
        }

        public static void ShowSettings(Transform parent)
        {
            DestroySettingsObjects();

            // 阻止方向键穿透设置面板，关闭后恢复原来的导航关系。
            foreach (var control in parent.GetComponentsInChildren<Selectable>())
            {
                suspended[control] = control.navigation;
                control.navigation = new Navigation { mode = Navigation.Mode.None };
                if (control.name == "settings") opener = control as Button;
            }
            // 半透明遮罩：挡住面板外的主菜单/暂停按钮，避免误触
            var dimRt = UIKit.Stretch("SettingsDim", parent);
            var dimImg = dimRt.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.02f, 0.025f, 0.035f, 0.6f);
            dimImg.raycastTarget = true;
            settingsDim = dimRt.gameObject;

            var panel = UIKit.Rect("Settings", parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            settingsGo = panel.gameObject;
            var bg = panel.gameObject.AddComponent<Image>();
            var sp = Art.Get("ui_panel"); bg.sprite = sp; bg.color = new Color(0.95f, 0.93f, 0.9f, 1f); bg.raycastTarget = true;
            if (sp != null && sp.border.sqrMagnitude > 0f) bg.type = Image.Type.Sliced;
            var pop = panel.gameObject.AddComponent<PanelPop>();
            pop.cg = panel.gameObject.AddComponent<CanvasGroup>(); pop.cg.alpha = 0f;
            UIKit.Text(panel, "t", "设　置", 62, UIKit.Paper, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(600, 100), TextAlignmentOptions.Center, JTFonts.Brush, new Vector2(0.5f, 1));

            foreach (int side in new[] { -1, 1 })
            {
                var top = new Vector2(.5f,1);
                UIKit.Img(panel,"Gold",Art.Get("ui_inkline"),new Color(.93f,.73f,.4f,.62f),top,new Vector2(side*314,-78),new Vector2(340,8));
                UIKit.Img(panel,"Point",Art.Get("ui_diamond"),UIKit.Gold,top,new Vector2(side*141,-72),new Vector2(16,16));
            }
            float y = -RowFirst;
            Slider(panel, "总音量", ref y, JTSettings.master, v => { JTSettings.master = v; JTSettings.Apply(); JTSettings.MarkDirty(); });
            Slider(panel, "音　乐", ref y, JTSettings.music, v => { JTSettings.music = v; JTSettings.MarkDirty(); });
            Slider(panel, "音　效", ref y, JTSettings.sfx, v => { JTSettings.sfx = v; JTSettings.MarkDirty(); });
            Toggle(panel, "屏幕震动", ref y, JTSettings.shake, v => { JTSettings.shake = v; JTSettings.MarkDirty(); });
            Toggle(panel, "动态构图", ref y, JTSettings.dynamicCamera, v => { JTSettings.dynamicCamera = v; JTSettings.MarkDirty(); });
            Choice(panel, "难　度", ref y, new[] { "剧情", "标准", "修罗" }, (int)JTSettings.difficulty, i =>
            {
                var nd = (Difficulty)i;
                if (nd < JTSettings.difficulty) GameSession.assistedRun = true;
                JTSettings.difficulty = nd; GameSession.difficulty = nd; JTSettings.MarkDirty();
            });
            Choice(panel, "字幕大小", ref y, new[] { "小", "中", "大" }, JTSettings.subtitleSize, i => { JTSettings.subtitleSize = i; JTSettings.MarkDirty(); });
            UIKit.InkButton(panel, "close", "返　回", new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(280, 74), CloseSettings, 38, "").Select();
        }

        class PanelPop : MonoBehaviour
        {
            public CanvasGroup cg; float t;
            void Update()
            {
                t += Time.unscaledDeltaTime / 0.14f;
                float k = Mathf.Clamp01(t);
                float e = 1f - (1f - k) * (1f - k);
                cg.alpha = e;
                transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, e);
                if (t >= 1f) { transform.localScale = Vector3.one; cg.alpha = 1f; enabled = false; }
            }
        }

        static void RowLabel(RectTransform parent, string label, float rowY)
        {
            UIKit.Text(parent, label, label, 34, UIKit.Paper, new Vector2(0, 1), new Vector2(ColLabelX, rowY), new Vector2(ColCtrlX - ColLabelX - 20, 50), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative, new Vector2(0, 0.5f));
        }

        static void Slider(RectTransform parent, string label, ref float y, float value, Action<float> onChange)
        {
            float rowY = y;
            RowLabel(parent, label, rowY);

            // 整行都是拖动热区（透明 Image 负责接收射线）
            var rt = UIKit.Rect("slider", parent, new Vector2(0, 1), new Vector2(ColCtrlX, rowY), new Vector2(SliderW, 44), new Vector2(0, 0.5f));
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;

            var track = UIKit.Img(rt, "track", Art.Get("ui_slider_bg"), new Color(0.32f, 0.34f, 0.40f, 1f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(SliderW, 12), new Vector2(0, 0.5f));

            // 标准 UGUI Slider 结构：Sliders 驱动 fill/handle 的锚点，
            // 所以填充和手柄必须各自放在独立容器里，且自身 sizeDelta 不含轨道宽度。
            var fillArea = UIKit.Rect("fillArea", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SliderW, 12));
            fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f); fillArea.sizeDelta = new Vector2(0f, 12f); fillArea.anchoredPosition = Vector2.zero;
            var fill = UIKit.Img(fillArea, "fill", Art.Get("ui_slider_fill"), new Color(0.86f, 0.28f, 0.17f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fillRt = fill.rectTransform;
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one; fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;

            var handleArea = UIKit.Rect("handleArea", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SliderW, 44));
            handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one; handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.offsetMin = Vector2.zero; handleArea.offsetMax = Vector2.zero;
            var knob = UIKit.Img(handleArea, "knob", Art.Get("ui_slider_knob"), UIKit.Paper, new Vector2(0, 0.5f), Vector2.zero, new Vector2(26, 36));
            var knobRt = knob.rectTransform;
            knobRt.anchorMin = new Vector2(0f, 0f); knobRt.anchorMax = new Vector2(0f, 1f); knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(26f, 36f - 44f);   // 纵向拉伸锚点：高度 = 44 + sizeDelta.y = 36
            knobRt.anchoredPosition = Vector2.zero;

            var s = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.fillRect = fillRt; s.handleRect = knobRt; s.targetGraphic = knob;
            s.minValue = 0f; s.maxValue = 1f; s.wholeNumbers = false;
            s.SetValueWithoutNotify(Mathf.Clamp01(value));
            s.onValueChanged.AddListener(v => onChange(v));
            y -= RowStep;
        }

        static void Toggle(RectTransform parent, string label, ref float y, bool value, Action<bool> onChange)
        {
            float rowY = y;
            RowLabel(parent, label, rowY);
            bool v = value;
            TextMeshProUGUI t = null;
            Button b = UIKit.SealButton(parent, "tog", v ? "开" : "关", new Vector2(0, 1), new Vector2(ColCtrlX, rowY), new Vector2(170, 54), () => { v = !v; t.text = v ? "开" : "关"; onChange(v); }, 30);
            ((RectTransform)b.transform).pivot = new Vector2(0, 0.5f);
            ((RectTransform)b.transform).anchoredPosition = new Vector2(ColCtrlX, rowY);
            t = b.GetComponentInChildren<TextMeshProUGUI>();
            y -= RowStep;
        }

        static void Choice(RectTransform parent, string label, ref float y, string[] options, int selected, Action<int> onChange)
        {
            float rowY = y;
            RowLabel(parent, label, rowY);
            var btns = new Button[options.Length];
            int sel = selected;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                float x = ColCtrlX + i * 182f;
                var b = UIKit.SealButton(parent, "opt" + i, options[i], new Vector2(0, 1), new Vector2(x, rowY), new Vector2(162, 54), null, 30);
                ((RectTransform)b.transform).pivot = new Vector2(0, 0.5f);
                ((RectTransform)b.transform).anchoredPosition = new Vector2(x, rowY);
                btns[i] = b;
                b.onClick.AddListener(() => { sel = idx; onChange(idx); Refresh(btns, sel); Sfx.Play("ui_click"); });
            }
            Refresh(btns, sel);
            y -= RowStep;
        }

        static void Refresh(Button[] btns, int sel)
        {
            for (int i = 0; i < btns.Length; i++)
            {
                var img = btns[i].GetComponent<Image>();
                img.color = i == sel ? new Color(0.86f, 0.24f, 0.13f) : new Color(0.94f, 0.91f, 0.84f);
                btns[i].GetComponentInChildren<TextMeshProUGUI>().color = i == sel ? Color.white : UIKit.Ink;
            }
        }

        // ═════════════ 结算 ═════════════
        public static void ShowResults(Action onDone)
        {
            if (resultGo != null) UnityEngine.Object.Destroy(resultGo);
            var c = NewCanvas("ResultCanvas", 420);
            resultGo = c.gameObject;
            var root = (RectTransform)c.transform;
            var dim = UIKit.Img(root, "dim", null, new Color(0.03f, 0.035f, 0.05f, 0.94f), Vector2.zero, Vector2.zero, Vector2.zero);
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one; dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            var run = resultGo.AddComponent<ResultRunner>();
            run.Build(root, onDone);
        }

        class ResultRunner : MonoBehaviour
        {
            public void Build(RectTransform root, Action onDone) { StartCoroutine(Run(root, onDone)); }

            IEnumerator Run(RectTransform root, Action onDone)
            {
                var (score, rank) = GameSession.Rate();
                UIKit.Text(root, "title", "结　算", 100, UIKit.Paper, new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(800, 140), TextAlignmentOptions.Center, JTFonts.Brush);
                int shards = GameSession.runShards, shardsTotal = Mathf.Max(1, GameSession.runShardsTotal);
                string[] names = { "记忆碎片", "完美闪避", "剩余生命", "通关时间", "无　　伤" };
                string[] vals = {
                    shards + " / " + GameSession.runShardsTotal,
                    GameSession.runPerfect + " 次",
                    Mathf.CeilToInt(GameSession.finalHp) + " 点",
                    FormatTime(GameSession.runTime),
                    GameSession.runNoHit ? "达成" : "未达成"
                };
                for (int i = 0; i < names.Length; i++)
                {
                    float y = 120 - i * 96;
                    var l = UIKit.Text(root, "n" + i, names[i], 44, new Color(0.85f, 0.87f, 0.9f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-300, y), new Vector2(360, 70), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative);
                    var v = UIKit.Text(root, "v" + i, vals[i], 46, UIKit.Paper, new Vector2(0.5f, 0.5f), new Vector2(150, y), new Vector2(520, 70), TextAlignmentOptions.MidlineRight, JTFonts.Body);
                    l.alpha = 0f; v.alpha = 0f;
                    // 盖印
                    var stamp = UIKit.Img(root, "st" + i, Art.Get("ui_seal"), new Color(1, 1, 1, 0), new Vector2(0.5f, 0.5f), new Vector2(430, y), new Vector2(60, 60));
                    float t = 0f;
                    while (t < 1f) { t += Time.unscaledDeltaTime * 4f; l.alpha = v.alpha = Mathf.Clamp01(t); yield return null; }
                    t = 0f; Sfx.Play("stamp", 0.8f, 1f + i * 0.04f);
                    while (t < 1f) { t += Time.unscaledDeltaTime / 0.18f; float k = Mathf.Clamp01(t); stamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k); stamp.color = new Color(1, 1, 1, k); yield return null; }
                    yield return new WaitForSecondsRealtime(0.18f);
                }
                yield return new WaitForSecondsRealtime(0.5f);
                var rankImg = UIKit.Text(root, "rank", rank, 360, rank == "S" ? new Color(0.92f, 0.2f, 0.12f, 1f) : new Color(0.9f, 0.55f, 0.3f, 1f), new Vector2(0.5f, 0.5f), new Vector2(560, 40), new Vector2(500, 460), TextAlignmentOptions.Center, JTFonts.Brush);
                rankImg.alpha = 0f;
                float tt = 0f; Sfx.Play(rank == "S" ? "ui_rank_s" : "ui_rank_other");
                while (tt < 1f) { tt += Time.unscaledDeltaTime / 0.22f; float k = Mathf.Clamp01(tt); rankImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(3f, 1f, 1f - (1f - k) * (1f - k)); rankImg.alpha = k; yield return null; }
                ScreenFX.Flash(new Color(1f, 0.8f, 0.7f, 0.5f), 0.3f); CameraRig.Shake(0.5f);
                UIKit.Text(root, "total", "总分 " + score, 40, new Color(0.85f, 0.87f, 0.9f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(560, -210), new Vector2(500, 60), TextAlignmentOptions.Center, JTFonts.Body);
                UIKit.Text(root, "quote", "“慧眼不是恩赐，是借来的。看清真相的每一秒，都要用命来还。”", 32, new Color(0.8f, 0.84f, 0.9f, 0.85f), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1500, 60), TextAlignmentOptions.Center, JTFonts.Narrative);
                bool clicked = false;
                UIKit.InkButton(root, "back", "回到主菜单", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(380, 80), () => clicked = true, 40f, "ui_back");
                Cursor.visible = true;
                while (!clicked) yield return null;
                if (resultGo != null) UnityEngine.Object.Destroy(resultGo);
                onDone?.Invoke();
            }

            static string FormatTime(float s) { int m = Mathf.FloorToInt(s / 60f); int sec = Mathf.FloorToInt(s % 60f); return m + " 分 " + sec.ToString("00") + " 秒"; }
        }
    }
}
