using System.Collections.Generic;
using UnityEngine;

namespace JT
{
    /// <summary>
    /// 围巾：一条 Verlet 链 + 动态网格。红围巾是画面里唯一饱和的暖色、也是玩家在雾里的视觉锚点，
    /// 跑动时拖出约 1.5m 的尾迹，比身体慢半拍；挥刀、受击、冲刺都会让它飞起来。
    /// </summary>
    [DefaultExecutionOrder(160)]
    public class ScarfRibbon : MonoBehaviour
    {
        public LanPuppet puppet;
        public PlayerController player;
        public Material material;
        public int segments = 14;
        public float length = 1.5f;
        public float widthStart = 0.20f, widthEnd = 0.11f;
        public string sortingLayer = "Player";
        public int sortingOrder = 5;
        public Color tint = Color.white;

        Vector2[] pos, prev;
        float segLen;
        Mesh mesh;
        GameObject meshGo;
        Vector3[] verts; Vector2[] uvs; Color[] cols; int[] tris;
        bool inited;
        float previousStep;

        void Start()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (puppet == null) puppet = GetComponentInParent<LanPuppet>();
            Init();
        }

        void Init()
        {
            if (inited) return;
            inited = true;
            // 2026-12-23 美术升级：更密的段数 + 更宽更平整的绸带（旧场景里序列化的 14 段/0.20→0.11 宽在此统一覆盖）
            segments = Mathf.Max(segments, 22);
            widthStart = 0.215f; widthEnd = 0.125f;
            pos = new Vector2[segments + 1]; prev = new Vector2[segments + 1];
            segLen = length / segments;
            Vector2 a = puppet != null ? puppet.ScarfAnchorWorld : (Vector2)transform.position;
            for (int i = 0; i <= segments; i++) { pos[i] = a + new Vector2(-i * segLen, 0f); prev[i] = pos[i]; }

            mesh = new Mesh { name = "Scarf" };
            mesh.MarkDynamic();
            int n = (segments + 1) * 2;
            verts = new Vector3[n]; uvs = new Vector2[n]; cols = new Color[n];
            tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                int v = i * 2, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 1; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                uvs[i * 2] = new Vector2(u, 0f); uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            mesh.vertices = verts; mesh.uv = uvs; mesh.colors = cols; mesh.triangles = tris;

            meshGo = new GameObject("ScarfMesh");
            var mf = meshGo.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var mr = meshGo.AddComponent<MeshRenderer>();
            if (material == null) fallback = new Material(Shader.Find("Sprites/Default"));
            mr.sharedMaterial = material != null ? material : fallback;
            mr.sortingLayerName = sortingLayer; mr.sortingOrder = sortingOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        Material fallback;

        void OnDestroy()
        {
            if (fallback != null) Destroy(fallback);
            if (meshGo != null) Destroy(meshGo);
            if (mesh != null) Destroy(mesh);
        }

        public void Snap()
        {
            if (!inited) Init();
            Vector2 a = puppet.ScarfAnchorWorld;
            previousStep = 0f;
            for (int i = 0; i <= segments; i++) { pos[i] = a + new Vector2(-i * segLen * player.facing, 0f); prev[i] = pos[i]; }
        }

        void LateUpdate()
        {
            if (!inited || player == null || puppet == null) return;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                dt = Mathf.Min(dt, 1f / 30f);
                Simulate(dt);
            }
            BuildMesh();
        }

        void Simulate(float dt)
        {
            Vector2 anchor = puppet.ScarfAnchorWorld;
            Vector2 vel = player.motor.velocity;
            float speed = vel.magnitude;
            float t = Time.time;
            float damp = previousStep > 0f ? Mathf.Exp(-7f * dt) * dt / previousStep : 0f;
            previousStep = dt;
            int face = player.facing;
            bool dashing = player.state == LocoState.Dash;
            bool dead = player.Dead;

            // 相对气流：与运动方向相反；静止时轻微飘动
            Vector2 wind = -vel * 0.60f + new Vector2(-face * 0.55f, 0.45f);
            if (dashing) wind += new Vector2(-face * 8.5f, 1.2f);
            if (player.state == LocoState.Slide) wind += new Vector2(-face * 2.2f, 3.0f);
            float gravity = dead ? -13f : -6.8f;

            // 在围巾根部的移动坐标系中积分，避免把整个人的位移累积为布料速度。
            Vector2 shift = anchor - pos[0];
            if (shift.sqrMagnitude > length * length) { Snap(); return; }
            float flow = Mathf.Clamp01(Mathf.Abs(vel.x) / 8f);
            float drop = dead ? 1.28f : Mathf.Lerp(0.89f, 0.05f, flow);
            drop += Mathf.Clamp(vel.y * 0.042f, -0.54f, 0.58f);
            pos[0] = anchor; prev[0] = anchor;
            for (int i = 1; i <= segments; i++)
            {
                float k = (float)i / segments;
                Vector2 v = (pos[i] - prev[i]) * damp;
                pos[i] += shift;
                prev[i] = pos[i];
                Vector2 acc = new Vector2(0f, gravity) + wind * (2.4f + 2.0f * k);
                // 柔和的布面波动（比旧版频率低、幅度小，飘带不再折成弯管）
                acc.y += Mathf.Sin(t * 7.3f - i * 0.58f) * (3.4f + speed * 0.42f) * k;
                acc.x += Mathf.Sin(t * 5.6f - i * 0.48f + 1.7f) * 1.25f * k;
                pos[i] += v + acc * (dt * dt);
            }
            // 从领口逐段限制弯曲角，保留末端惯性。每段只投影一次，长度恒定。
            float angle = drop * 0.25f;
            for (int i = 1; i <= segments; i++)
            {
                float k = (float)i / segments;
                float wave = Mathf.Sin(t * (4.5f + 3f * flow) - k * 8f);
                float rest = drop * Mathf.Min(1f, k * 3f) + wave * (0.13f + k * 0.26f);
                Vector2 delta = pos[i] - pos[i - 1];
                float bend = Mathf.Atan2(-delta.y, Mathf.Max(0.001f, -face * delta.x));
                float target = Mathf.Lerp(rest, bend, 0.32f + k * 0.26f);
                angle = Mathf.MoveTowards(angle, Mathf.Clamp(target, -1.25f, 1.42f), 0.18f);
                pos[i] = pos[i - 1] + new Vector2(-face * Mathf.Cos(angle), -Mathf.Sin(angle)) * segLen;
            }
        }

        void BuildMesh()
        {
            float t = Time.time;
            for (int i = 0; i <= segments; i++)
            {
                Vector2 a = pos[Mathf.Max(0, i - 1)], b = pos[Mathf.Min(segments, i + 1)];
                Vector2 tan = b - a;
                if (tan.sqrMagnitude < 1e-8f) tan = Vector2.left;
                tan.Normalize();
                Vector2 nrm = new Vector2(-tan.y, tan.x);
                float k = (float)i / segments;
                float w = Mathf.Lerp(widthStart, widthEnd, k) * (1f - 0.7f * Mathf.Pow(k, 9f));
                // 绸带的翻折：宽度随行波收缩（像布料在风中扭转），比旧版更平缓
                float fold = Mathf.Cos(t * 4.4f - i * 0.52f);
                w *= 0.64f + 0.36f * Mathf.Abs(fold);
                Vector2 p = pos[i];
                verts[i * 2] = new Vector3(p.x + nrm.x * w * 0.5f, p.y + nrm.y * w * 0.5f, 0f);
                verts[i * 2 + 1] = new Vector3(p.x - nrm.x * w * 0.5f, p.y - nrm.y * w * 0.5f, 0f);
                // 截面明暗：迎光一侧亮、背光一侧暗（圆柱布料的体积感）+ 沿长度流动的柔光
                float sheen = 0.90f + 0.10f * Mathf.Sin(t * 3.2f - k * 6.5f);
                float lit = (0.99f + 0.09f * fold) * sheen;
                float dim = (0.74f + 0.07f * fold) * sheen;
                Color cTop = tint * lit, cBot = tint * dim;
                float tail = k > 0.9f ? Mathf.Lerp(1f, 0.86f, (k - 0.9f) / 0.1f) : 1f;
                cTop.a = tail; cBot.a = tail;
                cols[i * 2] = cTop; cols[i * 2 + 1] = cBot;
            }
            mesh.vertices = verts; mesh.colors = cols;
            mesh.RecalculateBounds();
        }
    }

    /// <summary>冲刺残影：把木偶的所有部件快照成一次性的单色剪影，淡出。</summary>
    public static class PlayerAfterImage
    {
        class Ghost : MonoBehaviour
        {
            public SpriteRenderer[] rs; public float life, t; public Color color;
            void Update()
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / life);
                var c = color; c.a *= (1f - k) * (1f - k);
                for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].color = c;
                if (k >= 1f) { gameObject.SetActive(false); pool.Push(this); }
            }
        }

        static readonly Stack<Ghost> pool = new Stack<Ghost>();
        static Material flatMat;

        public static void Emit(PlayerController p)
        {
            if (p.puppet == null || p.puppet.allRenderers == null) return;

            var src = p.puppet.allRenderers;
            Ghost g = null;
            while (pool.Count > 0) { g = pool.Pop(); if (g != null) break; }
            if (g == null || g.rs.Length != src.Length)
            {
                var go = new GameObject("ghost");
                g = go.AddComponent<Ghost>();
                g.rs = new SpriteRenderer[src.Length];
                if (flatMat == null)
                {
                    var sh = Shader.Find("JT/SpriteFlat");
                    flatMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
                }
                for (int i = 0; i < src.Length; i++)
                {
                    var c = new GameObject("g" + i);
                    c.transform.SetParent(go.transform, false);
                    var sr = c.AddComponent<SpriteRenderer>();
                    sr.sharedMaterial = flatMat;
                    sr.sortingLayerName = "Player";
                    g.rs[i] = sr;
                }
            }
            g.transform.position = p.transform.position;
            g.gameObject.SetActive(true);
            bool eye = EyeSystem.Open;
            g.color = eye ? new Color(1f, 0.41f, 0.23f, 0.42f) : new Color(0.56f, 0.77f, 1f, 0.38f);
            g.life = 0.20f; g.t = 0f;
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i]; var d = g.rs[i];
                if (s == null || !s.enabled || s.sprite == null) { d.enabled = false; continue; }
                d.enabled = true;
                d.sprite = s.sprite;
                // 用部件的世界基向量恢复有符号缩放；左冲时残影不会被翻回去。
                Vector3 right = s.transform.TransformVector(Vector3.right);
                Vector3 up = s.transform.TransformVector(Vector3.up);
                float angle = Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg;
                d.transform.SetPositionAndRotation(s.transform.position, Quaternion.Euler(0f, 0f, angle));
                float sign = Vector3.Cross(right, up).z < 0f ? -1f : 1f;
                d.transform.localScale = new Vector3(right.magnitude * sign, up.magnitude, 1f);
                d.flipX = s.flipX; d.flipY = s.flipY;
                d.sortingOrder = s.sortingOrder - 60;
                d.color = g.color;
            }
        }
    }
}
