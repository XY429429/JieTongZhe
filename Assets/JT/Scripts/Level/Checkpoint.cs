using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>检查点：钟声一响即存档。</summary>
    public class Checkpoint : MonoBehaviour, IPlayerTouchable
    {
        public int index;
        public Transform respawnPoint;
        public Transform bellVisual;
        public SpriteRenderer glow;
        public bool isStart;
        public bool reached { get; private set; }
        float ringT = 9f;

        void Update()
        {
            ringT += Time.deltaTime;
            if (bellVisual != null)
            {
                float k = Mathf.Clamp01(1f - ringT / 2.2f);
                bellVisual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(ringT * 9f) * 14f * k * k);
            }
            if (glow != null)
            {
                var c = glow.color; c.a = reached ? 0.35f + 0.1f * Mathf.Sin(Time.time * 2f) : 0.08f; glow.color = c;
            }
        }

        public void Reach(bool silent)
        {
            if (reached) return;
            reached = true;
            if (!silent)
            {
                ringT = 0f;
                Sfx.Play("checkpoint_bell");
                HUD.Toast("钟声 · 检查点");
                FX.Ripple(transform.position + Vector3.up, new Color(0.9f, 0.8f, 0.5f, 0.8f), 3f);
            }
            if (LevelManager.I != null) LevelManager.I.SetCheckpoint(this);
        }

        public Vector2 RespawnPos => respawnPoint != null ? (Vector2)respawnPoint.position : (Vector2)transform.position;
        public void OnPlayerEnter(PlayerController p) { Reach(isStart); }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
