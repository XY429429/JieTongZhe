using UnityEngine;
using UnityEngine.UI;

namespace JT
{
    /// <summary>
    /// 跑酷关卡的迷雾总控：根据玩家位置算出当前雾浓度，
    /// 驱动全屏后处理雾气（InkEyeState.Fog → 柔焦 + 乳白雾色）与屏幕空间的漂移雾团，
    /// 开慧眼时雾气随真界一起消散，障碍随之现形（FogHidden 读取同一份浓度）。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class FogDirector : MonoBehaviour
    {
        public PlayerController player;
        [Tooltip("雾浓度取玩家前方多少米（让雾略早于脚步漫上来）")]
        public float lookAhead = 1.0f;

        Canvas canvas;
        CanvasGroup group;

        void Start()
        {
            if (player == null) player = FindObjectOfType<PlayerController>();
            canvas = UIKit.MakeCanvas("FogOverlay", 90, transform, interactive: false);
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false; group.alpha = 0f;
            var root = (RectTransform)canvas.transform;

            // 乳白底色：整体抬高暗部，让画面发灰发朦
            var tint = UIKit.Img(root, "tint", null, new Color(0.72f, 0.78f, 0.86f, 0.10f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2600, 1500));
            tint.raycastTarget = false;

            // 屏幕空间漂移雾团：远近两层，慢速横向流动
            var rnd = new System.Random(11);
            for (int i = 0; i < 10; i++)
            {
                float y = -0.44f + (float)rnd.NextDouble() * 0.88f;
                float x = -950f + (float)rnd.NextDouble() * 1900f;
                float w = 1100f + (float)rnd.NextDouble() * 760f;
                float a = 0.06f + (float)rnd.NextDouble() * 0.08f;
                var f = UIKit.Img(root, "smoke" + i, Art.Get("ui_smoke"), new Color(0.80f, 0.86f, 0.94f, a), new Vector2(0.5f, 0.5f), new Vector2(x, y * 1080f), new Vector2(w, w * 0.36f));
                f.raycastTarget = false;
                var d = f.gameObject.AddComponent<UIDrift>(); d.speed = 14f + (float)rnd.NextDouble() * 26f;
            }
            // 顶部与底部更浓的雾带（镜头边缘总是最先被雾吞没）
            var top = UIKit.Img(root, "topband", Art.Get("ui_smoke"), new Color(0.84f, 0.89f, 0.95f, 0.14f), new Vector2(0.5f, 1f), new Vector2(0, 90), new Vector2(2400, 620));
            top.raycastTarget = false;
            var bot = UIKit.Img(root, "botband", Art.Get("ui_smoke"), new Color(0.84f, 0.89f, 0.95f, 0.16f), new Vector2(0.5f, 0f), new Vector2(0, -130), new Vector2(2400, 680));
            bot.raycastTarget = false;

            canvas.enabled = false;
        }

        void Update()
        {
            if (player == null) { player = FindObjectOfType<PlayerController>(); if (player == null) { Apply(0f); return; } }
            float raw = FogField.AmountAt(player.transform.position.x + lookAhead);
            FogField.Screen = raw;
            float visual = raw * (1f - EyeSystem.Level);     // 慧眼开的瞬间雾气退散，露出真界
            Apply(visual);
            InkEyeState.Fog = visual;
        }

        void Apply(float a)
        {
            if (group != null)
            {
                group.alpha = a;
                bool on = a > 0.01f;
                if (canvas.enabled != on) canvas.enabled = on;
            }
        }

        void OnDestroy()
        {
            InkEyeState.Fog = 0f;
            FogField.Screen = 0f;
        }
    }
}
