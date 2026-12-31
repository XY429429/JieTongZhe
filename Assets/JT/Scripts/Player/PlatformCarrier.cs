using UnityEngine;

namespace JT
{

    /// <summary>挂在会移动的平台上，让角色能被带着走。移动脚本必须通过 MoveTo 改位置（并且执行顺序早于玩家）。</summary>
    public class PlatformCarrier : MonoBehaviour
    {
        Vector2 delta;
        int frame = -1;
        public Vector2 Delta => frame == Time.frameCount ? delta : Vector2.zero;
        public void MoveTo(Vector3 p)
        {
            Vector3 old = transform.position;
            transform.position = p;
            delta = new Vector2(p.x - old.x, p.y - old.y);
            frame = Time.frameCount;
        }
    }
}
