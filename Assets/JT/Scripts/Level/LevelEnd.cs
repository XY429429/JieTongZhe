using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>幕终点。</summary>
    public class LevelEnd : MonoBehaviour, IPlayerTouchable
    {
        bool done;
        public void OnPlayerEnter(PlayerController p)
        {
            if (done) return; done = true;
            if (LevelManager.I != null) LevelManager.I.CompleteAct();
        }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
