using System.Collections.Generic;
using UnityEngine;

namespace JT
{


    /// <summary>
    /// 音频管理：SFX 池（轻微随机音高避免机枪效应、按屏幕位置声像）、
    /// 分层音乐（所有分轨同一 dsp 时刻启动，按局势淡入淡出）、
    /// 循环通道（环境声/滑铲/心跳/反噬，音量实时跟随“音效”设置）、
    /// 慧眼开启时音乐经低通滤波“像隔着一层水听”，关闭后 0.5 秒恢复。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I;

        class MusicLayer
        {
            public string name; public AudioSource src; public AudioLowPassFilter lp;
            public float target, fadeSpeed = 1f, lastCutoff = -1f;
        }

        class LoopChannel
        {
            public string name; public AudioSource src; public float target, volume, fadeSpeed = 8f;
            public bool idle = true;
        }

        AudioLibrary lib;
        AudioSource[] pool = new AudioSource[24];
        int poolIdx;
        readonly List<MusicLayer> layers = new List<MusicLayer>();
        readonly Dictionary<string, LoopChannel> loops = new Dictionary<string, LoopChannel>();
        readonly HashSet<string> warned = new HashSet<string>();
        float lpAmt, muffle;
        GameObject musicRoot;
        float musicGain = 1f;
        float saveTimer;

        static readonly string[] AmbNames = { "amb_clock", "amb_fog", "amb_rain", "amb_water", "amb_wind_arena" };

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
            lib = Resources.Load<AudioLibrary>("JTAudioLibrary");
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("sfx" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f;
                pool[i] = s;
            }
            musicRoot = new GameObject("Music");
            musicRoot.transform.SetParent(transform, false);
        }

        void OnDestroy() { if (I == this) I = null; }

        void OnApplicationQuit() { if (JTSettings.dirty) JTSettings.Save(); }

        public bool HasClip(string n) => lib != null && lib.Has(n);

        // ───────────── SFX ─────────────
        public void PlaySfx(string name, float vol = 1f, float pitch = 1f, float pan = 0f, bool vary = true)
        {
            if (lib == null) return;
            var clip = lib.Get(name);
            if (clip == null)
            {
                if (warned.Add(name)) Debug.LogWarning("[JT] 缺少音频: " + name);
                return;
            }
            var s = pool[poolIdx]; poolIdx = (poolIdx + 1) % pool.Length;
            s.Stop();
            s.pitch = pitch * (vary ? 1f + Random.Range(-0.035f, 0.035f) : 1f);
            s.panStereo = pan;
            s.volume = Mathf.Clamp01(vol * JTSettings.sfx);
            s.clip = clip;
            s.Play();
        }

        // ───────────── 循环通道 ─────────────
        /// <summary>把某个循环音效淡入/淡出到目标音量（0 即停止）。可每帧调用，内部自动去重。</summary>
        public void SetLoop(string name, float vol, float fade = 0.15f)
        {
            if (string.IsNullOrEmpty(name)) return;
            vol = Mathf.Clamp01(vol);
            LoopChannel ch;
            if (!loops.TryGetValue(name, out ch))
            {
                if (vol <= 0.001f) return;      // 没开过的通道不需要创建
                var clip = lib != null ? lib.Get(name) : null;
                if (clip == null)
                {
                    if (warned.Add(name)) Debug.LogWarning("[JT] 缺少音频: " + name);
                    return;
                }
                var go = new GameObject("loop_" + name);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = clip; s.loop = true; s.volume = 0f; s.spatialBlend = 0f; s.playOnAwake = false;
                ch = new LoopChannel { name = name, src = s };
                loops[name] = ch;
            }
            ch.target = vol;
            ch.fadeSpeed = 1f / Mathf.Max(0.02f, fade);
        }

        /// <summary>按幕次切换环境声底噪：1 钟楼（钟摆+雾）2 镜街（雨+积水+雾）3 无相之庭（风+雾）0 静音。</summary>
        public void SetAmbience(int act)
        {
            float[] mix;
            switch (act)
            {
                case 1: mix = new[] { 0.34f, 0.26f, 0f, 0f, 0f }; break;
                case 2: mix = new[] { 0f, 0.22f, 0.34f, 0.24f, 0f }; break;
                case 3: mix = new[] { 0f, 0.32f, 0f, 0f, 0.30f }; break;
                default: mix = new float[5]; break;
            }
            for (int i = 0; i < AmbNames.Length; i++) SetLoop(AmbNames[i], mix[i], act == 0 ? 0.5f : 1.2f);
        }

        public void SilenceLoops(float fade = 0.1f)
        {
            foreach (var kv in loops) { kv.Value.target = 0f; kv.Value.fadeSpeed = 1f / Mathf.Max(0.02f, fade); }
        }

        // ───────────── 音乐 ─────────────
        public void PlayMusic(string[] stems, float[] volumes, float fadeIn = 1.5f)
        {
            StopMusic(0.4f);
            double start = AudioSettings.dspTime + 0.15;
            for (int i = 0; i < stems.Length; i++)
            {
                var clip = lib != null ? lib.Get(stems[i]) : null;
                if (clip == null) { if (warned.Add(stems[i])) Debug.LogWarning("[JT] 缺少音乐: " + stems[i]); continue; }
                var go = new GameObject("mus_" + stems[i]);
                go.transform.SetParent(musicRoot.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = clip; s.loop = true; s.volume = 0f; s.spatialBlend = 0f;
                var lp = go.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = 22000f;
                s.PlayScheduled(start);
                layers.Add(new MusicLayer { name = stems[i], src = s, lp = lp, target = volumes != null && i < volumes.Length ? volumes[i] : 1f, fadeSpeed = 1f / Mathf.Max(0.05f, fadeIn) });
            }
        }

        public void PlayMusicOnce(string name, float vol = 1f)
        {
            StopMusic(0.4f);
            var clip = lib != null ? lib.Get(name) : null;
            if (clip == null) { if (warned.Add(name)) Debug.LogWarning("[JT] 缺少音乐: " + name); return; }
            var go = new GameObject("mus_" + name);
            go.transform.SetParent(musicRoot.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.volume = 0f; s.spatialBlend = 0f;
            var lp = go.AddComponent<AudioLowPassFilter>(); lp.cutoffFrequency = 22000f;
            s.Play();
            layers.Add(new MusicLayer { name = name, src = s, lp = lp, target = vol, fadeSpeed = 0.7f });
        }

        public void SetLayer(string name, float volume, float fade = 1.2f)
        {
            foreach (var l in layers)
                if (l.name == name) { l.target = volume; l.fadeSpeed = 1f / Mathf.Max(0.05f, fade); }
        }

        public void StopMusic(float fade = 1f)
        {
            foreach (var l in layers)
            {
                l.target = 0f; l.fadeSpeed = 1f / Mathf.Max(0.05f, fade);
                if (l.src != null) Destroy(l.src.gameObject, fade + 0.1f);
            }
            layers.Clear();
        }

        public void SetMuffle(float amount) { muffle = Mathf.Clamp01(amount); }
        public void SetMusicGain(float g) { musicGain = g; }

        /// <summary>测试/诊断用：当前音频子系统一句话快照。</summary>
        public string DebugSummary()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("lib=").Append(lib != null ? lib.names.Count + " clips" : "null");
            sb.Append(" layers=[");
            for (int i = 0; i < layers.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(layers[i].name).Append(":").Append(layers[i].src != null ? layers[i].src.volume.ToString("F2") + (layers[i].src.isPlaying ? ">play" : ">idle") : "null");
            }
            sb.Append("] loops=[");
            bool first = true;
            foreach (var kv in loops)
            {
                if (kv.Value.volume <= 0.005f) continue;
                if (!first) sb.Append(", ");
                sb.Append(kv.Key).Append(":").Append(kv.Value.volume.ToString("F2")).Append(kv.Value.src != null && kv.Value.src.isPlaying ? ">play" : ">idle");
                first = false;
            }
            sb.Append("] listeners=").Append(FindObjectsOfType<AudioListener>().Length);
            sb.Append(" master=").Append(AudioListener.volume.ToString("F2")).Append(" music=").Append(JTSettings.music.ToString("F2")).Append(" sfx=").Append(JTSettings.sfx.ToString("F2"));
            return sb.ToString();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // 设置延时落盘：拖动滑条时不每帧写 PlayerPrefs
            if (JTSettings.dirty) { saveTimer += dt; if (saveTimer > 0.35f) JTSettings.Save(); } else saveTimer = 0f;

            // 低通：慧眼开启快、关闭慢（0.5s 回弹）
            float want = Mathf.Max(EyeSystem.Level, muffle);
            lpAmt = Mathf.MoveTowards(lpAmt, want, dt / (want > lpAmt ? 0.25f : 0.5f));
            float cutoff = 22000f * Mathf.Pow(750f / 22000f, lpAmt);
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var l = layers[i];
                if (l.src == null) { layers.RemoveAt(i); continue; }
                float tv = l.target * JTSettings.music * musicGain;
                float current = l.src.volume;
                if (current != tv) l.src.volume = Mathf.MoveTowards(current, tv, dt * l.fadeSpeed);
                if (l.lp != null && l.lastCutoff != cutoff)
                {
                    l.lp.cutoffFrequency = cutoff;
                    l.lastCutoff = cutoff;
                }
            }

            // 循环通道：音量实时跟随音效设置，归零后暂停播放
            foreach (var kv in loops)
            {
                var c = kv.Value;
                if (c.src == null || (c.target == 0f && c.idle)) continue;
                c.volume = Mathf.MoveTowards(c.volume, c.target, dt * c.fadeSpeed);
                c.src.volume = c.volume * JTSettings.sfx;
                c.idle = c.target == 0f && c.volume == 0f;
                if (c.target <= 0.0001f && c.volume <= 0.0005f) { if (c.src.isPlaying) c.src.Stop(); }
                else if (c.target > 0.0001f && !c.src.isPlaying) c.src.Play();
            }
        }
    }

    /// <summary>静态门面：调用方不需要关心 AudioManager 是否存在。</summary>
    public static class Sfx
    {
        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (AudioManager.I != null) AudioManager.I.PlaySfx(name, vol, pitch);
        }
        /// <summary>按屏幕位置声像。</summary>
        public static void PlayAt(string name, Vector2 worldPos, float vol = 1f, float pitch = 1f)
        {
            if (AudioManager.I == null) return;
            float pan = 0f;
            var cam = Camera.main;
            if (cam != null)
            {
                float halfW = cam.orthographicSize * cam.aspect;
                pan = Mathf.Clamp((worldPos.x - cam.transform.position.x) / Mathf.Max(0.1f, halfW), -1f, 1f) * 0.75f;
            }
            AudioManager.I.PlaySfx(name, vol, pitch, pan);
        }
        public static void PlayVaried(string baseName, int count, float vol = 1f, float pitch = 1f)
        {
            Play(baseName + "_" + Random.Range(1, count + 1), vol, pitch);
        }
        /// <summary>循环音效：vol=0 停止，其余为淡入/淡出目标音量。</summary>
        public static void SetLoop(string name, float vol, float fade = 0.15f)
        {
            if (AudioManager.I != null) AudioManager.I.SetLoop(name, vol, fade);
        }
    }
}
