using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    public class Pickup : MonoBehaviour, IPlayerTouchable
    {
        public PickupKind kind = PickupKind.Shard;
        public string id;
        public float bobAmplitude = 0.12f;
        public float bobSpeed = 2.2f;
        public SpriteRenderer sprite;
        public SpriteRenderer glow;
        public Transform visual;
                bool taken;
        float t0;
        Vector3 basePos;
        static int comboCount; static float comboTime;

        void OnEnable() { taken = false; }
        void Start() { t0 = Random.value * 6f; basePos = visual != null ? visual.localPosition : Vector3.zero; }

        void Update()
        {
            if (taken || visual == null) return;
            float t = Time.time + t0;
            visual.localPosition = basePos + new Vector3(0f, Mathf.Sin(t * bobSpeed) * bobAmplitude, 0f);
            if (glow != null)
            {
                var c = glow.color; c.a = 0.55f + 0.25f * Mathf.Sin(t * 3.1f); glow.color = c;
                glow.transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 2.3f));
            }
            if (kind == PickupKind.Firefly && Random.value < 0.06f)
                FX.Mote((Vector2)transform.position + Random.insideUnitCircle * 0.25f, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.5f)), new Color(0.85f, 1f, 0.5f, 0.8f), 0.12f, 0.9f);
        }

        public void OnPlayerEnter(PlayerController p)
        {
            if (taken) return;
            taken = true;
            Vector2 pos = transform.position;
            if (kind == PickupKind.Shard)
            {
                GameSession.shards++;
                if (!string.IsNullOrEmpty(id)) GameSession.collected.Add(id);
                if (Time.time - comboTime > 1.2f) comboCount = 0;
                comboTime = Time.time; comboCount = Mathf.Min(comboCount + 1, 3);
                Sfx.Play("shard_" + comboCount);
                FX.Glow(pos, new Color(0.55f, 0.85f, 1f, 0.9f), 1.2f, 0.4f);
                FX.Sparks(pos, false, 0.6f);
                HUD.Pulse(HUD.Pulses.Shard);
            }
            else
            {
                p.Heal(JTConfig.I.healFirefly);
                Sfx.Play("heal_firefly");
                FX.Glow(pos, new Color(0.9f, 1f, 0.5f, 0.9f), 2.4f, 0.7f);
                for (int i = 0; i < 12; i++) FX.Mote(pos, Random.insideUnitCircle * 2.2f + Vector2.up, new Color(0.9f, 1f, 0.55f, 0.9f), 0.14f, 0.9f);
                HUD.Toast("萤火 · 生命 +" + Mathf.RoundToInt(JTConfig.I.healFirefly));
                HUD.Pulse(HUD.Pulses.Heal);
            }
            gameObject.SetActive(false);
        }
        public void OnPlayerStay(PlayerController p) { }
        public void OnPlayerExit(PlayerController p) { }
    }
}
