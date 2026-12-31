using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JT
{


    public static class Art
    {
        static ArtLibrary lib;
        static readonly HashSet<string> warned = new HashSet<string>();
        public static Sprite Get(string name)
        {
            if (lib == null) lib = Resources.Load<ArtLibrary>("JTArtLibrary");
            if (lib == null) return null;
            var s = lib.Get(name);
            if (s == null && warned.Add(name)) Debug.LogWarning("[JT] 缺少美术: " + name);
            return s;
        }
        public static bool Has(string name) { if (lib == null) lib = Resources.Load<ArtLibrary>("JTArtLibrary"); return lib != null && lib.Get(name) != null; }
    }

    public static class JTFonts
    {
        static TMP_FontAsset body, narrative, brush;
        public static TMP_FontAsset Body => body != null ? body : (body = Load("JTFont_Body"));
        public static TMP_FontAsset Narrative => narrative != null ? narrative : (narrative = Load("JTFont_Narrative"));
        public static TMP_FontAsset Brush => brush != null ? brush : (brush = Load("JTFont_Brush"));
        static TMP_FontAsset Load(string n)
        {
            var f = Resources.Load<TMP_FontAsset>("Fonts/" + n);
            if (f == null) f = Resources.Load<TMP_FontAsset>("Fonts/JTFont_Body");
            return f;
        }
    }

    /// <summary>代码构建 UI 的小工具：保持场景干净，调整布局只改一处。</summary>
    public static class UIKit
    {
        public static readonly Color Ink = new Color(0.05f, 0.055f, 0.07f, 1f);
        public static readonly Color Paper = new Color(0.93f, 0.9f, 0.82f, 1f);
        public static readonly Color Cinnabar = new Color(0.85f, 0.2f, 0.12f, 1f);
        public static readonly Color Mist = new Color(0.72f, 0.78f, 0.85f, 1f);
        public static readonly Color Gold = new Color(0.95f, 0.78f, 0.45f, 1f);

        public static Canvas MakeCanvas(string name, int order, Transform parent = null, bool interactive = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 0.5f;
            if (interactive) go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null, bool raycast = false)
        {
            var rt = Rect(name, parent, anchor, pos, size, pivot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = raycast;
            img.preserveAspect = false;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAlignmentOptions align = TextAlignmentOptions.Center, TMP_FontAsset font = null, Vector2? pivot = null)
        {
            var rt = Rect(name, parent, anchor, pos, box, pivot);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font != null ? font : JTFonts.Body;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.enableWordWrapping = true; t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            return t;
        }

        public static Button InkButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos,
            Vector2 size, System.Action action, float fontSize = 42, string clickSfx = "ui_click")
        {
            var button = UIKit.SealButton(parent, name, label, anchor, pos, size, action, fontSize, clickSfx);
            var bg = button.image;
            bg.type = Image.Type.Simple;
            bg.sprite = Art.Get("ui_brush");
            bg.color = Color.white;
            var colors = button.colors;
            colors.normalColor = (name == "start" || name == "resume" || name == "retry" || name == "close" || (name == "back" && label == "回到主菜单")) ? new Color(0.79f, 0.19f, 0.12f, 1f) : new Color(0.10f, 0.16f, 0.22f, 0.98f);
            colors.highlightedColor = new Color(0.95f, 0.32f, 0.18f);
            colors.selectedColor = new Color(0.64f, 0.20f, 0.10f);
            colors.pressedColor = new Color(0.52f, 0.09f, 0.06f);
            button.colors = colors;
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.color = new Color(1f, 0.94f, 0.82f);
            text.characterSpacing = label.Length <= 4 ? 9f : 1f;
            if (label.Length >= 10) text.fontSize = Mathf.Min(fontSize, 35f);
            UIKit.Img(bg.transform, "mark", Art.Get("ui_diamond"), UIKit.Gold, new Vector2(0, 0.5f),
                new Vector2(23, 0), new Vector2(13, 13));
            return button;
        }

        /// <summary>印章式按钮：纸色底 + 朱砂描边，悬停变红。</summary>
        public static Button SealButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, System.Action onClick, float fontSize = 40f, string clickSfx = "ui_click")
        {
            var bgSprite = Art.Get("ui_button");
            var img = Img(parent, name, bgSprite, new Color(0.93f, 0.9f, 0.82f, 0.92f), anchor, pos, size, null, true);
            if (bgSprite != null && bgSprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.82f, 0.78f, 1f);
            colors.pressedColor = new Color(0.85f, 0.55f, 0.5f, 1f);
            colors.selectedColor = new Color(1f, 0.82f, 0.78f, 1f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.targetGraphic = img;
            var t = Text(img.transform, "label", label, fontSize, new Color(0.08f, 0.07f, 0.09f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center, JTFonts.Narrative);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) btn.onClick.AddListener(() => { if (!string.IsNullOrEmpty(clickSfx)) Sfx.Play(clickSfx); onClick(); });
            var trig = img.gameObject.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => Sfx.Play("ui_hover", 0.7f));
            trig.triggers.Add(e);
            return btn;
        }
    }
}
