using UnityEngine;

namespace JT
{

    /// <summary>
    /// 运动学角色控制器：关卡里的实体全是轴对齐盒子，所以直接用 AABB 扫掠求解，
    /// 不依赖 Unity 刚体物理，手感确定、不抖、不穿墙。
    /// 约定：transform.position = 脚底中心。
    /// </summary>
    public class PlayerMotor : MonoBehaviour
    {
        public BoxCollider2D box;
        public Vector2 standSize = new Vector2(0.56f, 1.55f);
        public Vector2 slideSize = new Vector2(0.56f, 0.80f);
        public Vector2 velocity;
        public bool grounded;
        public Collider2D groundCol;
        public bool hitCeiling, hitWall;
        public float stepHeight = 0.42f;
        public bool crouched { get; private set; }

        readonly Collider2D[] buf = new Collider2D[64];
        const float Eps = 0.002f;

        void Awake()
        {
            JTLayers.Init();
            if (box == null) box = GetComponent<BoxCollider2D>();
            SetCrouch(false);
        }

        public Bounds GetBounds()
        {
            Vector3 p = transform.position;
            return new Bounds(new Vector3(p.x + box.offset.x, p.y + box.offset.y, 0f), new Vector3(box.size.x, box.size.y, 1f));
        }

        public void SetCrouch(bool c)
        {
            crouched = c;
            var s = c ? slideSize : standSize;
            box.size = s;
            box.offset = new Vector2(0f, s.y * 0.5f);
        }

        /// <summary>站起来的空间是否足够（头顶没有实心障碍）。</summary>
        public bool CanStand()
        {
            Vector3 p = transform.position;
            Vector2 c = new Vector2(p.x, p.y + standSize.y * 0.5f + 0.02f);
            Vector2 s = new Vector2(standSize.x - 0.04f, standSize.y - 0.04f);
            int n = Physics2D.OverlapBoxNonAlloc(c, s, 0f, buf, JTLayers.SolidMask);
            for (int i = 0; i < n; i++) if (!buf[i].isTrigger) return false;
            return true;
        }

        public void Teleport(Vector2 pos)
        {
            transform.position = new Vector3(pos.x, pos.y, 0f);
            velocity = Vector2.zero;
        }

        /// <summary>按位移移动并求解碰撞。</summary>
        public void Move(Vector2 delta, bool ignoreOneWay = false)
        {
            hitCeiling = false; hitWall = false;
            if (Mathf.Abs(delta.x) > 1e-6f) MoveX(delta.x, 0);
            if (Mathf.Abs(delta.y) > 1e-6f) MoveY(delta.y, ignoreOneWay);
            UpdateGrounded();
        }

        void MoveX(float dx, int depth)
        {
            Bounds b = GetBounds();
            Vector2 rc = new Vector2(b.center.x + dx * 0.5f, b.center.y);
            Vector2 rs = new Vector2(b.size.x + Mathf.Abs(dx) + 0.02f, Mathf.Max(0.05f, b.size.y - 0.01f));
            int n = Physics2D.OverlapBoxNonAlloc(rc, rs, 0f, buf, JTLayers.SolidMask);
            float allowed = dx;
            Collider2D blocker = null;
            for (int i = 0; i < n; i++)
            {
                var c = buf[i];
                if (c.isTrigger || !c.enabled) continue;
                Bounds cb = c.bounds;
                if (cb.max.y <= b.min.y + Eps || cb.min.y >= b.max.y - Eps) continue;
                if (dx > 0f && cb.min.x >= b.max.x - Eps)
                {
                    float d = cb.min.x - b.max.x;
                    if (d < allowed) { allowed = d; blocker = c; }
                }
                else if (dx < 0f && cb.max.x <= b.min.x + Eps)
                {
                    float d = cb.max.x - b.min.x;
                    if (d > allowed) { allowed = d; blocker = c; }
                }
            }
            if (dx > 0f) allowed = Mathf.Max(0f, allowed); else allowed = Mathf.Min(0f, allowed);
            transform.position += new Vector3(allowed, 0f, 0f);

            if (blocker != null && Mathf.Abs(allowed - dx) > 1e-5f)
            {
                float h = blocker.bounds.max.y - b.min.y;
                if (grounded && depth == 0 && h > Eps && h <= stepHeight && HeadroomAfterStep(h))
                {
                    transform.position += new Vector3(0f, h + 0.003f, 0f);
                    MoveX(dx - allowed, 1);
                    return;
                }
                hitWall = true;
                velocity.x = 0f;
            }
        }

        bool HeadroomAfterStep(float h)
        {
            Bounds b = GetBounds();
            Vector2 c = new Vector2(b.center.x + 0.05f, b.center.y + h + 0.01f);
            Vector2 s = new Vector2(b.size.x, b.size.y - 0.02f);
            int n = Physics2D.OverlapBoxNonAlloc(c, s, 0f, buf, JTLayers.SolidMask);
            for (int i = 0; i < n; i++) if (!buf[i].isTrigger) return false;
            return true;
        }

        void MoveY(float dy, bool ignoreOneWay)
        {
            Bounds b = GetBounds();
            Vector2 rc = new Vector2(b.center.x, b.center.y + dy * 0.5f);
            Vector2 rs = new Vector2(Mathf.Max(0.05f, b.size.x - 0.01f), b.size.y + Mathf.Abs(dy) + 0.02f);
            int n = Physics2D.OverlapBoxNonAlloc(rc, rs, 0f, buf, JTLayers.SolidMask | JTLayers.OneWayMask);
            float allowed = dy;
            bool blocked = false;
            for (int i = 0; i < n; i++)
            {
                var c = buf[i];
                if (c.isTrigger || !c.enabled) continue;
                Bounds cb = c.bounds;
                if (cb.max.x <= b.min.x + Eps || cb.min.x >= b.max.x - Eps) continue;
                bool oneWay = c.gameObject.layer == JTLayers.OneWay;
                if (dy > 0f)
                {
                    if (oneWay) continue;
                    if (cb.min.y >= b.max.y - Eps)
                    {
                        float d = cb.min.y - b.max.y;
                        if (d < allowed) { allowed = d; blocked = true; }
                    }
                }
                else
                {
                    if (oneWay && ignoreOneWay) continue;
                    if (cb.max.y <= b.min.y + Eps + (oneWay ? 0.06f : 0f))
                    {
                        float d = cb.max.y - b.min.y;
                        if (d > allowed) { allowed = d; blocked = true; }
                    }
                }
            }
            if (dy > 0f) allowed = Mathf.Max(0f, allowed); else allowed = Mathf.Min(0f, allowed);
            transform.position += new Vector3(0f, allowed, 0f);
            if (blocked && Mathf.Abs(allowed - dy) > 1e-5f)
            {
                if (dy > 0f) hitCeiling = true;
                velocity.y = 0f;
            }
        }

        void UpdateGrounded()
        {
            Bounds b = GetBounds();
            Vector2 pc = new Vector2(b.center.x, b.min.y - 0.02f);
            Vector2 ps = new Vector2(Mathf.Max(0.05f, b.size.x - 0.04f), 0.05f);
            int n = Physics2D.OverlapBoxNonAlloc(pc, ps, 0f, buf, JTLayers.SolidMask | JTLayers.OneWayMask);
            Collider2D best = null; float bestTop = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var c = buf[i];
                if (c.isTrigger || !c.enabled) continue;
                Bounds cb = c.bounds;
                bool oneWay = c.gameObject.layer == JTLayers.OneWay;
                float top = cb.max.y;
                if (top > b.min.y + (oneWay ? 0.06f : 0.04f)) continue;
                if (top < b.min.y - 0.06f) continue;
                if (cb.max.x <= b.min.x + 0.02f || cb.min.x >= b.max.x - 0.02f) continue;
                if (top > bestTop) { bestTop = top; best = c; }
            }
            bool was = grounded;
            grounded = best != null && velocity.y <= 0.01f;
            groundCol = grounded ? best : null;
        }
    }
}
