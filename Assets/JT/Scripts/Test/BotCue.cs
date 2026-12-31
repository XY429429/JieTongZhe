using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JT
{
    /// <summary>关卡构建器放在关卡里的“标准解法”提示点：机器人按它试玩，用来回归验证关卡可通关。</summary>
    public class BotCue : MonoBehaviour
    {
        public string action = "jump";   // jump / jump2 / slide / dash / attack / eye / move
        public float hold = 0.35f;
        public float value;              // move 的方向
    }
}
