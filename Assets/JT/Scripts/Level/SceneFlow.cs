using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JT
{
    /// <summary>场景流转：墨色淡入淡出 + 异步加载。</summary>
    public class SceneFlow : MonoBehaviour
    {
        static SceneFlow I;
        public static bool Busy;

        public static void Load(string scene, float fade = 0.55f)
        {
            if (I == null) { var go = new GameObject("JT_SceneFlow"); DontDestroyOnLoad(go); I = go.AddComponent<SceneFlow>(); }
            if (Busy) return;
            I.StartCoroutine(I.Go(scene, fade));
        }

        IEnumerator Go(string scene, float fade)
        {
            Busy = true;
            ScreenFX.FadeTo(1f, fade, new Color(0.03f, 0.035f, 0.05f, 1f));
            yield return new WaitForSecondsRealtime(fade + 0.05f);
            TimeFX.ResetAll();
            InkEyeState.Dawn = 0f; InkEyeState.Sunrise = 0f;   // 幕末的假黎明/真黎明不带到下一幕
            var op = SceneManager.LoadSceneAsync(scene);
            while (!op.isDone) yield return null;
            yield return null;
            ScreenFX.FadeTo(0f, fade * 1.2f);
            Busy = false;
        }
    }
}
