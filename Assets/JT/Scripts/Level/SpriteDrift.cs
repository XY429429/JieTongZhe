using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>简单的精灵漂浮（雾团、尘埃、纸屑）。</summary>
    public class SpriteDrift : MonoBehaviour
    {
        public Vector2 velocity = new Vector2(-0.3f, 0f);
        public float wrapWidth = 40f;
        public float bobAmp = 0.2f, bobSpeed = 0.4f;
        float seed; Vector3 origin;
        void Start() { seed = Random.value * 10f; origin = transform.localPosition; }
        void Update()
        {
            origin += (Vector3)(velocity * Time.deltaTime);
            if (wrapWidth > 0f)
            {
                if (origin.x < -wrapWidth * 0.5f) origin.x += wrapWidth;
                if (origin.x > wrapWidth * 0.5f) origin.x -= wrapWidth;
            }
            transform.localPosition = origin + new Vector3(0f, Mathf.Sin(Time.time * bobSpeed + seed) * bobAmp, 0f);
        }
    }
}
