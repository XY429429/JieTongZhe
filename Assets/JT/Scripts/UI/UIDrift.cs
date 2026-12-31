using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JT
{

    public class UIDrift : MonoBehaviour
    {
        public float speed = 10f;
        void Update()
        {
            var rt = (RectTransform)transform;
            var p = rt.anchoredPosition; p.x += speed * Time.unscaledDeltaTime;
            if (p.x > 1300) p.x = -1300;
            rt.anchoredPosition = p;
        }
    }
}
