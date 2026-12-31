using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>
    /// HUD：少而准。左上“命烛”灯笼（火焰高度=生命，开眼时烧得更快，反噬转红冒烟，低血量出焦痕+心跳）、
    /// 三枚洞察印章、慧眼图标（环形进度=离反噬还有多久/目眩剩余）、右上记忆碎片、顶部墨线进度条、
    /// Boss 战三段血条+命门菱形；提示/字幕/Toast/“灼”字警告/幕标题。开眼时整体褪色让位给真界。
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public enum Pulses { Shard, Heal, Damage, Insight }
        public static HUD I;

        // ───── 静态便捷接口（无 HUD 时静默） ─────
        public static void Toast(string s, float sec = 2.2f) { if (I != null) I.ShowToast(s, sec); }
        public static void Hint(string s, float sec = 3.2f) { if (I != null) I.ShowHint(s, sec); }
        public static void Subtitle(string s, string speaker = null, float sec = 4f) { if (I != null) I.ShowSubtitle(s, speaker, sec); }
        public static void Pulse(Pulses p) { if (I != null) I.DoPulse(p); }
        public static void ActTitle(string big, string small, float sec = 3.2f) { if (I != null) I.ShowActTitle(big, small, sec); }

        public PlayerController player;
        public bool runnerMode = true;

        Canvas canvas; CanvasGroup group;
        // 灯笼
        RectTransform lanternRoot; Image lGlow, lBody, lFlame, lBurn; TextMeshProUGUI hpText;
        readonly PaintedSet plates = new PaintedSet();
        Image life, trail, route;
        float echo, titleDuration;
        bool smokeVisible;
        Image[] smoke = new Image[5]; float[] smokeT = new float[5];
        float flameK = 1f, hpShown = 100f, lanternShake, healPulse;
        int hpShownInt = -1;
        // 慧眼
        Image eyeIcon, eyeRing; Sprite spEyeOpen, spEyeClosed;
        // 印章
        Image[] sealFill = new Image[3]; float[] sealAnim = new float[3]; int sealShown;
        float[] sealBreak = new float[3];
        // 碎片
        TextMeshProUGUI shardText; Image shardIcon; float shardPunch; int shardShown = -1;
        // 进度
        RectTransform progRoot; Image progDot; List<RectTransform> progNodes = new List<RectTransform>();
        // Boss
        RectTransform bossRoot; Image[] bossFill = new Image[3]; Image[] bossBg = new Image[3]; Image bossDiamond; TextMeshProUGUI bossName;
        float bossHp, bossMax = 600f, bossShown = 600f; int bossPhase; bool bossWeak; bool bossVisible;
        // 提示
        CanvasGroup hintGroup; TextMeshProUGUI hintText; float hintUntil;
        CanvasGroup subGroup; TextMeshProUGUI subText, subSpeaker; Coroutine subCo;
        CanvasGroup toastGroup; TextMeshProUGUI toastText; float toastUntil;
        TextMeshProUGUI glyph; float glyphAlpha;
        CanvasGroup titleGroup; TextMeshProUGUI titleBig, titleSmall; float titleUntil;
        CanvasGroup lowGroup;

        public static HUD Create(PlayerController p, bool runner)
        {
            var go = new GameObject("JT_HUD");
            var h = go.AddComponent<HUD>();
            h.player = p; h.runnerMode = runner;
            h.Build();
            return h;
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.Damaged -= OnDamaged;
                if (player.insight != null) player.insight.Changed -= OnInsight;
            }
            plates.Release();
            if (I == this) I = null;
        }

        // ═════════════ 构建 ═════════════
        void Build()
        {
            I = this;
            canvas = UIKit.MakeCanvas("HUDCanvas", 100, transform, interactive: false);
            UIKit.EnsureEventSystem();
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var root = (RectTransform)canvas.transform;

            var vignette = UIKit.Img(root, "inkWash", Art.Get("ui_vignette"), new Color(0.008f, 0.016f, 0.04f, 0.54f), Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            vignette.rectTransform.anchorMin = Vector2.zero;
            vignette.rectTransform.anchorMax = Vector2.one;
            // —— 命烛灯笼 ——
            var tl = new Vector2(0, 1);
            var mid = Vector2.one * .5f;
            UIKit.Img(root, "Ink", Art.Get("ui_brush"), new Color(.018f,.029f,.052f,.93f), tl, new Vector2(-57,-19), new Vector2(554,165));
            lanternRoot = UIKit.Rect("Lantern", root, tl, new Vector2(20,-10), new Vector2(174,174));
            lBody = UIKit.Img(lanternRoot, "body", plates.Picture("Lotus") ?? Art.Get("ui_lantern_body"), Color.white, mid, Vector2.zero, new Vector2(174,174));
            lGlow = UIKit.Img(lanternRoot, "glow", Art.Get("ui_lantern_glow"), Color.white, mid, Vector2.down*10, new Vector2(155,155));
            lFlame = UIKit.Img(lanternRoot, "flame", Art.Get("ui_flame"), Color.white, mid, Vector2.down*45, new Vector2(55,73), new Vector2(.5f,0));
            UIKit.Img(lFlame.transform, "heart", Art.Get("ui_flame"), new Color(1,.96f,.72f,.95f), new Vector2(.5f,0), Vector2.up*4, new Vector2(28,42));
            lBurn = UIKit.Img(lanternRoot, "burn", Art.Get("ui_smoke"), new Color(1,.1f,0,0), mid, Vector2.zero, new Vector2(155,155));
            Image Stroke(string id, Color tint, float h)
            {
                var im = UIKit.Img(root,id,Art.Get("ui_brush"),tint,tl,new Vector2(190,-94),new Vector2(264,h),new Vector2(0,.5f));
                im.type = Image.Type.Filled;
                im.fillMethod = Image.FillMethod.Horizontal;
                return im;
            }
            Stroke("Track",new Color(.39f,.26f,.19f),24);
            trail = Stroke("Echo",UIKit.Gold,18);
            life = Stroke("Life",UIKit.Cinnabar,16);
            echo = 1;
            for (int i = 0; i < smoke.Length; i++)
            {
                smoke[i] = UIKit.Img(lanternRoot, "smoke" + i, Art.Get("ui_smoke"), new Color(0.05f, 0.05f, 0.06f, 0), new Vector2(0.5f, 0.85f), Vector2.zero, new Vector2(64, 64));
                smokeT[i] = i * 0.35f;
            }
            hpText = UIKit.Text(root,"hp","100",46,UIKit.Paper,tl,new Vector2(192,-30),new Vector2(110,56),TextAlignmentOptions.MidlineLeft,JTFonts.Brush);
            UIKit.Text(root,"candle","命 烛",24,UIKit.Gold,tl,new Vector2(334,-41),new Vector2(96,34),TextAlignmentOptions.MidlineRight,JTFonts.Narrative);

            // —— 洞察印章 ——
            for (int i = 0; i < 3; i++)
            {
                Vector2 pos = new Vector2(208 + i * 50, -135);
                UIKit.Img(root,"SealRim",Art.Get("ui_diamond"),new Color(.91f,.71f,.42f,.85f),tl,pos,new Vector2(40,40),mid);
                UIKit.Img(root,"SealInk",Art.Get("ui_diamond"),UIKit.Ink,tl,pos,new Vector2(32,32),mid);
                sealFill[i] = UIKit.Img(root, "seal" + i, Art.Get("ui_seal"), new Color(1, 1, 1, 0), new Vector2(0, 1), pos, new Vector2(38, 38), new Vector2(.5f,.5f));
            }

            // —— 慧眼图标 ——
            spEyeOpen = Art.Get("ui_eye_open"); spEyeClosed = Art.Get("ui_eye_closed");
            UIKit.Img(root, "eyeWash", Art.Get("ui_inkblot"), new Color(0.015f, 0.03f, 0.06f, 0.8f), new Vector2(0, 1), new Vector2(350, -92), new Vector2(96,96));
            eyeRing = UIKit.Img(root, "eyeRing", Art.Get("ui_ring"), new Color(0.85f, 0.2f, 0.12f, 0), new Vector2(0, 1), new Vector2(356, -98), new Vector2(84,84), new Vector2(0, 1));
            eyeRing.type = Image.Type.Filled; eyeRing.fillMethod = Image.FillMethod.Radial360; eyeRing.fillOrigin = 2; eyeRing.fillClockwise = false; eyeRing.fillAmount = 0f;
            eyeIcon = UIKit.Img(root, "eye", spEyeClosed, new Color(0.9f, 0.86f, 0.78f, 0.9f), new Vector2(0, 1), new Vector2(366, -108), new Vector2(64,64), new Vector2(0, 1));

            // —— 碎片计数 ——
            UIKit.Img(root, "shardWash", Art.Get("ui_brush"), new Color(0.02f, 0.05f, 0.09f, 0.9f), new Vector2(1, 1), new Vector2(-10, -22), new Vector2(236, 94));
            shardIcon = UIKit.Img(root, "shardIcon", Art.Get("shard"), Color.white, new Vector2(1, 1), new Vector2(-150, -36), new Vector2(60, 60), new Vector2(1, 1));
            shardText = UIKit.Text(root, "shardText", "0", 46, new Color(0.93f, 0.9f, 0.82f, 1f), new Vector2(1, 1), new Vector2(-40, -40), new Vector2(120, 56), TextAlignmentOptions.MidlineRight, JTFonts.Brush, new Vector2(1, 1));

            // —— 进度墨线（跑酷段） ——
            UIKit.Img(root, "upperShade", Art.Get("ui_smoke"), new Color(0.01f, 0.02f, 0.06f, 0.83f), new Vector2(0.5f, 1), new Vector2(0, 134), new Vector2(1550, 360));
            progRoot = UIKit.Rect("Progress", root, new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(760, 40));
            UIKit.Img(progRoot, "line", Art.Get("ui_inkline"), new Color(.67f,.71f,.77f,.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 22));
            route = UIKit.Img(progRoot,"travel",Art.Get("ui_inkline"),UIKit.Gold,Vector2.one*.5f,Vector2.zero,new Vector2(760,22));
            route.type = Image.Type.Filled;
            route.fillMethod = Image.FillMethod.Horizontal;
            progDot = UIKit.Img(progRoot, "dot", Art.Get("ui_diamond"), new Color(1f, 0.36f, 0.17f, 1f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(30, 30),mid);
            progRoot.gameObject.SetActive(runnerMode);

            // —— Boss 血条 ——
            bossRoot = UIKit.Rect("BossBar", root, new Vector2(0.5f, 0), new Vector2(0, 41), new Vector2(1100, 40));
            for (int i = 0; i < 3; i++)
            {
                float w = 356f;
                Vector2 pos = new Vector2((i - 1) * (w + 16f), 0);
                bossBg[i] = UIKit.Img(bossRoot, "bg" + i, Art.Get("ui_boss_bg"), new Color(1, 1, 1, 0.9f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, 34));
                bossFill[i] = UIKit.Img(bossRoot, "fill" + i, Art.Get("ui_boss_fill"), new Color(0.92f, 0.9f, 0.84f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(w - 8, 22));
                bossFill[i].type = Image.Type.Filled; bossFill[i].fillMethod = Image.FillMethod.Horizontal; bossFill[i].fillOrigin = 0; bossFill[i].fillAmount = 1f;
            }
            bossDiamond = UIKit.Img(bossRoot, "diamond", Art.Get("ui_diamond"), new Color(0.9f, 0.2f, 0.12f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(34, 34));
            bossName = UIKit.Text(bossRoot, "name", "无　相", 34, new Color(0.93f, 0.9f, 0.82f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(-680, 0), new Vector2(125, 44), TextAlignmentOptions.MidlineLeft, JTFonts.Brush);
            bossRoot.gameObject.SetActive(false);

            // —— 提示条 ——
            hintGroup = MakeBanner(root, "Hint", new Vector2(0.5f, 0), new Vector2(0, runnerMode ? 162 : 280), new Vector2(1000, 76), 34, out hintText);
            subGroup = MakeBanner(root, "Subtitle", new Vector2(0.5f, 0), new Vector2(0, runnerMode ? 22 : 102), new Vector2(1300, 84), 36, out subText);
            subGroup.GetComponent<RectTransform>().pivot = new Vector2(.5f,0);
            subText.font = JTFonts.Narrative; subText.alignment = TextAlignmentOptions.Center;
            var speakerWash = UIKit.Img(subGroup.transform,"speakerInk",Art.Get("ui_brush"),new Color(.028f,.038f,.06f,.94f),new Vector2(0,1),new Vector2(-4,46),new Vector2(170,50));
            subSpeaker = UIKit.Text(speakerWash.transform, "speaker", "", 26, new Color(1f, .78f, .45f, 1f), new Vector2(0, 1), new Vector2(24, -25), new Vector2(140, 36), TextAlignmentOptions.MidlineLeft, JTFonts.Brush, new Vector2(0, 0.5f));
            toastGroup = MakeBanner(root, "Toast", new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(560, 56), 32, out toastText);
            glyph = UIKit.Text(root, "glyph", "灼", 190, new Color(0.9f, 0.2f, 0.12f, 0), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(260, 260), TextAlignmentOptions.Center, JTFonts.Brush, new Vector2(0.5f, 1));

            // —— 幕标题 ——
            var tr = UIKit.Rect("ActTitle", root, new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(1200, 260));
            titleGroup = tr.gameObject.AddComponent<CanvasGroup>(); titleGroup.alpha = 0f;
            UIKit.Img(tr, "wash", Art.Get("ui_smoke"), new Color(0.015f, 0.023f, 0.048f, 0.93f), Vector2.one * 0.5f, Vector2.zero, new Vector2(1440, 490));
            UIKit.Img(tr, "stroke", Art.Get("ui_brush"), UIKit.Cinnabar, Vector2.one * 0.5f, new Vector2(0, -38), new Vector2(570, 9));
            titleBig = UIKit.Text(tr, "big", "", 98, new Color(0.95f, 0.92f, 0.84f, 1f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1200, 150), TextAlignmentOptions.Center, JTFonts.Brush);
            titleSmall = UIKit.Text(tr, "small", "", 38, new Color(0.8f, 0.84f, 0.9f, 0.9f), new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(1200, 60), TextAlignmentOptions.Center, JTFonts.Narrative);

            // 低血量红色暗角（UI 版，叠加 shader 版）
            var low = UIKit.Img(root, "lowhp", Art.Get("ui_vignette"), new Color(0.7f, 0.05f, 0.03f, .42f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            low.rectTransform.anchorMin = Vector2.zero;
            low.rectTransform.anchorMax = Vector2.one;
            low.raycastTarget = false;
            lowGroup = low.gameObject.AddComponent<CanvasGroup>(); lowGroup.alpha = 0;

            if (player != null)
            {
                player.Damaged += OnDamaged;
                if (player.insight != null) player.insight.Changed += OnInsight;
                echo = Mathf.Clamp01(player.Hp / player.MaxHp);
                hpShown = player.Hp;
            }
        }

        CanvasGroup MakeBanner(RectTransform root, string name, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, out TextMeshProUGUI txt)
        {
            var rt = UIKit.Rect(name, root, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            var sp = Art.Get("ui_banner");
            img.sprite = sp; img.color = new Color(0.02f, 0.04f, 0.065f, 0.91f); img.raycastTarget = false;
            if (sp != null && sp.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            foreach (float x in new[] { 0f, 1f })
                UIKit.Img(rt, "tip", Art.Get("ui_diamond"), UIKit.Gold, new Vector2(x, 0.5f), new Vector2(x == 0f ? 8 : -8, 0), new Vector2(12, 12));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            txt = UIKit.Text(rt, "text", "", fontSize, new Color(0.95f, 0.92f, 0.84f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(40, 8), TextAlignmentOptions.Center, JTFonts.Body);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 24;
            txt.fontSizeMax = fontSize;
            return cg;
        }

        // ═════════════ 事件 ═════════════
        void OnDamaged(float amt) { lanternShake = 0.4f; DoPulse(Pulses.Damage); }

        void OnInsight(int stacks)
        {
            for (int i = 0; i < 3; i++)
            {
                if (i < stacks && i >= sealShown) { sealAnim[i] = 0.001f; Sfx.Play("stamp", 0.9f, 1f + i * 0.06f); }
                if (i >= stacks && i < sealShown) { sealBreak[i] = 0.001f; }
            }
            if (stacks < sealShown) Sfx.Play("insight_break", 0.8f);
            sealShown = stacks;
        }

        void DoPulse(Pulses p)
        {
            switch (p)
            {
                case Pulses.Shard: shardPunch = 1f; break;
                case Pulses.Heal: healPulse = 1f; break;
                case Pulses.Damage: lanternShake = 0.45f; break;
                case Pulses.Insight: break;
            }
        }

        // ═════════════ 对外：Boss 血条 / 进度 ═════════════
        public void ShowBossBar(bool show, string name = "无　相") { bossVisible = show; bossRoot.gameObject.SetActive(show); if (bossName != null) bossName.text = name; }
        public void SetBossBar(float hp, float max, int phase, bool weakExposed) { bossHp = hp; bossMax = max; bossPhase = phase; bossWeak = weakExposed; }

        public void SetProgressNodes(float[] normalizedPositions)
        {
            foreach (var n in progNodes) if (n != null) Destroy(n.gameObject);
            progNodes.Clear();
            for (int i = 0; i < normalizedPositions.Length; i++)
            {
                float x = (normalizedPositions[i] - 0.5f) * 740f;
                // 终点靠近最后一座钟时上下错开，保留每个标记的真实横坐标。
                bool stagger = i > 0 && Mathf.Abs(x - progNodes[i-1].anchoredPosition.x) < 28f;
                var img = UIKit.Img(progRoot, "node" + i, Art.Get("ui_bell_node"), new Color(0.93f, 0.9f, 0.82f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(x, stagger ? -18 : 12), new Vector2(30, 30));
                progNodes.Add(img.rectTransform);
                progDot.transform.SetAsLastSibling();
            }
        }

        // ═════════════ 提示类 ═════════════
        void ShowToast(string s, float sec) { toastText.text = s; toastUntil = Time.unscaledTime + sec; }
        void ShowHint(string s, float sec) { hintText.text = s; hintUntil = Time.unscaledTime + sec; }

        void ShowActTitle(string big, string small, float sec)
        {
            titleBig.text = big; titleSmall.text = small; titleDuration = sec; titleUntil = Time.unscaledTime + sec;
        }

        void ShowSubtitle(string s, string speaker, float sec)
        {
            if (subCo != null) StopCoroutine(subCo);
            subCo = StartCoroutine(SubtitleRoutine(s, speaker, sec));
        }

        IEnumerator SubtitleRoutine(string s, string speaker, float sec)
        {

            subText.fontSizeMax = subText.fontSize = JTSettings.subtitleSize <= 0 ? 30 : JTSettings.subtitleSize == 1 ? 36 : 44;
            subSpeaker.text = bossVisible && speaker == bossName.text ? "" : speaker ?? "";
            subSpeaker.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(subSpeaker.text));
            subText.text = s; subText.maxVisibleCharacters = 0;
            subGroup.alpha = 1f;
            int n = s.Length; float cps = 28f; float t = 0f; int shown = 0;
            while (shown < n)
            {
                t += Time.unscaledDeltaTime * cps;
                int want = Mathf.Min(n, Mathf.FloorToInt(t));
                while (shown < want) { shown++; if (shown % 2 == 0 && !char.IsWhiteSpace(s[shown - 1])) Sfx.Play("ui_blip_" + Random.Range(1, 4), 0.35f, 1f); }
                subText.maxVisibleCharacters = shown;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(sec);
            float f = 1f;
            while (f > 0f) { f -= Time.unscaledDeltaTime * 3f; subGroup.alpha = Mathf.Clamp01(f); yield return null; }
            subGroup.alpha = 0f;
        }

        // ═════════════ 每帧 ═════════════
        void Update()
        {
            if (player == null) return;
            float dt = Time.unscaledDeltaTime;
            float time = Time.unscaledTime;
            var eye = player.eye;
            var cfg = JTConfig.I;
            float eyeAmt = eye != null ? eye.Amount : 0f;

            // 开眼时整体褪色
            group.alpha = Mathf.Lerp(1f, .98f, eyeAmt);

            // —— 灯笼 ——
            float hpK = Mathf.Clamp01(player.Hp / player.MaxHp);
            hpShown = Mathf.MoveTowards(hpShown, player.Hp, Mathf.Max(20f, Mathf.Abs(hpShown - player.Hp) * 4f) * dt);
            echo = Mathf.MoveTowards(Mathf.Max(echo,hpK),hpK,dt*.32f);
            life.fillAmount = hpK;
            trail.fillAmount = echo;
            life.color = Color.Lerp(new Color(1,.22f,.08f),new Color(1,.63f,.24f),hpK);
            float target = Mathf.Lerp(0.14f, 1f, Mathf.SmoothStep(0f, 1f, hpShown / player.MaxHp));
            flameK = Mathf.Lerp(flameK, target, 1f - Mathf.Exp(-8f * dt));
            bool open = eye != null && eye.IsOpen; bool back = eye != null && eye.IsBacklash;
            float fs = open ? 2.6f : 1f; float fa = open ? 0.16f : 0.07f;
            float flick = 1f + Mathf.Sin(time * 13f * fs) * fa + Mathf.Sin(time * 7.3f * fs + 1.3f) * fa * 0.6f;
            lFlame.rectTransform.localScale = new Vector3(0.85f + 0.15f * flameK, flameK * flick, 1f);
            Color fc = back ? new Color(1f, 0.22f, 0.1f, 1f) : (open ? new Color(1f, 0.55f, 0.28f, 1f) : new Color(1f, .95f, .85f, 1f));
            lFlame.color = Color.Lerp(lFlame.color, fc, 1f - Mathf.Exp(-12f * dt));
            float glowA = (0.25f + 0.5f * flameK) * (0.85f + 0.15f * Mathf.Sin(time * 5f * fs));
            glowA += healPulse * 0.5f;
            lGlow.color = new Color(back ? 1f : 1f, back ? 0.3f : 0.65f + healPulse * 0.25f, back ? 0.15f : 0.3f, glowA);
            lBurn.color = new Color(1, .14f, .04f, .6f *  Mathf.Clamp01((0.32f - hpK) / 0.32f));
            lanternShake = Mathf.MoveTowards(lanternShake, 0f, dt * 1.4f);
            healPulse = Mathf.MoveTowards(healPulse, 0f, dt * 1.6f);
            float beat = 0f;
            if (hpK < 0.3f) { float bp = (time * 1.15f) % 1f; beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(bp * Mathf.PI * 2f)), 4f) * 0.06f * (1f - hpK / 0.3f); }
            Vector2 sh = new Vector2(Mathf.Sin(time * 60f), Mathf.Cos(time * 53f)) * (lanternShake * 12f);
            lanternRoot.anchoredPosition = new Vector2(20, -10) + sh;
            lanternRoot.localScale = Vector3.one * (1f + beat + healPulse * 0.06f);
            int hpInt = Mathf.CeilToInt(player.Hp);
            if (hpInt != hpShownInt) { hpShownInt = hpInt; hpText.text = hpInt.ToString(); }
            hpText.color = hpK < 0.3f ? new Color(1f, 0.45f, 0.35f, 1f) : new Color(0.96f, 0.88f, 0.7f, 1f);
            // 反噬结束时再刷新一次，清空残留透明度。
            for (int i = 0; (back || smokeVisible) && i < smoke.Length; i++)
            {
                smokeT[i] += dt * (back ? 0.9f : 0.0f);
                float k = Mathf.Repeat(smokeT[i], 1f);
                smoke[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(k * 6f + i) * 16f, k * 120f);
                smoke[i].rectTransform.localScale = Vector3.one * (0.5f + k * 1.2f);
                smoke[i].color = new Color(0.05f, 0.05f, 0.06f, back ? (1f - k) * 0.6f : 0f);
            }

            smokeVisible = back;

            // —— 慧眼图标 ——
            if (eye != null)
            {
                eyeIcon.sprite = open ? (spEyeOpen != null ? spEyeOpen : eyeIcon.sprite) : (spEyeClosed != null ? spEyeClosed : eyeIcon.sprite);
                Color ec = open ? new Color(1f, 0.55f, 0.4f, 1f) : (eye.state == EyeSystem.EyeState.Dazzle ? new Color(0.5f, 0.5f, 0.55f, 0.7f) : new Color(0.9f, 0.86f, 0.78f, 0.9f));
                if (!open && eye.state == EyeSystem.EyeState.Closed && player.Hp <= cfg.eyeOpenThreshold) ec = new Color(0.45f, 0.3f, 0.3f, 0.6f);
                eyeIcon.color = ec;
                float fill = 0f; Color rc = new Color(0.85f, 0.2f, 0.12f, 0.9f);
                if (open) { fill = Mathf.Clamp01(eye.OpenTime / cfg.BacklashTime(GameSession.difficulty)); rc = back ? new Color(1f, 0.15f, 0.08f, 1f) : Color.Lerp(new Color(0.95f, 0.8f, 0.5f, 0.9f), new Color(0.9f, 0.2f, 0.1f, 1f), fill); }
                else if (eye.state == EyeSystem.EyeState.Dazzle) { fill = Mathf.Clamp01(eye.DazzleLeft / cfg.eyeDazzle); rc = new Color(0.6f, 0.65f, 0.75f, 0.75f); }
                eyeRing.fillAmount = fill; eyeRing.color = rc;
                float s = open ? 1f + 0.05f * Mathf.Sin(time * 12f) : 1f;
                eyeIcon.rectTransform.localScale = Vector3.one * s;
            }

            // —— 洞察印章 ——
            for (int i = 0; i < 3; i++)
            {
                if (sealAnim[i] > 0f)
                {
                    sealAnim[i] += dt / 0.2f;
                    float k = Mathf.Clamp01(sealAnim[i]);
                    float sc = Mathf.Lerp(2.4f, 1f, 1f - (1f - k) * (1f - k));
                    sealFill[i].rectTransform.localScale = Vector3.one * sc;
                    sealFill[i].color = new Color(1, 1, 1, Mathf.Clamp01(k * 1.6f));
                    if (sealAnim[i] >= 1f) { sealAnim[i] = 0f; sealFill[i].rectTransform.localScale = Vector3.one; sealFill[i].color = Color.white; }
                }
                else if (sealBreak[i] > 0f)
                {
                    sealBreak[i] += dt / 0.35f;
                    float k = Mathf.Clamp01(sealBreak[i]);
                    sealFill[i].rectTransform.localScale = Vector3.one * (1f + k * 0.5f);
                    sealFill[i].rectTransform.anchoredPosition = new Vector2(208 + i * 50 + Mathf.Sin(time * 70f) * 4f * (1f - k), -135);
                    sealFill[i].color = new Color(0.4f, 0.4f, 0.45f, 1f - k);
                    if (sealBreak[i] >= 1f) { sealBreak[i] = 0f; sealFill[i].rectTransform.anchoredPosition = new Vector2(208 + i * 50, -135); sealFill[i].color = new Color(1, 1, 1, 0); }
                }
                else if (i < sealShown) { sealFill[i].color = Color.white; sealFill[i].rectTransform.localScale = Vector3.one; }
            }

            // —— 碎片 ——
            if (shardShown != GameSession.shards) { shardShown = GameSession.shards; shardText.text = shardShown.ToString(); }
            if (shardPunch > 0f)
            {
                shardPunch = Mathf.MoveTowards(shardPunch, 0f, dt * 4f);
                float ps = 1f + shardPunch * 0.35f;
                shardText.rectTransform.localScale = Vector3.one * ps;
                shardIcon.rectTransform.localScale = Vector3.one * ps;
            }

            // —— 进度 ——
            if (runnerMode && LevelManager.I != null)
            {
                float prog = LevelManager.I.Progress01;
                route.fillAmount = (10 + 740 * prog)/760f;
                progDot.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(10f, 750f, prog), 0f);
            }

            // —— Boss 条 ——
            if (bossVisible)
            {
                bossShown = Mathf.MoveTowards(bossShown, bossHp, Mathf.Max(40f, Mathf.Abs(bossShown - bossHp) * 3f) * dt);
                float seg = bossMax / 3f;
                for (int i = 0; i < 3; i++)
                {
                    float v = Mathf.Clamp01((bossShown - i * seg) / seg);
                    bossFill[i].fillAmount = v;
                    bossFill[i].color = i == 2 - bossPhase ? new Color(1f, 0.43f, 0.26f, 1f) : new Color(0.85f, 0.68f, 0.47f, 0.95f);
                }
                float segCenterX = (1 - Mathf.Clamp(bossPhase, 0, 2)) * (356f + 16f);
                bossDiamond.rectTransform.anchoredPosition = new Vector2(segCenterX, 38f);
                float pulse = bossWeak ? 0.75f + 0.25f * Mathf.Sin(time * 14f) : 0.35f;
                bossDiamond.color = new Color(0.9f, bossWeak ? 0.22f : 0.12f, 0.1f, pulse);
                bossDiamond.rectTransform.localScale = Vector3.one * (bossWeak ? 1.25f + 0.12f * Mathf.Sin(time * 14f) : 0.8f);
            }

            // —— 提示 / Toast / 灼 / 标题 ——
            if (runnerMode) ((RectTransform)hintGroup.transform).anchoredPosition = Vector2.up * (162f + 43f * subGroup.alpha);
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, time < hintUntil ? 1f : 0f, dt * 3f);
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, time < toastUntil ? 1f : 0f, dt * 4f);
            float gTarget = eye != null && eye.IsOpen && eye.WarnShown ? (0.65f + 0.35f * Mathf.Sin(time * 16f)) : 0f;
            glyphAlpha = Mathf.MoveTowards(glyphAlpha, gTarget, dt * 6f);
            glyph.color = new Color(0.92f, 0.2f, 0.12f, glyphAlpha);
            glyph.rectTransform.localScale = Vector3.one * (1f + (back ? 0.05f * Mathf.Sin(time * 22f) : 0f));
            if (titleUntil > time - 0.01f)
            {
                float rem = titleUntil - time;
                titleGroup.alpha = Mathf.Clamp01(Mathf.Min(rem * 1.5f, 1f)) * Mathf.Clamp01((titleDuration - rem + 0.01f) * 1.4f);
            }
            else titleGroup.alpha = 0f;

            // UI 版低血量暗角
            float low = player.Dead ? 0f : Mathf.Clamp01((0.3f - hpK) / 0.3f);
            lowGroup.alpha = low * (0.35f + 0.65f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((time * 1.15f % 1f) * Mathf.PI * 2f)), 3f));
        }
    }
}
