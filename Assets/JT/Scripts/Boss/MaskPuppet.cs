using UnityEngine;

namespace JT
{
    /// <summary>面傀：被吃掉的名字捏成的傀儡。只有慧眼下的一刀能斩碎（掉落洞察），否则只能躲；靠近玩家会自爆。</summary>
    public class MaskPuppet : MonoBehaviour, IHittable
    {
        public float damage = 24f, speed = 2.8f; PlayerController player; float age; bool dead; float stepT;

        public static MaskPuppet Spawn(Vector2 pos, float damage)
        {
            var go = new GameObject("puppet"); go.layer = LayerMask.NameToLayer("Enemy");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Art.Get("puppet"); sr.sortingLayerName = "Enemy"; sr.sortingOrder = 5; sr.sharedMaterial = FXManager.Get().AlphaMat;
            var c = go.AddComponent<BoxCollider2D>(); c.size = new Vector2(1f, 1.8f); c.offset = new Vector2(0, 0.9f); c.isTrigger = true;
            var p = go.AddComponent<MaskPuppet>(); p.damage = damage;
            return p;
        }

        void Start() { player = LevelManager.ResolvePlayer(); }

        void Update()
        {
            if (player == null || dead) return;
            age += Time.deltaTime;
            float dir = Mathf.Sign(player.transform.position.x - transform.position.x);
            transform.position += new Vector3(dir * speed * Time.deltaTime, 0, 0);
            stepT -= Time.deltaTime;
            if (stepT <= 0f) { stepT = 0.36f; Sfx.PlayAt("puppet_step", transform.position, 0.55f); }
            var s = transform.localScale; s.x = dir == 0 ? s.x : -dir * Mathf.Abs(s.x == 0 ? 1 : s.x); transform.localScale = s;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(age * 9f) * 5f);
            if (Mathf.Abs(player.transform.position.x - transform.position.x) < 1.3f && Mathf.Abs(player.transform.position.y - transform.position.y) < 1.6f || age > 7f) Explode();
        }

        void Explode()
        {
            if (dead) return; dead = true;
            FX.InkSplash(transform.position + Vector3.up, Vector2.up, 1.4f); Sfx.PlayAt("puppet_boom", transform.position);
            DangerZone.Make(transform.position + Vector3.up, new Vector2(3.2f, 3f), true, 0.0f, 0.12f, damage);
            Destroy(gameObject);
        }

        public HitResult OnPlayerHit(HitInfo info)
        {
            if (dead) return HitResult.None;
            if (!info.trueBlade) return HitResult.Dull;
            dead = true;
            FX.TrueHit(transform.position + Vector3.up, 1f); Sfx.PlayAt("mask_break", transform.position);
            if (player == null) player = LevelManager.ResolvePlayer();
            if (player != null && player.insight != null) player.insight.Add(1);
            Destroy(gameObject);
            return HitResult.Kill;
        }
    }
}
