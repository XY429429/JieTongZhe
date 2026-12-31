using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>
    /// 剧情过场（序章 / 第二幕 / 第三幕 / 尾声）：
    ///   章节题卡（墨底 + 柔墨团 + 毛笔标题 + 干笔朱砂线 + 盖印迸墨 + 墨幕溶解）→ 宽银幕黑边
    ///   → 逐镜运镜（推近 / 平移 / 拉远 + 呼吸漂移 + 轻微摇镜 + 入镜脉冲）→ 换图「墨染」显影（噪声溶解 + 墨边）
    ///   + 氛围层（光束 / 雨丝 / 雨点水纹 / 流雾 / 余烬 / 金色光尘）+ 字幕面板（说话人题签、关键词描金、
    ///   标点停顿打字机、按角色变调的提示音、继续指示）+ 胶片颗粒。
    /// 左键 / 空格 / 回车推进（打字中按下先把本句显示完），Esc 跳过整段。测试：-jt-story &lt;id&gt; [-jt-story-noload]。
    /// </summary>
    public class StoryScene : MonoBehaviour
    {
        public static StoryScene I;

        // ───────────── 镜头与剧本数据 ─────────────
        class Shot
        {
            public float x0, y0, z0, x1, y1, z1;   // 平移(-1..1，+x 看右、+y 看上) 与缩放
        }
        class Slide
        {
            public string art, speaker, text;
            public float hold = 2.4f;
            public Shot shot;
        }
        class Chapter
        {
            public string id, kicker, title, sub, mood;
            public int ambience;                   // 1 钟楼 2 镜街 3 无相之庭（见 AudioManager.SetAmbience）
            public Slide[] slides;
        }

        static Shot S(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            return new Shot { x0 = x0, y0 = y0, z0 = z0, x1 = x1, y1 = y1, z1 = z1 };
        }
        static Vector3 From(Shot s) { return new Vector3(s.x0, s.y0, s.z0); }
        static Vector3 To(Shot s) { return new Vector3(s.x1, s.y1, s.z1); }

        static readonly Dictionary<string, string> ArtFallback = new Dictionary<string, string>
        {
            { "story_tower", "story_1" }, { "story_candy", "story_3" }, { "story_return", "story_5" }, { "story_dawn_city", "story_5" },
        };
        readonly PaintedSet paintings = new PaintedSet();
        readonly Dictionary<string, Sprite> frames = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, string> Plates = new Dictionary<string, string>
        {
            { "story_1", "Night" }, { "story_tower", "Gears" }, { "story_2", "Keeper" },
            { "story_3", "Flood" }, { "story_candy", "Sugar" }, { "story_shelter", "Shelter" },
            { "story_4", "Idol" }, { "story_dawn_city", "Daybreak" },
            { "story_return", "Repay" }, { "story_5", "Farewell" }
        };

        Sprite Frame(string art)
        {
            if (frames.TryGetValue(art, out var sprite)) return sprite;
            if (Plates.TryGetValue(art, out var key)) sprite = paintings.Picture(key);
            if (sprite == null)
            {
                if (art == "story_shelter") sprite = Frame("story_candy");
                else sprite = Art.Get(!Art.Has(art) && ArtFallback.TryGetValue(art, out var fallback) ? fallback : art);
            }
            return frames[art] = sprite;
        }

        IEnumerator PrepareFrames(Chapter chapter)
        {
            foreach (var slide in chapter.slides)
            {
                if (skipAll) yield break;
                if (frames.ContainsKey(slide.art)) continue;
                yield return null;
                if (!skipAll) Frame(slide.art);
            }
        }

        // ───────────── 版式常量（参考分辨率 1920×1080）─────────────
        const float BarH = 84f;
        const float PanelW = 1480f, PanelH = 214f, PanelBottom = 96f;
        const float TextW = 1380f;

        // 关键词描金 / 描朱（字幕富文本着色；只影响显示，打字机仍按可见字符推进）
        static readonly string[] KeyGold = { "慧眼", "无相", "名字", "倒影", "红围巾", "发夹", "无锋", "铜镜", "钟楼", "命门", "一夜", "记忆碎片" };
        static readonly string[] KeyRed = { "汐" };
        const string ColGold = "#f4c97f", ColRed = "#ff8563";

        // ───────────── 界面引用 ─────────────
        RectTransform root, stage, atmoRoot, cardRoot, cardShakeRoot, panelRoot;
        Image imgCur, imgIn, tint, vig, fade, barTop, barBot, grain;
        Image panelBg, panelBar, nextInd;
        CanvasGroup panelGroup;
        TextMeshProUGUI spk, txt, topLabel, hintTxt;
        Image cardBg, cardInk, cardLine, cardSeal, cardSplat, cardRing, cardOrnTop, cardOrnBot;
        Image[] cardSmoke = new Image[4];
        float[] cardSmokeVx = new float[4];
        TextMeshProUGUI cardKicker, cardTitle, cardSub;
        readonly List<Image> pips = new List<Image>();
        Material wipeMat, cardWipeMat;
        const string ModeProp = "_Mode", ProgProp = "_Progress", SeedProp = "_Seed";

        // 光束（每个 mood 配置 0..3 条）
        class Ray { public Image img; public float alpha, phase, speed, sway; }
        readonly Ray[] rays = new Ray[3];
        float grainT;

        // ───────────── 运行时状态 ─────────────
        bool advance, skipAll, typingDone;
        Vector3 cam;
        string curArt = "";
        Slide curSlide;
        float slideT, shotDuration, atmoT, indT, camPulse, camRoll;
        string runId = "intro", runNext = "";
        bool noLoad, endingMode, firstSlide = true;
        int slideIdx, slideCount, curPip = -1;
        string mode = "init";
        int typedShown, typedTotal;
        string curMood = "cool";

        // ───────────── 氛围粒子 ─────────────
        class P
        {
            public RectTransform rt; public Image img;
            public Vector2 pos, vel;
            public float size, phase, sway, alpha, age, life;
            public Color col;
            public int kind;      // 0 光尘/余烬　1 雨丝　2 流雾　3 水纹
        }
        readonly List<P> particles = new List<P>();
        Sprite streak;

        // ═════════════════════ 启动 ═════════════════════
        void Start()
        {
            JTBootstrap.Ensure(); TimeFX.ResetAll(); Cursor.visible = true;
            I = this;
            var c = UIKit.MakeCanvas("StoryCanvas", 10, transform, interactive: false);
            UIKit.EnsureEventSystem();
            root = (RectTransform)c.transform;

            runId = GameSession.storyId; runNext = GameSession.storyNext;
#if !UNITY_WEBGL
            // 测试参数只在桌面端读取（WebGL 浏览器里没有命令行）
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-jt-story" && i + 1 < args.Length) { runId = args[i + 1]; runNext = ""; }
                if (args[i] == "-jt-story-noload") noLoad = true;
            }
#endif
            if (string.IsNullOrEmpty(runId)) runId = "intro";
            endingMode = runId == "ending";

            BuildUI();
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            paintings.Release();
            frames.Clear();
            if (I == this) I = null;
            if (wipeMat != null) Destroy(wipeMat);
            if (cardWipeMat != null) Destroy(cardWipeMat);
        }

        // ═════════════════════ 界面构建 ═════════════════════
        Image MakeStageImage(string name)
        {
            var img = UIKit.Img(stage, name, null, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920, 1080));
            img.raycastTarget = false;
            return img;
        }

        static Image Full(Transform parent, string name, Sprite sprite, Color col)
        {
            var rt = UIKit.Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = col; img.raycastTarget = false;
            return img;
        }

        Image MakeBar(string name, bool top)
        {
            // 横向撑满画布（任意宽高比都贴边），纵向固定 BarH；初始藏在屏幕外，BarsSlide 时滑入
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f); rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, BarH); rt.anchoredPosition = new Vector2(0f, top ? BarH : -BarH);
            var img = go.AddComponent<Image>(); img.color = new Color(0.02f, 0.025f, 0.035f, 1f); img.raycastTarget = false;
            // 黑边内侧的金色发丝线
            var hair = UIKit.Rect("hair", go.transform, new Vector2(0f, top ? 0f : 1f), Vector2.zero, new Vector2(0f, 2f), new Vector2(0.5f, top ? 0f : 1f));
            hair.anchorMin = new Vector2(0f, top ? 0f : 1f); hair.anchorMax = new Vector2(1f, top ? 0f : 1f);
            hair.anchoredPosition = Vector2.zero; hair.sizeDelta = new Vector2(0f, 2f);
            var hi = hair.gameObject.AddComponent<Image>(); hi.color = new Color(0.86f, 0.72f, 0.45f, 0.28f); hi.raycastTarget = false;
            return img;
        }

        void BuildUI()
        {
            var inkMat = Resources.Load<Material>("UI_InkWipe");
            if (inkMat != null) { wipeMat = new Material(inkMat); wipeMat.SetFloat(ModeProp, 0f); }

            // —— 舞台：插画（双层：旧图 + 墨染显影的新图）+ 色调 + 光束 + 粒子 + 暗角 + 颗粒 ——
            stage = UIKit.Stretch("stage", root);
            imgCur = MakeStageImage("imgCur");
            imgIn = MakeStageImage("imgIn"); imgIn.color = new Color(1, 1, 1, 1); imgIn.gameObject.SetActive(false);
            if (wipeMat != null) imgIn.material = wipeMat;
            tint = Full(stage, "tint", null, new Color(0, 0, 0, 0));
            for (int i = 0; i < rays.Length; i++)
            {
                var r = UIKit.Img(stage, "ray" + i, Art.Get("ui_rays"), new Color(1, 1, 1, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 1200));
                r.raycastTarget = false;
                rays[i] = new Ray { img = r };
            }
            atmoRoot = UIKit.Stretch("atmo", stage);
            vig = Full(stage, "vig", Art.Get("ui_vignette"), new Color(0.01f, 0.015f, 0.03f, 0.55f));
            var gs = Art.Get("ui_grain");
            if (gs != null)
            {
                grain = UIKit.Img(stage, "grain", gs, new Color(0.86f, 0.92f, 1f, 0.055f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920 + 384, 1080 + 384));
                grain.type = Image.Type.Tiled; grain.raycastTarget = false;
            }

            // —— 宽银幕黑边 + 章节名 / 进度点 / 操作提示 ——
            barTop = MakeBar("barTop", true);
            barBot = MakeBar("barBot", false);
            topLabel = UIKit.Text(barTop.transform, "chapter", "", 28, new Color(0.96f, 0.82f, 0.59f, 1f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(800, 40), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative, new Vector2(0, 0.5f));
            hintTxt = UIKit.Text(barBot.transform, "hint", "单击 / 空格：继续　　Esc：跳过", 26, new Color(0.86f, 0.89f, 0.95f, 0.92f), new Vector2(1, 0.5f), new Vector2(-46, 0), new Vector2(700, 34), TextAlignmentOptions.MidlineRight, JTFonts.Body, new Vector2(1, 0.5f));

            // —— 字幕面板 ——
            panelRoot = UIKit.Rect("panel", root, new Vector2(0.5f, 0f), new Vector2(0, PanelBottom), new Vector2(PanelW, PanelH), new Vector2(0.5f, 0f));
            panelGroup = panelRoot.gameObject.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f; panelGroup.blocksRaycasts = false; panelGroup.interactable = false;
            panelBg = UIKit.Img(panelRoot, "bg", Art.Get("ui_banner"), new Color(0.022f, 0.042f, 0.072f, 0.98f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            if (panelBg.sprite != null && panelBg.sprite.border.sqrMagnitude > 0f) panelBg.type = Image.Type.Sliced;
            foreach (float edge in new[] { 0f, 1f })
            {
                var at = new Vector2(0.5f, edge);
                UIKit.Img(panelRoot, "gilt", Art.Get("ui_brush"), new Color(0.94f, 0.74f, 0.46f, 0.68f), at, Vector2.zero, new Vector2(PanelW, 4f));
                UIKit.Img(panelRoot, "corner", Art.Get("ui_diamond"), UIKit.Gold, new Vector2(0f, edge), new Vector2(26f, 0), new Vector2(12, 12));
            }
            panelBar = UIKit.Img(panelRoot, "bar", null, new Color(0.85f, 0.22f, 0.13f, 0.9f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(4f, PanelH - 64f), new Vector2(0.5f, 0.5f));
            spk = UIKit.Text(panelRoot, "spk", "", 32, new Color(0.93f, 0.32f, 0.22f, 1f), new Vector2(0, 1), new Vector2(52, -16), new Vector2(700, 40), TextAlignmentOptions.MidlineLeft, JTFonts.Brush, new Vector2(0, 1));
            txt = UIKit.Text(panelRoot, "txt", "", 38, new Color(0.95f, 0.93f, 0.86f, 1f), new Vector2(0, 1), new Vector2(52, -40), new Vector2(TextW, 130), TextAlignmentOptions.TopLeft, JTFonts.Narrative, new Vector2(0, 1));
            nextInd = UIKit.Img(panelRoot, "next", Art.Get("ui_diamond"), new Color(0.9f, 0.26f, 0.16f, 0f), new Vector2(1, 0), new Vector2(-30, 20), new Vector2(22, 22), new Vector2(1, 0));

            // —— 章节题卡（墨幕使用墨染材质：退出时按噪声溶解，不再和插画叠影）——
            cardRoot = UIKit.Stretch("card", root);
            var cardCg = cardRoot.gameObject.AddComponent<CanvasGroup>(); cardCg.alpha = 1f; cardCg.blocksRaycasts = false;
            cardBg = Full(cardRoot, "bg", null, new Color(0.03f, 0.036f, 0.05f, 1f));
            if (inkMat != null)
            {
                cardWipeMat = new Material(inkMat);
                cardWipeMat.SetFloat(ModeProp, 1f); cardWipeMat.SetFloat(ProgProp, 0f); cardWipeMat.SetFloat(SeedProp, 4.2f);
                cardWipeMat.SetColor("_InkColor", new Color(0.008f, 0.010f, 0.016f, 1f));
                cardBg.material = cardWipeMat;
            }
            cardShakeRoot = UIKit.Stretch("shake", cardRoot);
            cardInk = UIKit.Img(cardShakeRoot, "ink", Art.Get("ui_inkblot"), new Color(0.20f, 0.25f, 0.36f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(1240, 620));
            for (int i = 0; i < cardSmoke.Length; i++)
            {
                cardSmoke[i] = UIKit.Img(cardShakeRoot, "smoke" + i, Art.Get("ui_smoke"), new Color(0.62f, 0.72f, 0.88f, 0.06f), new Vector2(0.5f, 0.5f), new Vector2(-700 + i * 470, -140 + i * 96), new Vector2(1300, 460));
                cardSmokeVx[i] = 14f + i * 7f;
            }
            cardOrnTop = UIKit.Img(cardShakeRoot, "ornTop", Art.Get("ui_diamond"), new Color(0.95f, 0.78f, 0.45f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 196), new Vector2(14, 14));
            cardOrnBot = UIKit.Img(cardShakeRoot, "ornBot", Art.Get("ui_diamond"), new Color(0.95f, 0.78f, 0.45f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, -196), new Vector2(14, 14));
            cardKicker = UIKit.Text(cardShakeRoot, "kicker", "", 40, new Color(0.95f, 0.78f, 0.45f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 148), new Vector2(1000, 60), TextAlignmentOptions.Center, JTFonts.Brush);
            cardTitle = UIKit.Text(cardShakeRoot, "title", "", 170, new Color(0.95f, 0.92f, 0.85f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(1500, 230), TextAlignmentOptions.Center, JTFonts.Brush);
            cardLine = UIKit.Img(cardShakeRoot, "line", Art.Get("ui_brush"), new Color(0.85f, 0.22f, 0.13f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -112), new Vector2(640, 19));
            if (cardLine.sprite != null) { cardLine.type = Image.Type.Filled; cardLine.fillMethod = Image.FillMethod.Horizontal; cardLine.fillAmount = 0f; }
            cardSub = UIKit.Text(cardShakeRoot, "sub", "", 36, new Color(0.8f, 0.84f, 0.9f, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0, -158), new Vector2(1100, 56), TextAlignmentOptions.Center, JTFonts.Narrative);
            cardSeal = UIKit.Img(cardShakeRoot, "seal", Art.Get("ui_seal"), new Color(1f, 1f, 1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(330, -150), new Vector2(84, 84));
            cardSeal.rectTransform.localRotation = Quaternion.Euler(0, 0, -6f);
            cardRing = UIKit.Img(cardShakeRoot, "sealRing", Art.Get("ui_ring"), new Color(0.92f, 0.26f, 0.16f, 0f), new Vector2(0.5f, 0.5f), new Vector2(330, -150), new Vector2(84, 84));
            cardSplat = UIKit.Img(cardShakeRoot, "sealSplat", Art.Get("ui_splatter"), new Color(0.86f, 0.2f, 0.12f, 0f), new Vector2(0.5f, 0.5f), new Vector2(330, -150), new Vector2(84, 84));
            cardRoot.gameObject.SetActive(false);

            // —— 全屏淡入淡出（最上层）——
            fade = Full(root, "fade", null, Color.black);
        }

        // ═════════════════════ 剧本 ═════════════════════
        static Chapter GetChapter(string id)
        {
            switch (id)
            {
                case "act2": return Act2();
                case "act3": return Act3();
                case "ending": return Ending();
                default: return Intro();
            }
        }

        /// <summary>序章 · 钟楼（子时 · 雾起）—— 汐失踪、钟楼自鸣、守瞳人借眼、主题句、一夜之约。</summary>
        static Chapter Intro()
        {
            return new Chapter
            {
                id = "intro", kicker = "序章", title = "钟楼", sub = "子时 · 雾起", mood = "cool", ambience = 1,
                slides = new[]
                {
                    new Slide { art = "story_1", shot = S(-0.15f, -0.05f, 1.05f, 0.30f, 0.08f, 1.16f), hold = 2.5f,
                        text = "三年前，妹妹汐在雾里失踪了。整座城都忘了她，只有澜还记得——因为她偷偷留下了汐的一缕头发，和半块铜镜。" },
                    new Slide { art = "story_1", shot = S(0.30f, 0.08f, 1.16f, -0.55f, 0.35f, 1.26f), hold = 2.4f,
                        text = "三年后的今夜，雾忽然浓了。停摆许久的旧钟，自己敲响了一声。澜握紧那柄没有刃的断刀“无锋”，推开了钟楼的门。" },
                    new Slide { art = "story_tower", shot = S(0.0f, -0.30f, 1.04f, 0.0f, 0.42f, 1.20f), hold = 2.4f,
                        text = "钟楼里，巨大的齿轮一节节咬合，钟摆在雾中摇晃。她沿着最旧的旋梯一直往上，在钟影最深处，看见一个人等在那里。" },
                    new Slide { art = "story_2", shot = S(0.0f, -0.05f, 1.04f, -0.25f, 0.12f, 1.16f), hold = 2.4f,
                        text = "守瞳人从钟影里走了出来。他很高，很静，一身黑衣，兜帽下没有眼睛。" },
                    new Slide { art = "story_2", shot = S(-0.25f, 0.12f, 1.16f, 0.05f, 0.10f, 1.26f), hold = 2.6f, speaker = "守瞳人",
                        text = "“雾的心脏叫无相。它不吃人，只吃名字——被吃掉名字的人，会慢慢忘记自己是谁，最后只剩一张空白的脸。”" },
                    new Slide { art = "story_2", shot = S(0.05f, 0.10f, 1.26f, -0.15f, 0.05f, 1.34f), hold = 2.8f, speaker = "守瞳人",
                        text = "“我可以借你一双慧眼，让你看见它的命门。但你要记住：慧眼不是恩赐，是借来的。看清真相的每一秒，都要用命来还。天亮之前，必须归还。”" },
                    new Slide { art = "story_2", shot = S(-0.15f, 0.05f, 1.34f, 0.02f, -0.02f, 1.10f), hold = 2.6f, speaker = "澜",
                        text = "“……我答应。”" },
                    new Slide { art = "story_1", shot = S(0.35f, 0.22f, 1.22f, 0.0f, 0.0f, 1.02f), hold = 2.6f,
                        text = "子时起雾，卯时雾退。她只有一夜——穿过钟楼，穿过镜街，赶在天亮之前，把被雾吃掉的名字夺回来。" },
                }
            };
        }

        /// <summary>第二幕 · 镜街（丑时 · 雾浓）—— 倒影里的汐、买糖与躲雨的记忆、发簪、倒影里的路。</summary>
        static Chapter Act2()
        {
            return new Chapter
            {
                id = "act2", kicker = "第二幕", title = "镜街", sub = "丑时 · 雾浓", mood = "rain", ambience = 2,
                slides = new[]
                {
                    new Slide { art = "story_3", shot = S(-0.05f, 0.42f, 1.06f, 0.05f, -0.25f, 1.16f), hold = 2.4f,
                        text = "镜街被积水淹了半截。雾浓得化不开，霓虹落进水里，整条街像是被倒了过来。" },
                    new Slide { art = "story_3", shot = S(0.05f, -0.25f, 1.16f, 0.55f, 0.06f, 1.28f), hold = 2.6f,
                        text = "倒影里，一个小小的身影冲她招了招手。红棉袄，丸子头——是汐。" },
                    new Slide { art = "story_candy", shot = S(0.05f, 0.0f, 1.04f, -0.35f, 0.04f, 1.20f), hold = 2.6f,
                        text = "记忆碎片一片片浮起来：汐站在糖摊前仰着脸挑糖，糖纸被雨打湿，她却笑得像是捡到了月亮。" },
                    new Slide { art = "story_shelter", shot = S(0.15f, 0.0f, 1.10f, -0.30f, 0.18f, 1.22f), hold = 2.6f,
                        text = "也记得钟楼的雨天。汐缩在红围巾里躲雨，说姐姐的围巾，比炉火还暖。" },
                    new Slide { art = "story_3", shot = S(0.55f, 0.06f, 1.28f, -0.35f, -0.45f, 1.30f), hold = 2.8f,
                        text = "再后来，雾漫上来了。汐被吞没时喊的，是她的名字。澜蹲下身，指尖刚碰到水面，倒影就碎了——只剩一圈水纹，和半枚生锈的发夹。" },
                    new Slide { art = "story_3", shot = S(-0.35f, -0.45f, 1.30f, 0.0f, 0.0f, 1.12f), hold = 2.8f, speaker = "守瞳人",
                        text = "“雾会藏起真实的路，却藏不住倒影。睁眼去看——水里的路，比岸上的更诚实。”" },
                    new Slide { art = "story_3", shot = S(0.0f, 0.0f, 1.12f, 0.35f, 0.05f, 1.05f), hold = 2.4f,
                        text = "澜把发夹别进衣襟，握紧了无锋。远处，雾最浓的地方，隐约传来一声钟响。" },
                }
            };
        }

        /// <summary>第三幕 · 无相之庭（寅时 · 雾锁重楼）—— 群面、汐的那一张、无相的劝诱与澜的回答。</summary>
        static Chapter Act3()
        {
            return new Chapter
            {
                id = "act3", kicker = "第三幕", title = "无相之庭", sub = "寅时 · 雾锁重楼", mood = "crimson", ambience = 3,
                slides = new[]
                {
                    new Slide { art = "story_4", shot = S(0.0f, 0.15f, 1.04f, 0.0f, 0.54f, 1.14f), hold = 2.4f,
                        text = "钟楼的最深处，是无相之庭。枯井之上，盘踞着一尊十二米高的无面之神。" },
                    new Slide { art = "story_4", shot = S(0.0f, 0.54f, 1.14f, -0.55f, 0.24f, 1.28f), hold = 2.4f,
                        text = "它身上挂着整座城的脸。每一张面具背后，都是一个被雾吃掉的名字。" },
                    new Slide { art = "story_4", shot = S(-0.55f, 0.24f, 1.28f, 0.16f, 0.80f, 1.36f), hold = 2.6f,
                        text = "澜一张一张地找过去。其中一张，是汐。" },
                    new Slide { art = "story_4", shot = S(0.16f, 0.80f, 1.36f, 0.20f, 0.89f, 1.46f), hold = 2.8f, speaker = "无相",
                        text = "“你来了。留下来吧——留下眼睛，留在雾里，你就永远记得她。”" },
                    new Slide { art = "story_4", shot = S(0.20f, 0.89f, 1.46f, -0.05f, 0.60f, 1.20f), hold = 2.8f, speaker = "澜",
                        text = "“我会记得她。但不是用你的雾，也不是借来的眼睛。”" },
                    new Slide { art = "story_4", shot = S(-0.05f, 0.60f, 1.20f, 0.0f, -0.05f, 1.03f), hold = 2.6f,
                        text = "远处，天边还没有亮。澜举起无锋，朝着那尊没有脸的神，迈出了最后一步。" },
                }
            };
        }

        /// <summary>尾声 · 黎明（卯时 · 雾退）—— 雾散城复色、归还眼睛、喊出名字、远处回头、“这一次，我记得你。”</summary>
        static Chapter Ending()
        {
            return new Chapter
            {
                id = "ending", kicker = "尾声", title = "黎明", sub = "卯时 · 雾退", mood = "dawn", ambience = 3,
                slides = new[]
                {
                    new Slide { art = "story_dawn_city", shot = S(0.0f, 0.10f, 1.05f, 0.0f, 0.26f, 1.18f), hold = 2.6f,
                        text = "面具落尽，雾散了。停摆三年的旧钟，在晨光里轻轻响了一声。" },
                    new Slide { art = "story_dawn_city", shot = S(0.0f, 0.26f, 1.18f, 0.35f, -0.10f, 1.12f), hold = 2.6f,
                        text = "城市重新有了颜色。青瓦、灯笼、湿亮的石板路——所有被吃掉的名字，一件一件回到了原处。" },
                    new Slide { art = "story_return", shot = S(-0.10f, 0.05f, 1.05f, 0.35f, 0.06f, 1.18f), hold = 2.8f,
                        text = "澜把借来的眼睛还给了守瞳人。从那一刻起，她的世界只剩下黑白。" },
                    new Slide { art = "story_5", shot = S(-0.25f, 0.05f, 1.08f, -0.40f, 0.12f, 1.22f), hold = 2.8f,
                        text = "可她说，没关系。黑白里也认得出钟楼，认得出红围巾，认得出回家的路。" },
                    new Slide { art = "story_5", shot = S(-0.40f, 0.12f, 1.22f, 0.38f, 0.08f, 1.18f), hold = 2.8f,
                        text = "她站在钟楼顶上，冲着满城晨雾，轻轻喊出了一个名字——“汐——”" },
                    new Slide { art = "story_5", shot = S(0.38f, 0.08f, 1.18f, 0.0f, 0.0f, 1.04f), hold = 3.0f,
                        text = "远处，有人回过了头。这一次，不只她记得——整座城，都记得。" },
                    new Slide { art = "story_5", shot = S(0.0f, 0.0f, 1.04f, 0.0f, 0.02f, 1.12f), hold = 3.6f, speaker = "澜",
                        text = "“这一次，我记得你。”" },
                }
            };
        }

        // ═════════════════════ 主流程 ═════════════════════
        IEnumerator Run()
        {
            var ch = GetChapter(runId);
            if (AudioManager.I != null) AudioManager.I.PlayMusicOnce(endingMode ? "mus_ending" : "mus_story", 0.85f);
            if (AudioManager.I != null) AudioManager.I.SetAmbience(ch.ambience);

            // 第一张图先就位（题卡墨幕背后），并铺好氛围层
            curArt = ch.slides[0].art;
            imgCur.sprite = Frame(curArt); imgCur.color = Color.white;
            StartCoroutine(PrepareFrames(ch));
            cardBg.sprite = imgCur.sprite;
            var fit = cardBg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = imgCur.sprite != null ? imgCur.sprite.rect.width / imgCur.sprite.rect.height : 16f / 9f;
            cardBg.color = new Color(0.26f, 0.27f, 0.31f, 1f);
            cam = From(ch.slides[0].shot); ApplyCam(imgCur, Breathe(cam));
            SetMood(ch.mood);
            topLabel.text = ch.kicker + " · " + ch.title;
            BuildPips(ch.slides.Length);

            // 淡入起点：尾声从晨光白接入，其余从墨黑接入
            Color startCol = endingMode ? new Color(0.98f, 0.92f, 0.78f, 1f) : new Color(0.03f, 0.035f, 0.05f, 1f);
            fade.color = startCol;
            yield return PlayCard(ch);

            if (!skipAll) yield return BarsSlide(true, 0.6f);

            for (int i = 0; i < ch.slides.Length; i++)
            {
                if (skipAll) break;
                curSlide = ch.slides[i]; slideIdx = i; slideCount = ch.slides.Length;
                SetPip(i);
                yield return PlaySlide(ch.slides[i]);
            }

            mode = "outro";
            if (skipAll)
            {
                panelGroup.alpha = 0f; typingDone = false; BarOffset(0f);
                yield return FadeTo(1f, 0.45f);
            }
            else
            {
                yield return BarsSlide(false, 0.5f);
                yield return PanelFade(0f, 0.45f);
                if (endingMode)
                {
                    // 尾声：最后一句多留一拍，化入晨光白，再慢慢沉入墨色进入结算
                    yield return new WaitForSecondsRealtime(0.9f);
                    Color gold = new Color(0.98f, 0.92f, 0.80f, 1f), ink = new Color(0.02f, 0.02f, 0.03f, 1f);
                    yield return FadeToColor(gold, 0.9f);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return FadeToColor(ink, 0.65f);
                }
                else yield return FadeTo(1f, 0.6f);
            }

            if (AudioManager.I != null) { AudioManager.I.StopMusic(1f); AudioManager.I.SetAmbience(0); }
            mode = "done";
            if (noLoad) { Debug.Log("[Story] done id=" + runId); yield break; }

            if (endingMode)
            {
                GameSession.finalHp = GameSession.carryHp > 0 ? GameSession.carryHp : 50f;
                bool done = false;
                MenuScreens.ShowResults(() => done = true);
                while (!done) yield return null;
                GameSession.ResetRun();
                SceneFlow.Load("Title", 0.8f);
            }
            else SceneFlow.Load(string.IsNullOrEmpty(runNext) ? "Act1_ClockTower" : runNext, 0.6f);
        }

        // ═════════════════════ 章节题卡 ═════════════════════
        static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0) sb.Append('　'); sb.Append(s[i]); }
            return sb.ToString();
        }

        static float Sm(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }

        IEnumerator PlayCard(Chapter ch)
        {
            mode = "card";
            cardRoot.gameObject.SetActive(true);
            cardKicker.text = Spaced(ch.kicker); cardTitle.text = ch.title; cardSub.text = ch.sub;
            // 标题字数多时（如「无相之庭」四字）把印章与迸墨往外让，避免压住标题
            float sealX = 330f + Mathf.Max(0, (ch.title ?? "").Length - 2) * 64f;
            if (cardSeal != null) cardSeal.rectTransform.anchoredPosition = new Vector2(sealX, -150f);
            if (cardRing != null) cardRing.rectTransform.anchoredPosition = new Vector2(sealX, -150f);
            if (cardSplat != null) cardSplat.rectTransform.anchoredPosition = new Vector2(sealX, -150f);
            Color gold = new Color(0.95f, 0.78f, 0.45f), cream = new Color(0.95f, 0.92f, 0.85f), mist = new Color(0.8f, 0.84f, 0.9f), cin = new Color(0.85f, 0.22f, 0.13f);
            Color startFade = fade.color;
            float t = 0f;
            const float HoldEnd = 3.35f, TextOut = 0.34f, Dissolve = 0.88f;
            float total = HoldEnd + TextOut + Dissolve;
            float stampT = -1f, bellAt = -1f;
            if (cardWipeMat != null) { cardWipeMat.SetFloat(ProgProp, 0f); cardWipeMat.SetFloat(SeedProp, 2.7f + ch.title.Length * 0.37f); }
            while (t < total)
            {
                float dt = Time.unscaledDeltaTime;
                if (advance && t > 0.5f) { advance = false; t = Mathf.Max(t, HoldEnd); }
                t += dt;
                if (skipAll) t = total;

                // 1. 屏幕淡入（从墨黑 / 晨光白）：最初 0.7s 盖在墨幕与题卡之上
                float fo = 1f - Sm(t / 0.7f);
                fade.color = new Color(startFade.r, startFade.g, startFade.b, Mathf.Max(fo, 0f));

                // 2. 退场：题卡内容先淡出上浮，随后墨幕按噪声溶解露出插画
                float outK = 1f - Sm((t - HoldEnd) / TextOut);
                float contentK = outK;
                float drift = -14f * Sm((t - HoldEnd) / TextOut);
                cardShakeRoot.anchoredPosition = new Vector2(0f, drift);
                if (cardWipeMat != null)
                {
                    float p = Mathf.Clamp01((t - HoldEnd - TextOut * 0.45f) / (Dissolve + TextOut * 0.55f));
                    cardWipeMat.SetFloat(ProgProp, Sm(p));
                }
                else if (cardBg != null) cardBg.color = new Color(0.03f, 0.036f, 0.05f, Sm(t / 0.4f) * outK);

                if (bellAt < 0f && t >= 0.28f) { bellAt = t; Sfx.Play("bell_toll_far", 0.85f); }

                // 3. 背景柔墨团：缓缓聚拢、呼吸
                if (cardInk != null)
                {
                    float ik = Sm((t - 0.05f) / 0.9f) * contentK;
                    cardInk.color = new Color(0.20f, 0.25f, 0.36f, 0.62f * ik);
                    float isz = Mathf.Lerp(0.86f, 1f, EaseOut((t - 0.05f) / 1.2f)) * (1f + 0.03f * Mathf.Sin(t * 0.6f));
                    cardInk.rectTransform.localScale = new Vector3(isz, isz, 1f);
                }

                // 4. 章节小标（金）+ 上下小菱形
                var kc = gold; kc.a = Sm((t - 0.05f) / 0.45f) * contentK;
                cardKicker.color = kc; cardKicker.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(120f, 148f, EaseOut((t - 0.05f) / 0.6f)));
                var oc = gold; oc.a = 0.75f * Sm((t - 0.10f) / 0.5f) * contentK;
                cardOrnTop.color = oc; cardOrnBot.color = oc;
                cardOrnTop.rectTransform.localScale = Vector3.one * (0.8f + 0.2f * Mathf.Sin(atmoT * 2.1f));
                cardOrnBot.rectTransform.localScale = Vector3.one * (0.8f + 0.2f * Mathf.Sin(atmoT * 2.1f + 1.4f));

                // 5. 毛笔标题：由略小、字距略宽处落定，带一点呼吸起伏
                var tc = cream; tc.a = Sm((t - 0.18f) / 0.6f) * contentK;
                cardTitle.color = tc;
                float tsc = Mathf.Lerp(0.93f, 1f, EaseOut((t - 0.18f) / 0.9f)) * (1f + 0.02f * Mathf.Clamp01((t - 1.2f) / 2.0f));
                cardTitle.rectTransform.localScale = new Vector3(tsc, tsc, 1f);
                cardTitle.rectTransform.anchoredPosition = new Vector2(0, 8 + Mathf.Sin(t * 0.9f) * 2f + drift);
                cardTitle.characterSpacing = Mathf.Lerp(16f, 0f, EaseOut((t - 0.18f) / 0.8f));

                // 6. 朱砂干笔线：从左向右扫出
                float lk = EaseOut((t - 0.70f) / 0.5f);
                if (cardLine.sprite != null) cardLine.fillAmount = lk;
                else cardLine.rectTransform.sizeDelta = new Vector2(420f * lk, 3f);
                var lc = cin; lc.a = 0.95f * contentK; cardLine.color = lc;

                // 7. 副标
                var sc = mist; sc.a = Sm((t - 0.88f) / 0.45f) * 0.92f * contentK;
                cardSub.color = sc; cardSub.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-186f, -158f, EaseOut((t - 0.88f) / 0.5f)) + drift);

                // 8. 盖印：盖下 + 墨点迸溅 + 扩散圈 + 轻微震屏
                if (t >= 1.28f && stampT < 0f) { stampT = t; Sfx.Play("stamp", 0.9f, 0.86f); }
                if (stampT >= 0f)
                {
                    float k = Mathf.Clamp01((t - stampT) / 0.22f);
                    float ss = Mathf.Lerp(2.4f, 1f, EaseOut(k));
                    cardSeal.rectTransform.localScale = new Vector3(ss, ss, 1f);
                    cardSeal.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 1.8f) * contentK);
                    float bk = Mathf.Clamp01((t - stampT) / 0.55f);
                    if (cardSplat != null)
                    {
                        float sz = Mathf.Lerp(0.55f, 1.95f, EaseOut(bk));
                        cardSplat.rectTransform.localScale = new Vector3(sz, sz, 1f);
                        cardSplat.rectTransform.localRotation = Quaternion.Euler(0, 0, 14f + bk * 10f);
                        cardSplat.color = new Color(0.88f, 0.2f, 0.12f, Mathf.Pow(1f - bk, 1.6f) * 0.85f * contentK);
                    }
                    if (cardRing != null)
                    {
                        float rk = Mathf.Clamp01((t - stampT) / 0.45f);
                        float rs = Mathf.Lerp(0.8f, 3.1f, EaseOut(rk));
                        cardRing.rectTransform.localScale = new Vector3(rs, rs, 1f);
                        cardRing.color = new Color(0.95f, 0.3f, 0.18f, (1f - rk) * 0.55f * contentK);
                    }
                    float sh = t - stampT;
                    if (sh < 0.5f)
                    {
                        float amp = 9f * Mathf.Exp(-sh * 10f);
                        cardShakeRoot.anchoredPosition = new Vector2(Mathf.Sin(sh * 92f) * amp, drift + Mathf.Cos(sh * 71f) * amp * 0.7f);
                    }
                }
                else
                {
                    cardSeal.color = new Color(1f, 1f, 1f, 0f);
                    if (cardSplat != null) cardSplat.color = new Color(0.88f, 0.2f, 0.12f, 0f);
                    if (cardRing != null) cardRing.color = new Color(0.95f, 0.3f, 0.18f, 0f);
                }
                yield return null;
            }
            cardRoot.gameObject.SetActive(false);
            fade.color = new Color(startFade.r, startFade.g, startFade.b, 0f);
        }

        // ═════════════════════ 黑边 ═════════════════════
        void BarOffset(float k)
        {
            // k: 0 收起（藏在屏幕外） 1 展开
            barTop.rectTransform.anchoredPosition = new Vector2(0, BarH * (1f - k));
            barBot.rectTransform.anchoredPosition = new Vector2(0, -BarH * (1f - k));
        }

        IEnumerator BarsSlide(bool show, float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Sm(t / dur);
                BarOffset(show ? k : 1f - k);
                yield return null;
            }
            BarOffset(show ? 1f : 0f);
        }

        // ═════════════════════ 字幕面板 ═════════════════════
        static Color SpeakerColor(string who)
        {
            if (string.IsNullOrEmpty(who)) return new Color(0.86f, 0.74f, 0.5f);
            if (who.Contains("守瞳")) return new Color(0.87f, 0.76f, 0.52f);
            if (who.Contains("无相")) return new Color(0.9f, 0.42f, 0.36f);
            return new Color(0.95f, 0.34f, 0.24f);
        }

        /// <summary>把正文里的关键词包上颜色标签，返回可见字符表（打字机按可见字符推进，TMP 的 maxVisibleCharacters 不数标签）。</summary>
        static string RichWrap(string plain, out List<char> vis)
        {
            vis = new List<char>();
            if (string.IsNullOrEmpty(plain)) return "";
            var sb = new System.Text.StringBuilder(plain.Length + 64);
            int i = 0;
            while (i < plain.Length)
            {
                string hit = null; string col = null;
                foreach (var k in KeyGold)
                    if (k.Length > 0 && i + k.Length <= plain.Length && string.CompareOrdinal(plain, i, k, 0, k.Length) == 0) { if (hit == null || k.Length > hit.Length) { hit = k; col = ColGold; } }
                foreach (var k in KeyRed)
                    if (k.Length > 0 && i + k.Length <= plain.Length && string.CompareOrdinal(plain, i, k, 0, k.Length) == 0) { if (hit == null || k.Length > hit.Length) { hit = k; col = ColRed; } }
                if (hit != null)
                {
                    sb.Append("<color=").Append(col).Append('>').Append(hit).Append("</color>");
                    for (int j = 0; j < hit.Length; j++) vis.Add(hit[j]);
                    i += hit.Length;
                }
                else
                {
                    sb.Append(plain[i]); vis.Add(plain[i]); i++;
                }
            }
            return sb.ToString();
        }

        List<char> visChars;

        void SetupText(Slide s)
        {
            typingDone = false; typedShown = 0;
            string rich = RichWrap(s.text ?? "", out visChars);
            typedTotal = visChars.Count;
            spk.text = s.speaker ?? "";
            Color sc = SpeakerColor(s.speaker);
            spk.color = sc;
            if (panelBar != null) panelBar.color = new Color(sc.r, sc.g, sc.b, string.IsNullOrEmpty(s.speaker) ? 0.35f : 0.92f);
            txt.text = rich; txt.maxVisibleCharacters = 0;
            bool hasSpk = !string.IsNullOrEmpty(s.speaker);
            float textH = txt.GetPreferredValues(rich, TextW, 0f).y;
            float topPad = hasSpk ? 60f : 22f;
            float avail = PanelH - topPad - 18f;
            float y = -(topPad + Mathf.Max(0f, (avail - textH) * 0.5f));
            txt.rectTransform.anchoredPosition = new Vector2(52, y);
            txt.rectTransform.sizeDelta = new Vector2(TextW, textH + 12f);
        }

        IEnumerator PanelFade(float target, float dur)
        {
            float from = panelGroup.alpha, t = 0f;
            if (dur <= 0.001f) { panelGroup.alpha = target; yield break; }
            while (t < dur && !skipAll)
            {
                t += Time.unscaledDeltaTime;
                panelGroup.alpha = Mathf.Lerp(from, target, Sm(t / dur));
                yield return null;
            }
            panelGroup.alpha = skipAll ? 0f : target;
        }

        // ═════════════════════ 单镜 ═════════════════════
        IEnumerator PlaySlide(Slide s)
        {
            bool sameArt = curArt == s.art;
            Vector3 from = From(s.shot);
            int chars = (s.text ?? "").Length;
            shotDuration = Mathf.Clamp(s.hold + chars * 0.097f, 3.2f, 8.5f);
            mode = "transition";

            if (firstSlide)
            {
                // 题卡墨幕背后已经铺好了第一张图与镜头起点
                firstSlide = false;
            }
            else if (!sameArt)
            {
                yield return PanelFade(0f, 0.14f);
                if (skipAll) yield break;
                yield return InkRevealArt(s.art, from);
                curArt = s.art;
                if (curArt == "story_5")
                {
                    // 还眼后的晨光褪去颜色，保留围巾的朱红。
                    tint.color = Color.clear;
                    foreach (var ray in rays) if (ray.img != null) ray.img.gameObject.SetActive(false);
                    atmoRoot.gameObject.SetActive(false);
                    if (grain != null) grain.color = new Color(1, 1, 1, 0.01f);
                }
            }
            else
            {
                // 同一张插画：镜头沿滑轨缓缓移到下一镜的起点
                yield return PanelFade(0f, 0.14f);
                Vector3 c0 = cam; float g = 0f;
                float gd = Mathf.Clamp(Vector3.Distance(c0, from) * 0.65f, 0.18f, 0.68f);
                while (g < 1f && !skipAll)
                {
                    g += Time.unscaledDeltaTime / gd;
                    cam = Vector3.Lerp(c0, from, Sm(g));
                    ApplyCam(imgCur, Breathe(cam));
                    yield return null;
                }
                cam = from;
            }
            if (skipAll) yield break;

            SetupText(s); // 旧字幕淡出后再换说话人，不在上一镜闪现新题签
            slideT = 0f; camPulse = 0.015f;   // 入镜时轻微一推（镜头脉冲）
            yield return PanelFade(1f, 0.28f);
            if (skipAll) yield break;

            // —— 打字机：按标点停顿，角色台词换提示音音高；关键词描金 ——
            mode = "typing";
            int n = visChars.Count;
            bool hasSpk = !string.IsNullOrEmpty(s.speaker);
            float cps = hasSpk ? 20f : 23f;
            float pitch = BlipPitch(s.speaker), vol = hasSpk ? 0.24f : 0.15f;
            int shown = 0; float tText = 0f, nextAt = 0.10f;
            while (shown < n && !skipAll)
            {
                float dt = Time.unscaledDeltaTime; slideT += dt; tText += dt;
                UpdateCam();
                if (advance)
                {
                    advance = false; shown = n; typedShown = n; txt.maxVisibleCharacters = n;
                    break;
                }
                while (shown < n && tText >= nextAt)
                {
                    char ch = visChars[shown]; shown++; typedShown = shown;
                    txt.maxVisibleCharacters = shown;
                    if (!char.IsWhiteSpace(ch) && !IsPunct(ch) && shown % (hasSpk ? 2 : 3) == 0)
                        Sfx.Play("ui_blip_" + Random.Range(1, 4), vol, pitch);
                    nextAt += 1f / cps + PauseFor(ch);
                }
                yield return null;
            }
            if (skipAll) yield break;

            // —— 等待推进：单击 / 空格 / 回车，或自动停留结束 ——
            txt.maxVisibleCharacters = n; typingDone = true; mode = "hold";
            float hold = s.hold + n * 0.05f, w = 0f;
            while (!skipAll)
            {
                float dt = Time.unscaledDeltaTime; slideT += dt; w += dt;
                UpdateCam();
                if (advance) { advance = false; break; }
                if (w >= hold) break;
                yield return null;
            }
            typingDone = false; mode = "gap";
        }

        static float PauseFor(char c)
        {
            if (c == '，' || c == '、' || c == '；' || c == '：') return 0.11f;
            if (c == '。' || c == '！' || c == '？') return 0.26f;
            if (c == '—' || c == '…') return 0.10f;
            return 0f;
        }

        static bool IsPunct(char c)
        {
            return "，。、；：！？“”‘’「」『』（）《》—…·　 \t".IndexOf(c) >= 0;
        }

        static float BlipPitch(string who)
        {
            if (string.IsNullOrEmpty(who)) return 0.86f;
            if (who.Contains("守瞳")) return 0.72f;
            if (who.Contains("无相")) return 0.62f;
            if (who.Contains("澜")) return 1.02f;
            return 0.85f;
        }

        // 换图「墨染」显影：新图带墨边从中心以噪声纹理化开，旧图保持自身构图在其下；结束后互换。
        IEnumerator InkRevealArt(string art, Vector3 from)
        {
            var sp = Frame(art);
            imgIn.sprite = sp; imgIn.color = new Color(1, 1, 1, 1);
            Vector3 outgoing = cam;
            camPulse = 0.018f;
            ApplyCam(imgCur, Breathe(outgoing));
            ApplyCam(imgIn, Breathe(from));
            imgIn.gameObject.SetActive(true);
            if (wipeMat != null) { wipeMat.SetFloat(ProgProp, 0f); wipeMat.SetFloat(SeedProp, Random.value * 9.7f); }
            Sfx.Play("ink_burst", 0.30f, 1.18f);
            float t = 0f; const float d = 0.86f;
            while (t < d && !skipAll)
            {
                t += Time.unscaledDeltaTime;
                float k = Sm(t / d);
                if (wipeMat != null) wipeMat.SetFloat(ProgProp, k);
                else imgIn.color = new Color(1f, 1f, 1f, k);
                camPulse *= Mathf.Exp(-Time.unscaledDeltaTime * 4f);
                ApplyCam(imgCur, Breathe(outgoing));
                ApplyCam(imgIn, Breathe(from));
                yield return null;
            }
            if (wipeMat != null) wipeMat.SetFloat(ProgProp, 1f);
            imgIn.color = Color.white;
            imgCur.sprite = sp; cam = from; ApplyCam(imgCur, Breathe(cam));
            imgIn.gameObject.SetActive(false);
        }

        // ═════════════════════ 镜头 ═════════════════════
        void ApplyCam(Image img, Vector3 c)
        {
            if (img == null || img.sprite == null) return;
            var rt = img.rectTransform;
            // 每张原画用自己的长宽比，避免非 16:9 画面被拉伸。
            var rect = img.sprite.rect;
            // 手动铺满，避免布局组件在 Canvas 重排时抹掉运镜偏移。
            Vector2 viewport = stage.rect.size;
            float cover = Mathf.Max(viewport.x / rect.width, viewport.y / rect.height);
            if (cover > 0f && rt.sizeDelta != rect.size * cover) rt.sizeDelta = rect.size * cover;
            float z = c.z * (1f + camPulse);
            rt.localScale = new Vector3(z, z, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, camRoll);
            Vector2 disp = rt.rect.size * z;
            Vector2 view = root.rect.size;
            float mx = Mathf.Max(0f, (disp.x - view.x) * 0.5f);
            float my = Mathf.Max(0f, (disp.y - view.y) * 0.5f);
            rt.anchoredPosition = new Vector2(-Mathf.Clamp(c.x, -1f, 1f) * mx * 0.92f, -Mathf.Clamp(c.y, -1f, 1f) * my * 0.92f);
        }

        Vector3 Breathe(Vector3 pose)
        {
            pose.x += Mathf.Sin(atmoT * 0.43f + 0.7f) * 0.018f;
            pose.y += Mathf.Sin(atmoT * 0.55f + 2.1f) * 0.012f;
            return pose;
        }

        void UpdateCam()
        {
            if (curSlide == null) return;
            cam = Vector3.Lerp(From(curSlide.shot), To(curSlide.shot), Sm(slideT / shotDuration));
            camPulse *= Mathf.Exp(-Time.unscaledDeltaTime * 3.6f);
            camRoll = Mathf.Sin(atmoT * 0.33f + 0.4f) * 0.30f + Mathf.Sin(atmoT * 0.21f + 1.3f) * 0.16f;
            ApplyCam(imgCur, Breathe(cam));
        }

        // ═════════════════════ 氛围层 ═════════════════════
        Sprite StreakSprite()
        {
            if (streak != null) return streak;
            int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);      // 0 中心 → 1 边缘
                    float v = (y + 0.5f) / h;                            // 0 底（雨头）→ 1 顶（雨尾）
                    float a = Mathf.Pow(1f - u, 2.2f) * Mathf.Clamp01(v * 14f) * (1f - v * 0.88f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            streak = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
            return streak;
        }

        P AddP(Sprite sprite, Color col, float w, float h, Vector2 pos, Vector2 vel, float alpha, int kind)
        {
            var img = UIKit.Img(atmoRoot, "p", sprite, new Color(col.r, col.g, col.b, alpha), new Vector2(0.5f, 0.5f), pos, new Vector2(w, h));
            var p = new P { rt = img.rectTransform, img = img, pos = pos, vel = vel, alpha = alpha, col = col, kind = kind, size = w };
            particles.Add(p);
            return p;
        }

        void SetRay(int i, bool on, Vector2 pos, float w, float h, float rot, float flip, Color col, float alpha, float phase, float speed, float sway)
        {
            var r = rays[i];
            if (r == null || r.img == null) return;
            r.img.gameObject.SetActive(on);
            if (!on) return;
            r.img.rectTransform.anchoredPosition = pos;
            r.img.rectTransform.sizeDelta = new Vector2(w, h);
            r.img.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
            r.img.rectTransform.localScale = new Vector3(flip, 1f, 1f);
            r.img.color = new Color(col.r, col.g, col.b, 0f);
            r.alpha = alpha; r.phase = phase; r.speed = speed; r.sway = sway;
        }

        void SetMood(string mood)
        {
            curMood = mood;
            foreach (var p in particles) if (p.rt != null) Destroy(p.rt.gameObject);
            particles.Clear();
            Color tintCol; float vigA; float grainA;
            switch (mood)
            {
                case "rain": tintCol = new Color(0.02f, 0.07f, 0.11f, 0.12f); vigA = 0.55f; grainA = 0.05f; break;
                case "crimson": tintCol = new Color(0.16f, 0.02f, 0.03f, 0.16f); vigA = 0.49f; grainA = 0.06f; break;
                case "dawn": tintCol = new Color(0.22f, 0.13f, 0.03f, 0.05f); vigA = 0.40f; grainA = 0.045f; break;
                default: tintCol = new Color(0.02f, 0.05f, 0.12f, 0.10f); vigA = 0.55f; grainA = 0.05f; break;
            }
            tint.color = tintCol; vig.color = new Color(0.01f, 0.015f, 0.03f, vigA);
            if (grain != null) grain.color = new Color(0.86f, 0.92f, 1f, grainA * 0.24f);

            // 光束
            for (int i = 0; i < rays.Length; i++) SetRay(i, false, Vector2.zero, 100, 100, 0, 1, Color.white, 0, 0, 1, 0);
            if (mood == "dawn")
            {
                SetRay(0, true, new Vector2(520, 40), 1560, 1320, -5f, 1f, new Color(1f, 0.88f, 0.64f), 0.36f, 0.0f, 0.55f, 2.2f);
                SetRay(1, true, new Vector2(-560, 60), 1380, 1240, 6f, -1f, new Color(1f, 0.93f, 0.76f), 0.20f, 1.7f, 0.42f, 2.8f);
                SetRay(2, true, new Vector2(120, -20), 1700, 1200, 0f, 1f, new Color(1f, 0.82f, 0.58f), 0.14f, 3.1f, 0.7f, 1.6f);
            }
            else if (mood == "cool")
            {
                SetRay(0, true, new Vector2(430, 90), 1500, 1300, -3f, 1f, new Color(0.72f, 0.84f, 1f), 0.15f, 0.4f, 0.5f, 2.0f);
                SetRay(1, true, new Vector2(-320, 130), 1300, 1100, 5f, -1f, new Color(0.66f, 0.8f, 0.98f), 0.08f, 2.2f, 0.36f, 2.4f);
            }
            else if (mood == "crimson")
            {
                SetRay(0, true, new Vector2(0, 80), 1650, 1250, 0f, 1f, new Color(1f, 0.45f, 0.32f), 0.12f, 1.1f, 0.45f, 1.8f);
            }
            else if (mood == "rain")
            {
                SetRay(0, true, new Vector2(380, 130), 1400, 1100, -4f, 1f, new Color(0.6f, 0.76f, 0.98f), 0.07f, 0.6f, 0.4f, 2.0f);
            }

            var rnd = new System.Random(mood.GetHashCode() ^ 0x5a17);
            float R(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
            var smoke = Art.Get("ui_smoke"); var dot = Art.Get("ui_dot");

            // 流雾（最底层，7 团）
            Color fogCol = mood == "crimson" ? new Color(0.8f, 0.24f, 0.18f) : mood == "dawn" ? new Color(1f, 0.86f, 0.62f) : new Color(0.66f, 0.76f, 0.9f);
            float fogA = mood == "dawn" ? 0.075f : mood == "crimson" ? 0.10f : 0.09f;
            for (int i = 0; i < 7; i++)
            {
                float sz = R(760, 1300);
                var p = AddP(smoke, fogCol, sz, sz * 0.4f, new Vector2(R(-1000, 1000), R(-430, 430)), new Vector2((i % 2 == 0 ? -1f : 1f) * R(9, 24), 0f), fogA * R(0.65f, 1.2f), 2);
                p.phase = R(0f, 6.28f);
            }

            // 雨丝
            int nRain = mood == "rain" ? 48 : 0;
            if (nRain > 0)
            {
                var sp = StreakSprite();
                for (int i = 0; i < nRain; i++)
                {
                    float len = R(48, 104);
                    var p = AddP(sp, new Color(0.72f, 0.82f, 0.96f), 4.0f, len, new Vector2(R(-1050, 1050), R(-580, 580)), new Vector2(R(-220, -120), R(-1550, -1100)), R(0.07f, 0.16f), 1);
                    p.rt.localRotation = Quaternion.Euler(0, 0, -6.5f);
                }
            }

            // 雨点落在积水里的水纹（第二幕·镜街）
            if (mood == "rain")
            {
                var rip = Art.Get("ui_ripple");
                if (rip != null)
                    for (int i = 0; i < 10; i++)
                    {
                        float sz = R(64, 120);
                        var p = AddP(rip, new Color(0.82f, 0.9f, 1f), sz, sz * 0.5f, new Vector2(R(-880, 880), R(-430, -250)), Vector2.zero, 0f, 3);
                        p.age = R(0f, 1.4f); p.life = R(1.1f, 1.9f); p.phase = R(0f, 6.28f);
                    }
            }

            // 光尘 / 余烬
            int nMote = mood == "dawn" ? 46 : mood == "crimson" ? 34 : mood == "rain" ? 10 : 10;
            for (int i = 0; i < nMote; i++)
            {
                Color mc = mood == "dawn" ? Color.Lerp(new Color(1f, 0.78f, 0.42f), new Color(1f, 0.93f, 0.72f), R(0f, 1f))
                          : mood == "crimson" ? Color.Lerp(new Color(1f, 0.34f, 0.22f), new Color(1f, 0.72f, 0.38f), R(0f, 0.6f))
                          : new Color(0.75f, 0.86f, 1f);
                float sz = R(5, mood == "dawn" ? 15 : 12);
                var p = AddP(dot, mc, sz, sz, new Vector2(R(-1000, 1000), R(-560, 560)), new Vector2(R(-18, 22), mood == "crimson" ? R(40, 110) : R(14, 48)), R(0.35f, 0.85f), 0);
                p.sway = R(10, 36); p.phase = R(0f, 6.28f);
            }
            // 尾声额外的大颗柔光尘
            if (mood == "dawn")
                for (int i = 0; i < 9; i++)
                {
                    float sz = R(40, 96);
                    var p = AddP(Art.Get("glow_soft"), new Color(1f, 0.86f, 0.6f, 1f), sz, sz, new Vector2(R(-900, 900), R(-500, 520)), new Vector2(R(-10, 14), R(10, 26)), R(0.10f, 0.22f), 0);
                    p.sway = R(12, 30); p.phase = R(0f, 6.28f);
                }
            // 第三幕余烬里再添几粒大颗的火星
            if (mood == "crimson")
                for (int i = 0; i < 6; i++)
                {
                    float sz = R(28, 56);
                    var p = AddP(Art.Get("glow_soft"), new Color(1f, 0.42f, 0.24f, 1f), sz, sz, new Vector2(R(-900, 900), R(-500, 300)), new Vector2(R(-14, 18), R(50, 110)), R(0.10f, 0.2f), 0);
                    p.sway = R(14, 30); p.phase = R(0f, 6.28f);
                }
        }

        void TickParticles(float dt)
        {
            for (int i = 0; i < particles.Count; i++)
            {
                var p = particles[i]; if (p.rt == null) continue;
                if (p.kind == 1)          // 雨丝
                {
                    p.pos += p.vel * dt;
                    if (p.pos.y < -610f) { p.pos.y += 1220f; p.pos.x = Mathf.Repeat(p.pos.x + 137f + 1050f, 2100f) - 1050f; }
                    p.rt.anchoredPosition = p.pos;
                }
                else if (p.kind == 2)     // 流雾
                {
                    p.pos.x += p.vel.x * dt;
                    p.pos.y += Mathf.Sin(atmoT * 0.22f + p.phase) * 5f * dt;
                    if (p.pos.x > 1350f) p.pos.x = -1350f; else if (p.pos.x < -1350f) p.pos.x = 1350f;
                    p.rt.anchoredPosition = p.pos;
                    var c = p.col; c.a = p.alpha * (0.72f + 0.28f * Mathf.Sin(atmoT * 0.35f + p.phase)); p.img.color = c;
                }
                else if (p.kind == 3)     // 水纹：由小到大扩散并淡出
                {
                    p.age += dt;
                    if (p.age >= p.life) { p.age -= p.life; p.pos.x = -880f + Mathf.Repeat(p.pos.x + 880f + 373f, 1760f); p.pos.y = -430f + Mathf.Repeat(p.pos.y + 430f + 97f, 180f); }
                    float k = Mathf.Clamp01(p.age / p.life);
                    float s = Mathf.Lerp(0.35f, 1.7f, EaseOut(k));
                    p.rt.anchoredPosition = p.pos;
                    p.rt.localScale = new Vector3(s, s, 1f);
                    var c = p.col; c.a = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.42f; p.img.color = c;
                }
                else                       // 光尘 / 余烬
                {
                    p.pos.x += (p.vel.x + Mathf.Sin(atmoT * 0.8f + p.phase) * p.sway) * dt;
                    p.pos.y += p.vel.y * dt;
                    if (p.pos.y > 610f) { p.pos.y -= 1220f; p.pos.x = Mathf.Repeat(p.pos.x + 371f + 1050f, 2100f) - 1050f; }
                    if (p.pos.x > 1060f) p.pos.x -= 2120f; else if (p.pos.x < -1060f) p.pos.x += 2120f;
                    p.rt.anchoredPosition = p.pos;
                    var c = p.col; c.a = p.alpha * (0.55f + 0.45f * Mathf.Sin(atmoT * 1.7f + p.phase)); p.img.color = c;
                }
            }
            // 光束：缓慢呼吸的亮度 + 轻微摇摆
            for (int i = 0; i < rays.Length; i++)
            {
                var r = rays[i]; if (r == null || r.img == null || !r.img.gameObject.activeSelf) continue;
                var c = r.img.color; c.a = r.alpha * (0.72f + 0.28f * Mathf.Sin(atmoT * r.speed + r.phase)); r.img.color = c;
                var e = r.img.rectTransform.localEulerAngles; e.z = r.sway * Mathf.Sin(atmoT * r.speed * 0.6f + r.phase * 1.3f);
                r.img.rectTransform.localEulerAngles = e;
            }
            // 题卡烟雾
            for (int i = 0; i < cardSmoke.Length; i++)
            {
                if (cardSmoke[i] == null) continue;
                var r = cardSmoke[i].rectTransform; var a = r.anchoredPosition;
                a.x += cardSmokeVx[i] * dt;
                if (a.x > 1350f) a.x = -1350f;
                r.anchoredPosition = a;
            }
            // 胶片颗粒：整格换位滚动
            if (grain != null)
            {
                grainT += dt;
                int step = (int)(grainT * 12f);
                float gx = Mathf.Repeat(step * 137f, 384f) - 192f, gy = Mathf.Repeat(step * 89f, 384f) - 192f;
                grain.rectTransform.anchoredPosition = new Vector2(gx, gy);
            }
        }

        // ═════════════════════ 进度点 ═════════════════════
        void BuildPips(int count)
        {
            foreach (var p in pips) if (p != null) Destroy(p.gameObject);
            pips.Clear(); curPip = -1;
            for (int i = 0; i < count; i++)
            {
                var img = UIKit.Img(barTop.transform, "pip" + i, Art.Get("ui_dot"), new Color(1, 1, 1, 0.3f), new Vector2(1, 0.5f), new Vector2(-(52f + (count - 1 - i) * 22f), 0), new Vector2(12, 12));
                img.raycastTarget = false;
                pips.Add(img);
            }
        }

        void SetPip(int idx)
        {
            curPip = idx;
            for (int i = 0; i < pips.Count; i++)
            {
                if (pips[i] == null) continue;
                if (i < idx) pips[i].color = new Color(0.85f, 0.24f, 0.15f, 0.9f);
                else if (i == idx) pips[i].color = new Color(0.96f, 0.93f, 0.85f, 0.95f);
                else pips[i].color = new Color(0.75f, 0.8f, 0.88f, 0.32f);
                pips[i].rectTransform.sizeDelta = i == idx ? new Vector2(15, 15) : new Vector2(11, 11);
            }
        }

        // ═════════════════════ 淡入淡出 ═════════════════════
        IEnumerator FadeTo(float to, float dur)
        {
            var from = fade.color; var c2 = from; c2.a = to;
            return FadeToColor(c2, dur);
        }

        IEnumerator FadeToColor(Color to, float dur)
        {
            Color from = fade.color; float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                fade.color = Color.Lerp(from, to, Sm(t / dur));
                yield return null;
            }
            fade.color = to;
        }

        // ═════════════════════ 每帧 ═════════════════════
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            atmoT += dt; indT += dt;
            TickParticles(dt);

            if (nextInd != null)
            {
                float a = typingDone && panelGroup.alpha > 0.02f ? (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(indT * 2.6f))) * panelGroup.alpha : 0f;
                nextInd.color = new Color(0.9f, 0.26f, 0.16f, a);
                nextInd.rectTransform.anchoredPosition = new Vector2(-30, 20 + Mathf.Abs(Mathf.Sin(indT * 2.6f)) * 5f);
            }
            // 字幕面板随淡入上浮一点
            if (panelRoot != null) panelRoot.anchoredPosition = new Vector2(0f, PanelBottom - 14f * (1f - panelGroup.alpha));
            // 当前进度点呼吸
            if (curPip >= 0 && curPip < pips.Count && pips[curPip] != null)
                pips[curPip].rectTransform.localScale = Vector3.one * (1f + 0.18f * Mathf.Abs(Mathf.Sin(atmoT * 2.4f)));

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return)) advance = true;
            if (Input.GetKeyDown(KeyCode.Escape)) skipAll = true;
            if (JTInput.Source != null) advance = true;
        }

        // ═════════════════════ 测试钩子 ═════════════════════
        public void DebugAdvance() { advance = true; }
        public void DebugSkip() { skipAll = true; }
        public string DebugState()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "id={0} slide={1}/{2} mode={3} typed={4}/{5} art={6} panel={7:F2} skip={8}",
                runId, slideIdx + 1, slideCount, mode, typedShown, typedTotal, curArt, panelGroup != null ? panelGroup.alpha : 0f, skipAll);
        }
    }
}
