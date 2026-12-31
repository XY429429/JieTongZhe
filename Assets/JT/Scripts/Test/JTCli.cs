using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JT
{


    /// <summary>按 BotCue 自动玩跑酷幕。</summary>
    public class BotInput : IInputSource
    {
        struct Press { public string key; public float until; public float value; }
        readonly List<BotCue> cues = new List<BotCue>();
        readonly HashSet<BotCue> fired = new HashSet<BotCue>();
        readonly List<Press> active = new List<Press>();
        PlayerController player;
        public System.Action<InputFrame> Override;   // Boss 机器人可以直接改写输入
        public bool HoldEye;                         // 测试：全程按住慧眼（-jt-hold-eye）

        public void Refresh()
        {
            cues.Clear(); fired.Clear(); active.Clear();
            cues.AddRange(Object.FindObjectsOfType<BotCue>());
            cues.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            player = Object.FindObjectOfType<PlayerController>();
            if (player != null)
            {
                foreach (var c in cues) if (c.transform.position.x < player.transform.position.x) fired.Add(c);
                player.Respawned -= Refresh; player.Respawned += Refresh;
            }
        }

        public void Poll(ref InputFrame f)
        {
            if (player == null) { player = Object.FindObjectOfType<PlayerController>(); if (player == null) return; }
            float x = player.transform.position.x;
            float now = Time.time;
            foreach (var c in cues)
            {
                if (c == null || fired.Contains(c)) continue;
                if (x >= c.transform.position.x)
                {
                    fired.Add(c);
                    active.Add(new Press { key = c.action, until = now + Mathf.Max(0.05f, c.hold), value = c.value });
                }
            }
            for (int i = active.Count - 1; i >= 0; i--) if (now > active[i].until) active.RemoveAt(i);
            foreach (var p in active)
            {
                switch (p.key)
                {
                    case "jump": case "jump2": f.jumpHeld = true; break;
                    case "slide": f.slideHeld = true; f.slideDown = true; break;
                    case "dash": f.dashDown = true; break;
                    case "attack": f.attackDown = true; f.attackHeld = true; break;
                    case "eye": f.eyeHeld = true; break;
                    case "move": f.move = p.value; break;
                }
            }
            // 短促动作只触发一帧
            for (int i = active.Count - 1; i >= 0; i--) if (active[i].key == "dash" || active[i].key == "attack" || active[i].key == "slide") active.RemoveAt(i);
            if (HoldEye) f.eyeHeld = true;
            Override?.Invoke(f);
        }
    }
}
