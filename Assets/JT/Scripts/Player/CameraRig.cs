using UnityEngine;

namespace JT
{
    /// <summary>
    /// 正交相机：跑酷段“领先一步”（速度越快镜头越靠前，最多 3m）、纵向阻尼且跳跃只跟 60%；
    /// Boss 战 1.5 秒拉远到正交尺寸 9 并把构图中心上移；慧眼开启时推近 5%；
    /// 创伤式震屏 + 冲击缩放 + 方向踢动，震屏可在设置中关闭。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CameraRig : MonoBehaviour
    {
        public enum RigMode { Runner, Arena, Fixed }

        public static CameraRig Current;

        public Camera cam;
        public PlayerController player;
        public RigMode mode = RigMode.Runner;

        [Header("跑酷")]
        public float runnerSize = 6f;
        public float anchorX = 0.30f;            // 角色在屏幕横向的位置（0 左 1 右）
        public float anchorY = 0.30f;            // 地面线在屏幕纵向的位置（0 下 1 上）
        public float maxLookahead = 3f;
        public float jumpFollow = 0.6f;

        [Header("Boss 竞技场")]
        public float arenaSize = 9f;
        public Vector2 arenaCenter = new Vector2(0f, 5.4f);
        public float arenaFollow = 0.12f;

        [Header("边界（可选）")]
        public bool clampX;
        public float minX, maxX;

        float curSize, sizeVel;
        Vector2 pos, posVelDamp;
        float lookahead, lookVel;
        float refY, yVel;
        float trauma, punch, punchVel;
        Vector2 kick;
        Vector2 extraOffset;
        float fixedSize = 6f;
        Vector2 fixedPos;
        bool snapNext = true;
        float timeSeed;

        void Awake()
        {
            Current = this;
            if (cam == null) cam = GetComponent<Camera>();
            curSize = runnerSize;
            timeSeed = Random.value * 100f;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        // ───── 静态便捷接口 ─────
        public static void Shake(float amount)
        {
            if (Current == null || !JTSettings.shake) return;
            Current.trauma = Mathf.Clamp01(Mathf.Max(Current.trauma + amount * 0.6f, amount));
        }
        public static void Punch(float zoom) { if (Current != null) Current.punch = Mathf.Max(Current.punch, zoom); }
        public static void Kick(Vector2 v) { if (Current != null && JTSettings.shake) Current.kick += v; }
        public static void Snap() { if (Current != null) Current.snapNext = true; }
        public static void SetOffset(Vector2 o) { if (Current != null) Current.extraOffset = o; }

        public void SetMode(RigMode m, float? size = null)
        {
            mode = m;
            if (size.HasValue) { if (m == RigMode.Arena) arenaSize = size.Value; else if (m == RigMode.Runner) runnerSize = size.Value; }
        }

        public void SetFixed(Vector2 p, float size) { mode = RigMode.Fixed; fixedPos = p; fixedSize = size; }

        float TargetSize()
        {
            switch (mode)
            {
                case RigMode.Arena: return arenaSize;
                case RigMode.Fixed: return fixedSize;
                default: return runnerSize;
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            var cfg = JTConfig.I;

            // ── 尺寸 ──
            float eyeZoom = Mathf.Lerp(1f, cfg.eyeCameraZoom, EyeSystem.Level);
            float targetSize = TargetSize() * eyeZoom * (1f - punch);
            if (snapNext) curSize = targetSize;
            else curSize = Mathf.SmoothDamp(curSize, targetSize, ref sizeVel, mode == RigMode.Arena ? 0.55f : 0.25f, Mathf.Infinity, dt);
            cam.orthographicSize = curSize;
            punch = Mathf.SmoothDamp(punch, 0f, ref punchVel, 0.12f, Mathf.Infinity, dt);

            float aspect = cam.aspect;
            float halfW = curSize * aspect;

            // ── 目标位置 ──
            Vector2 target;
            if (mode == RigMode.Fixed) target = fixedPos;
            else if (player == null) target = pos;
            else if (mode == RigMode.Arena)
            {
                target = arenaCenter;
                if (JTSettings.dynamicCamera)
                {
                    target.x += (player.transform.position.x - arenaCenter.x) * arenaFollow;
                    target.y += Mathf.Clamp(player.transform.position.y - 0.8f, 0f, 4f) * 0.08f;
                }
            }
            else
            {
                Vector3 pp = player.transform.position;
                // 前瞻
                float vx = player.VelX;
                float lookTarget = Mathf.Clamp(vx / Mathf.Max(0.01f, cfg.runSpeedMax), 0f, 1f) * maxLookahead;
                if (player.state == LocoState.Dash) lookTarget += 1.2f;
                lookahead = Mathf.SmoothDamp(lookahead, lookTarget, ref lookVel, 0.45f, Mathf.Infinity, dt);

                // 纵向：落地时跟随脚底；在空中只跟 60%
                if (player.Grounded || snapNext) refY = Mathf.SmoothDamp(refY, pp.y, ref yVel, snapNext ? 0f : 0.28f, Mathf.Infinity, dt);
                float followY = Mathf.Lerp(refY, pp.y, jumpFollow);
                if (player.Grounded) followY = refY;
                float slideDip = player.state == LocoState.Slide ? -0.35f : 0f;

                float camX = pp.x + (0.5f - anchorX) * 2f * halfW + lookahead;
                float camY = followY + (0.5f - anchorY) * 2f * curSize + slideDip;
                target = new Vector2(camX, camY);
            }

            if (clampX && mode != RigMode.Fixed) target.x = Mathf.Clamp(target.x, minX + halfW, Mathf.Max(minX + halfW, maxX - halfW));

            if (snapNext) { pos = target; posVelDamp = Vector2.zero; }
            else
            {
                float tx = mode == RigMode.Arena || mode == RigMode.Fixed ? 0.5f : 0.07f;
                pos.x = Mathf.SmoothDamp(pos.x, target.x, ref posVelDamp.x, tx, Mathf.Infinity, dt);
                pos.y = Mathf.SmoothDamp(pos.y, target.y, ref posVelDamp.y, mode == RigMode.Runner ? 0.18f : 0.5f, Mathf.Infinity, dt);
            }
            snapNext = false;

            // ── 震屏 / 踢动 ──
            trauma = Mathf.Max(0f, trauma - 1.7f * dt);
            kick = Vector2.Lerp(kick, Vector2.zero, 1f - Mathf.Exp(-11f * dt));
            float t = Time.unscaledTime * 38f + timeSeed;
            float sh = trauma * trauma;
            float scale = curSize / 6f;
            Vector2 shake = new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * sh * 0.9f * scale;
            float rot = (Mathf.PerlinNoise(t * 0.7f, 5.1f) - 0.5f) * 2f * sh * 1.6f;

            Vector2 final = pos + shake + kick + extraOffset;
            transform.position = new Vector3(final.x, final.y, -10f);
            transform.rotation = Quaternion.Euler(0f, 0f, rot);
        }

        public Rect VisibleRect()
        {
            float h = cam.orthographicSize * 2f; float w = h * cam.aspect;
            Vector3 p = transform.position;
            return new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h);
        }
    }
}
