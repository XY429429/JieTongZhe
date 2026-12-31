using UnityEngine;

namespace JT
{

    /// <summary>一帧内的输入快照。键鼠/手柄/机器人都往这里写，游戏逻辑只读它。</summary>
    public struct InputFrame
    {
        public float move;                        // -1..1（A/D、方向键、左摇杆）
        public bool jumpDown, jumpHeld, jumpUp;
        public bool slideDown, slideHeld;
        public bool dashDown;
        public bool attackDown, attackHeld;
        public bool eyeDown, eyeHeld, eyeUp;
        public bool pauseDown;
        public bool anyDown;
    }

    public interface IInputSource { void Poll(ref InputFrame f); }

    public static class JTInput
    {
        /// <summary>设置后覆盖硬件输入（自动试玩机器人用）。</summary>
        public static IInputSource Source;
        public static InputFrame F;
        static int lastFrame = -1;
        static bool ltAxisOk = true;
        static bool prevEyeHeld, prevJumpHeld;

        /// <summary>每帧由 InputDriver 以最高优先级调用一次。</summary>
        public static void Tick()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;

            var f = new InputFrame();
            if (Source != null)
            {
                Source.Poll(ref f);
                // 用上一帧的 held 推导 down/up，保证机器人也走同一套边沿逻辑
                f.jumpDown = f.jumpDown || (f.jumpHeld && !prevJumpHeld);
                f.jumpUp = f.jumpUp || (!f.jumpHeld && prevJumpHeld);
                f.eyeDown = f.eyeDown || (f.eyeHeld && !prevEyeHeld);
                f.eyeUp = f.eyeUp || (!f.eyeHeld && prevEyeHeld);
            }
            else
            {
                float h = Input.GetAxisRaw("Horizontal");
                f.move = Mathf.Abs(h) < 0.2f ? 0f : Mathf.Sign(h);

                bool jd = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.JoystickButton0);
                bool jh = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.JoystickButton0);
                bool ju = Input.GetKeyUp(KeyCode.Space) || Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.UpArrow) || Input.GetKeyUp(KeyCode.JoystickButton0);
                f.jumpDown = jd; f.jumpHeld = jh; f.jumpUp = ju;

                f.slideDown = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.JoystickButton1);
                f.slideHeld = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.JoystickButton1);

                f.dashDown = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.JoystickButton5);

                f.attackDown = Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.JoystickButton2);
                f.attackHeld = Input.GetKey(KeyCode.J) || Input.GetMouseButton(0) || Input.GetKey(KeyCode.JoystickButton2);

                bool lt = false;
                if (ltAxisOk)
                {
                    try { lt = Input.GetAxisRaw("JT_LT") > 0.4f; } catch { ltAxisOk = false; }
                }
                f.eyeHeld = Input.GetKey(KeyCode.K) || Input.GetMouseButton(1) || Input.GetKey(KeyCode.JoystickButton4) || lt;
                f.eyeDown = f.eyeHeld && !prevEyeHeld;
                f.eyeUp = !f.eyeHeld && prevEyeHeld;

                f.pauseDown = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.JoystickButton7);
                f.anyDown = Input.anyKeyDown;
            }
            prevEyeHeld = f.eyeHeld;
            prevJumpHeld = f.jumpHeld;
            F = f;
        }
    }
}
