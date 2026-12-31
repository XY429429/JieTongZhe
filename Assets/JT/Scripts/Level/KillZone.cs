using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>坠入雾中的死区。</summary>
    public class KillZone : MonoBehaviour, IPlayerTouchable
    {
        public void OnPlayerEnter(PlayerController p) { p.FallIntoFog(); }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
