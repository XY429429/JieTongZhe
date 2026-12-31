using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>能力解锁（关卡即成长）。</summary>
    public class AbilityUnlock : MonoBehaviour, IPlayerTouchable
    {
        public bool doubleJump, dash, airDash;
        public string toast;
        bool used;
        public void OnPlayerEnter(PlayerController p)
        {
            if (used) return; used = true;
            if (doubleJump) p.canDoubleJump = true;
            if (dash) p.canDash = true;
            if (airDash) p.canAirDash = true;
            if (!string.IsNullOrEmpty(toast)) HUD.Toast(toast);
            Sfx.Play("heal_firefly", 0.8f, 1.2f);
        }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
