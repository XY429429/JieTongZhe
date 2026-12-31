using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>浅水区：减速 20%，溅起水花。</summary>
    public class WaterZone : MonoBehaviour, IPlayerTouchable
    {
        public float speedMul = 0.8f;
        public float surfaceY;
        int inside;
        float splashT;
        public void OnPlayerEnter(PlayerController p) { inside++; p.externalSpeedMul = speedMul; Sfx.Play("splash", 0.7f); FX.Ripple(new Vector2(p.transform.position.x, surfaceY), new Color(0.7f, 0.9f, 1f, 0.7f), 2.2f); }
        public void OnPlayerStay(PlayerController p)
        {
            p.externalSpeedMul = speedMul;
            splashT -= Time.deltaTime;
            if (splashT <= 0f && p.Grounded)
            {
                splashT = 0.16f;
                FX.Mote(new Vector2(p.transform.position.x, surfaceY + 0.05f), new Vector2(-p.facing * Random.Range(0.5f, 2f), Random.Range(1f, 2.8f)), new Color(0.75f, 0.92f, 1f, 0.6f), 0.14f, 0.5f);
            }
        }
        public void OnPlayerExit(PlayerController p) { inside = Mathf.Max(0, inside - 1); if (inside == 0) p.externalSpeedMul = 1f; }
    }
}
