using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JT
{
    /// <summary>全部美术精灵的名字索引（由编辑器脚本生成，位于 Resources）。运行时按名字取图。</summary>
    public class ArtLibrary : ScriptableObject
    {
        public List<string> names = new List<string>();
        public List<Sprite> sprites = new List<Sprite>();
        Dictionary<string, Sprite> map;
        public Sprite Get(string n)
        {
            if (map == null)
            {
                map = new Dictionary<string, Sprite>();
                for (int i = 0; i < names.Count && i < sprites.Count; i++) if (sprites[i] != null) map[names[i]] = sprites[i];
            }
            map.TryGetValue(n, out var s);
            return s;
        }
    }
}
