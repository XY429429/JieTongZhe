using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>按名字查找音频片段的资源库（由编辑器脚本从 Audio 目录生成）。</summary>
    public class AudioLibrary : ScriptableObject
    {
        public List<string> names = new List<string>();
        public List<AudioClip> clips = new List<AudioClip>();
        Dictionary<string, AudioClip> map;

        public AudioClip Get(string n)
        {
            if (map == null)
            {
                map = new Dictionary<string, AudioClip>();
                for (int i = 0; i < names.Count && i < clips.Count; i++) if (clips[i] != null) map[names[i]] = clips[i];
            }
            map.TryGetValue(n, out var c);
            return c;
        }
        public bool Has(string n) => Get(n) != null;
    }
}
