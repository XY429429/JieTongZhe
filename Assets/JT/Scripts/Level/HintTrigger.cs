using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>进入后弹出一句提示（教学/叙事）。</summary>
    public class HintTrigger : MonoBehaviour, IPlayerTouchable
    {
        [TextArea] public string text;
        public float seconds = 3.2f;
        public bool once = true;
        public string subtitleSpeaker;
        public bool asSubtitle;
        bool shown;
        public void OnPlayerEnter(PlayerController p)
        {
            if (once && shown) return;
            shown = true;
            if (asSubtitle) HUD.Subtitle(text, subtitleSpeaker, seconds);
            else HUD.Hint(text, seconds);
        }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
