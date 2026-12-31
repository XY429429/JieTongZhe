using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    // ═════════════════════════════════════════════════════════════
    //  平台
    // ═════════════════════════════════════════════════════════════
    /// <summary>移动货架：上下漂浮，被踩上去后摇晃并坍塌，几秒后恢复。</summary>
    [DefaultExecutionOrder(-100)]
    public class MovingShelf : MonoBehaviour
    {
        public PlatformCarrier carrier;
        public Collider2D col;
        public Transform visual;
        public Vector2 amplitude = new Vector2(0f, 1.2f);
        public float period = 3.4f;
        public float phase;
        public bool collapses = true;
        public float collapseDelay = 0.65f;
        public float respawnDelay = 3.2f;

        Vector3 origin;
        float standT;
        bool collapsed;
        float collapseT;
        float respawnAt;
        PlayerController player;
        SpriteRenderer[] renderers;
        SpriteRenderer[] VisualRenderers => renderers ??= visual.GetComponentsInChildren<SpriteRenderer>();

        void Start()
        {
            origin = transform.position;
            if (carrier == null) carrier = GetComponent<PlatformCarrier>();
            player = LevelManager.ResolvePlayer();
        }

        void Update()
        {
            if (collapsed)
            {
                bool fading = collapseT * 1.4f < 1f;
                collapseT += Time.deltaTime;
                if (visual != null && fading)
                {
                    visual.localPosition = new Vector3(0f, -collapseT * collapseT * 9f, 0f);
                    visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(collapseT * 7f) * 12f * Mathf.Min(1f, collapseT));
                    foreach (var r in VisualRenderers) { var c = r.color; c.a = Mathf.Clamp01(1f - collapseT * 1.4f); r.color = c; }
                }
                if (Time.time >= respawnAt) Restore();
                return;
            }

            float k = Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / period);
            Vector3 np = origin + new Vector3(amplitude.x * k, amplitude.y * k, 0f);
            carrier.MoveTo(np);

            if (collapses && player != null)
            {
                bool on = player.CurrentGround == col;
                standT = on ? standT + Time.deltaTime : Mathf.Max(0f, standT - Time.deltaTime * 2f);
                if (visual != null && on) visual.localPosition = new Vector3(Mathf.Sin(Time.time * 40f) * 0.02f * (standT / collapseDelay), 0f, 0f);
                if (standT >= collapseDelay) Collapse();
            }
        }

        void Collapse()
        {
            collapsed = true; collapseT = 0f; standT = 0f;
            col.enabled = false;
            respawnAt = Time.time + respawnDelay;
            FX.Debris(transform.position, new Color(0.3f, 0.22f, 0.16f), 14, 1.1f);
            FX.Dust(transform.position, 1.4f, true);
            Sfx.PlayAt("hit_wood", transform.position, 0.8f);
            CameraRig.Shake(0.15f);
        }

        public void Restore()
        {
            collapsed = false; standT = 0f;
            col.enabled = true;
            if (visual != null)
            {
                visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity;
                foreach (var r in VisualRenderers) { var c = r.color; c.a = 1f; r.color = c; }
            }
        }
    }
}
