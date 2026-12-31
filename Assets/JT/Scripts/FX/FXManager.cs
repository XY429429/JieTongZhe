using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    public class FXManager : MonoBehaviour
    {
        public static FXManager I;
        FXLibrary lib;
        readonly List<Material> ownedMaterials = new List<Material>(8);

        Material Own(Material material)
        {
            ownedMaterials.Add(material);
            return material;
        }

        void OnDestroy()
        {
            if (seal != null) { Destroy(seal.texture); Destroy(seal); }
            if (I == this) I = null;
            foreach (var m in ownedMaterials) if (m != null) Destroy(m);
        }

        Material matAlpha, matAdd, matDissolve;
        Sprite sSoft, sRing, sCrescent, sBlob, sChip, sFlash, sStreak;
        ParticleSystem psDust, psInk, psSpark, psDebris, psGlow;
        readonly Stack<FXSprite> pool = new Stack<FXSprite>();
        static readonly AnimationCurve fade = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0));
        static readonly AnimationCurve fadeLate = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.55f, 0.8f), new Keyframe(1, 0));

        public static FXManager Get()
        {
            if (I == null)
            {
                var go = new GameObject("JT_FX");
                I = go.AddComponent<FXManager>();
            }
            return I;
        }

        void Awake()
        {
            I = this;
            lib = Resources.Load<FXLibrary>("JTFXLibrary");
            if (lib != null) { matAlpha = lib.matAlpha; matAdd = lib.matAdd; matDissolve = lib.matDissolve; }
            if (matAlpha == null) matAlpha = Own(new Material(Shader.Find("Sprites/Default")));
            if (matAdd == null)
            {
                var sh = Shader.Find("JT/SpriteAdditive");
                matAdd = Own(new Material(sh != null ? sh : Shader.Find("Sprites/Default")));
            }
            if (matDissolve == null)
            {
                var sh = Shader.Find("JT/SpriteDissolve");
                if (sh != null) matDissolve = Own(new Material(sh));
            }
            sSoft = lib != null && lib.soft != null ? lib.soft : FXTex.Soft();
            sRing = lib != null && lib.ring != null ? lib.ring : FXTex.Ring();
            sCrescent = lib != null && lib.crescent != null ? lib.crescent : FXTex.Crescent();
            sBlob = lib != null && lib.blob != null ? lib.blob : FXTex.Blob();
            sChip = lib != null && lib.chip != null ? lib.chip : FXTex.Square();
            sFlash = lib != null && lib.flash != null ? lib.flash : FXTex.Flash();
            sStreak = lib != null && lib.streak != null ? lib.streak : FXTex.Streak();

            psDust = MakePS("dust", sSoft, matAlpha, 300, 3, 0.5f, false);
            psInk = MakePS("ink", sBlob, matAlpha, 500, 4, 0.8f, false);
            psSpark = MakePS("spark", sSoft, matAdd, 500, 5, 0.35f, true);
            psDebris = MakePS("debris", sChip, matAlpha, 300, 4, 1.1f, false);
            psGlow = MakePS("glow", sSoft, matAdd, 300, 6, 1.0f, false);
        }

        ParticleSystem MakePS(string name, Sprite sprite, Material mat, int max, int order, float life, bool stretch)
        {
            var go = new GameObject("ps_" + name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var psr = go.GetComponent<ParticleSystemRenderer>();
            var m = Own(new Material(mat));
            m.mainTexture = sprite.texture;
            psr.sharedMaterial = m;
            psr.sortingLayerName = "FX"; psr.sortingOrder = order;
            if (stretch) { psr.renderMode = ParticleSystemRenderMode.Stretch; psr.velocityScale = 0.06f; psr.lengthScale = 1.6f; }
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 1f;
            main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life; main.startSpeed = 0f; main.startSize = 0.3f;
            main.gravityModifier = 0f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = false;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.15f, 1f), new Keyframe(1, 0.2f)));
            var vol = ps.limitVelocityOverLifetime; vol.enabled = true; vol.dampen = 0.08f; vol.limit = 100f;
            ps.Play();
            return ps;
        }

        // ───────── 粒子发射 ─────────
        void Emit(ParticleSystem ps, Vector2 pos, Vector2 vel, float size, float life, Color color, float rot = 0f)
        {
            var ep = new ParticleSystem.EmitParams();
            ep.position = new Vector3(pos.x, pos.y, 0f);
            ep.velocity = new Vector3(vel.x, vel.y, 0f);
            ep.startSize = size;
            ep.startLifetime = life;
            ep.startColor = color;
            ep.rotation = rot;
            ps.Emit(ep, 1);
        }

        public void Dust(Vector2 pos, float scale, bool up)
        {
            int n = Mathf.RoundToInt(5 * scale) + 2;
            for (int i = 0; i < n; i++)
            {
                float dir = Random.value < 0.5f ? -1f : 1f;
                Vector2 v = new Vector2(dir * Random.Range(0.5f, 2.6f) * scale, Random.Range(0.2f, 1.2f) * (up ? 0.6f : 1f));
                Emit(psDust, pos + new Vector2(Random.Range(-0.2f, 0.2f), 0.05f), v, Random.Range(0.25f, 0.55f) * scale, Random.Range(0.3f, 0.6f), new Color(0.72f, 0.79f, 0.86f, 0.45f));
            }
        }

        public void RunDust(Vector2 pos, float dirBack)
        {
            Emit(psDust, pos + new Vector2(-dirBack * 0.15f, 0.05f), new Vector2(-dirBack * Random.Range(0.4f, 1.2f), Random.Range(0.2f, 0.7f)), Random.Range(0.18f, 0.34f), Random.Range(0.25f, 0.45f), new Color(0.72f, 0.79f, 0.86f, 0.32f));
        }

        public void InkSplash(Vector2 pos, Vector2 dir, float scale)
        {
            int n = Mathf.RoundToInt(9 * scale);
            Vector2 d = dir.sqrMagnitude < 0.01f ? Vector2.up : dir.normalized;
            for (int i = 0; i < n; i++)
            {
                float a = Random.Range(-1.1f, 1.1f);
                Vector2 v = Rot(d, a) * Random.Range(2f, 8f) * scale;
                Emit(psInk, pos, v, Random.Range(0.1f, 0.34f) * scale, Random.Range(0.4f, 0.9f), new Color(0.04f, 0.05f, 0.08f, 0.92f), Random.Range(0, 360));
            }
            Emit(psInk, pos, Vector2.zero, 0.8f * scale, 0.35f, new Color(0.04f, 0.05f, 0.08f, 0.8f), Random.Range(0, 360));
        }

        public void Sparks(Vector2 pos, bool trueBlade, float scale)
        {
            Color c = trueBlade ? new Color(1f, 0.38f, 0.2f, 1f) : new Color(0.85f, 0.93f, 1f, 1f);
            int n = Mathf.RoundToInt(10 * scale);
            for (int i = 0; i < n; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 11f) * scale;
                Emit(psSpark, pos, v, Random.Range(0.06f, 0.16f), Random.Range(0.15f, 0.38f), c);
            }
            if (!trueBlade) InkSplash(pos, Vector2.up, 0.5f);
        }

        public void TrueHit(Vector2 pos, float scale)
        {
            Sparks(pos, true, 1.8f * scale);
            SpawnSprite(sFlash, matAdd, pos, 0f, 0.5f * scale, 2.6f * scale, 0.16f, new Color(1f, 0.55f, 0.35f, 1f), 0);
            SpawnSprite(sRing, matAdd, pos, 0f, 0.3f * scale, 3.4f * scale, 0.32f, new Color(1f, 0.3f, 0.18f, 0.9f), 0);
            InkSplash(pos, Vector2.up, 1.1f * scale);
        }

        public void Debris(Vector2 pos, Color c, int count, float power)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0.15f, Mathf.PI - 0.15f);
                Vector2 v = new Vector2(Mathf.Cos(a) * Random.Range(1f, 6f) * power, Mathf.Sin(a) * Random.Range(2f, 8f) * power);
                var ep = new ParticleSystem.EmitParams();
                ep.position = pos; ep.velocity = v; ep.startSize = Random.Range(0.08f, 0.24f);
                ep.startLifetime = Random.Range(0.6f, 1.2f); ep.startColor = c;
                ep.rotation = Random.Range(0, 360); ep.angularVelocity = Random.Range(-540f, 540f);
                psDebris.Emit(ep, 1);
            }
            var main = psDebris.main; main.gravityModifier = 2.4f;
        }

        public void Glow(Vector2 pos, Color c, float size, float life)
        {
            Emit(psGlow, pos, Vector2.zero, size, life, c);
        }

        public void Mote(Vector2 pos, Vector2 vel, Color c, float size, float life)
        {
            Emit(psGlow, pos, vel, size, life, c);
        }

        // ───────── 精灵特效 ─────────
        FXSprite GetSprite()
        {
            while (pool.Count > 0)
            {
                var f = pool.Pop();
                if (f != null) { f.gameObject.SetActive(true); return f; }
            }
            var go = new GameObject("fxs");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "FX";
            var fx = go.AddComponent<FXSprite>();
            fx.sr = sr;
            fx.onDone = x => pool.Push(x);
            return fx;
        }

        public FXSprite SpawnSprite(Sprite s, Material m, Vector2 pos, float rot, float startScale, float endScale, float life, Color color, int order, bool flipX = false, Vector2? scaleXY = null, bool unscaled = false)
        {
            var f = GetSprite();
            f.sr.sprite = s; f.sr.sharedMaterial = m; f.sr.sortingOrder = 8 + order; f.sr.flipX = flipX;
            f.transform.position = new Vector3(pos.x, pos.y, 0f);
            f.transform.rotation = Quaternion.Euler(0, 0, rot);
            f.life = life; f.t = 0f; f.startScale = startScale; f.endScale = endScale; f.color = color; f.spin = 0f;
            f.scaleXY = scaleXY ?? Vector2.one;
            f.alphaCurve = fade; f.unscaled = unscaled;
            f.transform.localScale = new Vector3(startScale * f.scaleXY.x, startScale * f.scaleXY.y, 1f);
            f.sr.color = color;
            return f;
        }

        public void Ripple(Vector2 pos, Color c, float size)
        {
            SpawnSprite(sRing, matAdd, pos, 0f, 0.2f, size, 0.45f, c, 0, false, null, true);
        }

        public void Slash(Vector2 center, int facing, int combo, bool trueBlade)
        {
            // 0 前挥 / 1 反手上撩 / 2 重劈。弧线对称于自身 Y 轴，方向由倾角决定（朝左则镜像倾角）。
            float tilt = combo == 0 ? -18f : combo == 1 ? 18f : -72f;
            float rot = tilt * facing;
            Vector2 sc = combo == 2 ? new Vector2(1.5f, 1.5f) : new Vector2(1.25f, 1f);
            float flipY = combo == 1 ? -1f : 1f;
            Vector2 p = center + new Vector2(facing * (combo == 2 ? 0.95f : 0.85f), combo == 1 ? -0.1f : 0.05f);
            Color core = trueBlade ? new Color(1f, 0.36f, 0.2f, 1f) : new Color(0.86f, 0.93f, 1f, 0.85f);
            SpawnSprite(sCrescent, trueBlade ? matAdd : matAlpha, p, rot, 0.8f, 1.25f, combo == 2 ? 0.2f : 0.15f, core, 1, false, new Vector2(sc.x, flipY * sc.y));
            if (trueBlade)
                SpawnSprite(sCrescent, matAdd, p, rot, 0.8f, 1.3f, 0.24f, new Color(1f, 0.6f, 0.4f, 0.55f), 0, false, new Vector2(sc.x * 1.06f, flipY * sc.y * 1.06f));
        }

        Sprite seal;
        public Sprite Seal => seal != null ? seal : (seal = FXTex.Eclipse());

        public Sprite SoftSprite => sSoft;
        public Sprite RingSprite => sRing;
        public Sprite FlashSprite => sFlash;
        public Sprite BlobSprite => sBlob;
        public Sprite StreakSprite => sStreak;
        public Material AddMat => matAdd;
        public Material AlphaMat => matAlpha;
        public Material DissolveMat => matDissolve;

        static Vector2 Rot(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
