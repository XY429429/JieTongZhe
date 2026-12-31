using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    // ═════════════════════════════════════════════════════════════
    //  环境表现
    // ═════════════════════════════════════════════════════════════
    /// <summary>视差层：按相机位移的比例移动，可无缝平铺。factor=0 贴着相机，1 跟世界同速。</summary>
    [DefaultExecutionOrder(250)]
    public class ParallaxLayer : MonoBehaviour
    {
        public float factorX = 0.5f;          // 0 = 钉在屏幕上, 1 = 与世界同速
        public float factorY = 0.2f;
        public float tileWidth;               // >0 时横向无限平铺
        public float baseY;
        public float autoDrift;               // 额外的自动漂移（雾）
        Camera cam;
        float startX;
        float camStartX, camStartY;
        bool init;
        float drift;

        void Start() { cam = Camera.main; }

        void LateUpdate()
        {
            if (cam == null) { cam = Camera.main; if (cam == null) return; }
            Vector3 cp = cam.transform.position;
            if (!init) { startX = transform.position.x; camStartX = cp.x; camStartY = cp.y; init = true; baseY = transform.position.y; }
            drift += autoDrift * Time.deltaTime;
            float x = startX + (cp.x - camStartX) * (1f - factorX) + drift;
            float y = baseY + (cp.y - camStartY) * (1f - factorY);
            if (tileWidth > 0.01f)
            {
                // 把层的位置折回相机附近，形成无限卷轴
                float rel = x - cp.x;
                rel = Mathf.Repeat(rel + tileWidth * 0.5f, tileWidth) - tileWidth * 0.5f;
                x = cp.x + rel;
            }
            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
