using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>
    /// 主菜单：水墨雾城插画 + 毛笔标题 + 印章按钮；章节选择（含“镜街中段”演示入口）与设置。
    /// 版式：标题区与菜单区都锚定在画布左上角，自上而下依次为 标题 → 副标题 → 引言 → 按钮，
    /// 每一块都有固定行高和留白，任何宽高比下文字都不会被按钮压住。
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        // —— 版式常量（参考分辨率 1920×1080，从画布左上角往下量）——
        const float Left = 112f;        // 版心左边距
        const float LogoTop = 62f;     // 毛笔标题
        const float LogoFont = 182f;
        const float SubTop = 298f;     // 副标题
        const float QuoteTop = 358f;   // 引言（两行）
        const float QuoteStep = 43f;   // 引言行距
        const float MenuTop = 526f;    // 按钮组顶边
        const float BtnStep = 103f;    // 主菜单按钮行距
        const float ChapStep = 89f;    // 章节按钮行距
        const float ChapHeight = 78f;

        RectTransform root, menuRoot, chapterRoot;
        Image bg, rays; float t;
        Vector2 mouse;
        readonly List<Image> motes = new List<Image>();
        readonly List<Vector2> moteBase = new List<Vector2>();
        readonly List<float> motePhase = new List<float>(), moteSpeed = new List<float>(), moteSway = new List<float>(), moteAmp = new List<float>();

        readonly PaintedSet plates = new PaintedSet();
        void OnDestroy() => plates.Release();

        void Start()
        {
            JTBootstrap.Ensure();
            TimeFX.ResetAll();
            Cursor.visible = true;
            var c = UIKit.MakeCanvas("TitleCanvas", 10, transform);
            UIKit.EnsureEventSystem();
            // 宽屏下按高度排版，保留完整的章节列表。
            c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
            root = (RectTransform)c.transform;

            bg = UIKit.Img(root, "bg", plates.Picture("Night") ?? Art.Get("title_art"), Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2100, 1180));
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            var shade = UIKit.Img(root, "shade", Art.Get("ui_vignette"), new Color(0.02f, 0.03f, 0.05f, 0.54f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.raycastTarget = false;
            // 月光光束（在暗幕之下、文字之上；缓慢呼吸）
            var raySp = Art.Get("ui_rays");
            if (raySp != null)
            {
                rays = UIKit.Img(root, "rays", raySp, new Color(0.86f, 0.92f, 1f, 0.17f), new Vector2(0.5f, 0.5f), new Vector2(430, 250), new Vector2(1560, 1300));
                rays.raycastTarget = false; rays.rectTransform.localRotation = Quaternion.Euler(0, 0, -8f);
            }
            // 左侧暗幕：渐隐贴图取代硬边矩形，消除标题右侧的竖向接缝
            var leftSp = Art.Get("ui_leftfade");
            var left = UIKit.Img(root, "leftshade", leftSp, leftSp != null ? new Color(0.025f, 0.048f, 0.085f, 0.68f) : new Color(0.02f, 0.03f, 0.05f, 0.45f),
                new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1420, 1560), new Vector2(0f, 0.5f));
            left.raycastTarget = false;

            // 飘动的雾：放在文字和按钮下面，避免把字糊住
            for (int i = 0; i < 6; i++)
            {
                var f = UIKit.Img(root, "fog" + i, Art.Get("ui_smoke"), new Color(0.75f, 0.82f, 0.92f, 0.055f), new Vector2(0.5f, 0.3f + i * 0.08f), new Vector2(-900 + i * 340, 0), new Vector2(900, 360));
                f.raycastTarget = false; f.gameObject.AddComponent<UIDrift>().speed = 12f + i * 4f;
            }

            // 缓缓上升的微光尘（雾城夜色里的萤火）：偏右侧插画区，叠在暗幕与雾之上、标题之下
            var dotSp = Art.Get("ui_dot");
            if (dotSp != null)
            {
                var rnd = new System.Random(2026);
                for (int i = 0; i < 20; i++)
                {
                    float sz = 5f + (float)rnd.NextDouble() * 8f;
                    float x = -340f + (float)rnd.NextDouble() * 640f;
                    float y = -540f + (float)rnd.NextDouble() * 1080f;
                    bool warm = rnd.NextDouble() < 0.45;
                    var img = UIKit.Img(root, "mote" + i, dotSp, new Color(1f, warm ? 0.82f : 0.93f, warm ? 0.6f : 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(sz, sz));
                    img.raycastTarget = false;
                    motes.Add(img); moteBase.Add(new Vector2(x, y));
                    motePhase.Add((float)rnd.NextDouble() * 6.28f);
                    moteSpeed.Add(12f + (float)rnd.NextDouble() * 26f);
                    moteSway.Add(10f + (float)rnd.NextDouble() * 26f);
                    moteAmp.Add(0.22f + (float)rnd.NextDouble() * 0.5f);
                }
            }

            // —— 标题区（左上角对齐，全部单行不换行）——
            var tl = new Vector2(0f, 1f);
            var logo = UIKit.Text(root, "logo", "借瞳者", LogoFont, new Color(0.95f, 0.92f, 0.85f, 1f), tl, new Vector2(Left - 6, -LogoTop), new Vector2(900, 216), TextAlignmentOptions.MidlineLeft, JTFonts.Brush, tl);
            logo.enableWordWrapping = false;
            logo.characterSpacing = 7f;
            var stamp = UIKit.Img(root, "signature", Art.Get("ui_seal"), Color.white, tl, new Vector2(Left + 568, -162), new Vector2(78, 78));
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            UIKit.Img(root, "goldLine", Art.Get("ui_brush"), new Color(0.94f, 0.73f, 0.44f, 0.85f), tl, new Vector2(Left - 10, -275), new Vector2(650, 6));
            var sub = UIKit.Text(root, "sub", "慧眼一开，命烛便短一寸。", 30, new Color(0.97f, 0.81f, 0.57f, 1f), tl, new Vector2(Left, -SubTop), new Vector2(820, 46), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative, tl);
            sub.enableWordWrapping = false;
            sub.characterSpacing = 12f;
            var quote = UIKit.Text(root, "quote", "雾吃掉了这座城的名字，也吃掉了她的妹妹。", 29, new Color(0.86f, 0.89f, 0.93f, 0.96f), tl, new Vector2(Left, -QuoteTop), new Vector2(880, 40), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative, tl);
            quote.enableWordWrapping = false;
            var quote2 = UIKit.Text(root, "quote2", "她向守瞳人借来一双眼睛，抵押的是自己剩下的命。", 29, new Color(0.86f, 0.89f, 0.93f, 0.96f), tl, new Vector2(Left, -(QuoteTop + QuoteStep)), new Vector2(880, 40), TextAlignmentOptions.MidlineLeft, JTFonts.Narrative, tl);
            quote2.enableWordWrapping = false;

            // —— 主菜单按钮 ——
            menuRoot = UIKit.Rect("menu", root, tl, new Vector2(Left - 12, -MenuTop), new Vector2(420, BtnStep * 3 + 84 + 8), tl);
            UIKit.InkButton(menuRoot, "start", "开始游戏", new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(380, 84), StartNew).Select();
            UIKit.InkButton(menuRoot, "chapter", "章节选择", new Vector2(0.5f, 1), new Vector2(0, -BtnStep), new Vector2(380, 84), () => SetChapterView(true));
            UIKit.InkButton(menuRoot, "settings", "设　置", new Vector2(0.5f, 1), new Vector2(0, -BtnStep * 2), new Vector2(380, 84), () => MenuScreens.ShowSettings(root));
            var quitBtn = UIKit.InkButton(menuRoot, "quit", "退　出", new Vector2(0.5f, 1), new Vector2(0, -BtnStep * 3), new Vector2(380, 84), QuitGame);
            // WebGL 网页版里没有"退出程序"（Application.Quit 在浏览器里无效），把退出按钮藏掉
            if (Application.platform == RuntimePlatform.WebGLPlayer) quitBtn.gameObject.SetActive(false);

            // —— 章节选择（与主菜单同一顶边，5 个按钮纵向排开，不挡副标题）——
            chapterRoot = UIKit.Rect("chapters", root, tl, new Vector2(Left - 12, -MenuTop), new Vector2(520, ChapStep * 4 + ChapHeight + 8), tl);
            UIKit.InkButton(chapterRoot, "c1", "第一幕 · 钟楼", new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(480, ChapHeight), () => GoChapter(1, 0), 38);
            UIKit.InkButton(chapterRoot, "c2", "第二幕 · 镜街", new Vector2(0.5f, 1), new Vector2(0, -ChapStep), new Vector2(480, ChapHeight), () => GoChapter(2, 0), 38);
            UIKit.InkButton(chapterRoot, "c2m", "镜街 · 雾深处", new Vector2(0.5f, 1), new Vector2(0, -ChapStep * 2), new Vector2(480, ChapHeight), () => GoChapter(2, 1), 38);
            UIKit.InkButton(chapterRoot, "c3", "第三幕 · 无相之庭", new Vector2(0.5f, 1), new Vector2(0, -ChapStep * 3), new Vector2(480, ChapHeight), () => GoChapter(3, 0), 38);
            UIKit.InkButton(chapterRoot, "back", "返　回", new Vector2(0.5f, 1), new Vector2(0, -ChapStep * 4), new Vector2(480, ChapHeight), () => SetChapterView(false), 38, "ui_back");
            chapterRoot.gameObject.SetActive(false);

            if (AudioManager.I != null) AudioManager.I.PlayMusicOnce("mus_title", 0.9f);
            ScreenFX.FadeTo(0f, 1.0f);
        }

        void SetChapterView(bool on)
        {
            menuRoot.gameObject.SetActive(!on);
            chapterRoot.gameObject.SetActive(on);
            var focus = on ? chapterRoot.Find("c1") : menuRoot.Find("chapter");
            focus.GetComponent<Button>().Select();
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            float z = 1.025f + 0.008f * Mathf.Sin(t * 0.18f);
            Vector2 m = new Vector2(Input.mousePosition.x / Screen.width - 0.5f, Input.mousePosition.y / Screen.height - 0.5f);
            mouse = Vector2.Lerp(mouse, Vector2.ClampMagnitude(m, .71f), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            if (bg != null) { bg.rectTransform.localScale = Vector3.one * z; bg.rectTransform.anchoredPosition = -mouse * 16f; }
            if (rays != null) { var rc = rays.color; rc.a = 0.055f + 0.023f * Mathf.Sin(t * 0.5f); rays.color = rc; }
            for (int i = 0; i < motes.Count; i++)
            {
                var img = motes[i]; if (img == null) continue;
                Vector2 b = moteBase[i]; float ph = motePhase[i];
                float my = Mathf.Repeat(b.y + t * moteSpeed[i] + 560f, 1120f) - 560f;
                float mx = b.x + Mathf.Sin(t * 0.5f + ph) * moteSway[i] - mouse.x * 14f;
                img.rectTransform.anchoredPosition = new Vector2(mx, my - mouse.y * 10f);
                var mc = img.color; mc.a = moteAmp[i] * (0.55f + 0.45f * Mathf.Sin(t * 1.5f + ph)); img.color = mc;
            }

            // Esc：先关设置面板，否则从章节选择返回主菜单
            if (JTInput.F.pauseDown)
            {
                if (MenuScreens.SettingsOpen) MenuScreens.CloseSettings();
                else if (chapterRoot.gameObject.activeSelf) { SetChapterView(false); Sfx.Play("ui_back"); }
            }
        }

        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void StartNew()
        {
            GameSession.ResetRun(); GameSession.startCheckpoint = 0;
            GameSession.storyId = "intro"; GameSession.storyNext = "Act1_ClockTower";
            SceneFlow.Load("Story", 0.8f);
        }

        void GoChapter(int act, int cp)
        {
            GameSession.ResetRun(); GameSession.startCheckpoint = cp;
            GameSession.carryHp = act >= 2 ? 80f : -1f; GameSession.carryInsight = 0;
            string scene = act == 1 ? "Act1_ClockTower" : act == 2 ? "Act2_MirrorStreet" : "Act3_Courtyard";
            if (act == 1) SceneFlow.Load(scene, 0.8f);
            else { GameSession.storyId = act == 2 ? "act2" : "act3"; GameSession.storyNext = scene; SceneFlow.Load("Story", 0.8f); }
        }
    }
}
