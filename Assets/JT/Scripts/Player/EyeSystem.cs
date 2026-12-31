using System;
using System.Collections.Generic;
using UnityEngine;

namespace JT
{

    /// <summary>
    /// 慧眼：按住开启，直接燃烧生命（5/秒，连续超过阈值翻倍），松开后目眩冷却。
    /// 它是整个游戏的“代价”开关：隐藏路径、雾墙、Boss 命门都只对开眼的玩家存在。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class EyeSystem : MonoBehaviour
    {
        public enum EyeState { Closed, Open, Dazzle }

        public static EyeSystem Current;
        public static readonly List<IEyeListener> Listeners = new List<IEyeListener>();

        public EyeState state { get; private set; } = EyeState.Closed;
        public float Amount { get; private set; }          // 0..1，平滑的“真界程度”
        public bool IsOpen => state == EyeState.Open;
        public bool IsBacklash { get; private set; }
        public float OpenTime { get; private set; }
        public float DazzleLeft { get; private set; }
        public bool WarnShown { get; private set; }
        public bool inputEnabled = true;
        public PlayerController player;

        public event Action Opened, Closed, Warning, BacklashStarted, DazzleEnded, OpenDenied;

        public float AmountNow => Amount;
        public static float Level => Current != null ? Current.Amount : 0f;
        public static bool Open => Current != null && Current.IsOpen;

        // 统计：本次开眼总时长（结算/测试用）
        public float totalOpenSeconds;
        public int openCount;

        void OnEnable() { Current = this; }
        void OnDisable() { if (Current == this) Current = null; Sfx.SetLoop("eye_backlash_loop", 0f, 0.05f); }

        public bool CanOpen()
        {
            if (!inputEnabled || player == null || player.Dead) return false;
            if (state != EyeState.Closed) return false;
            return player.Hp > JTConfig.I.eyeOpenThreshold;
        }

        void Update()
        {
            var cfg = JTConfig.I;
            float dt = Time.deltaTime;
            var inp = JTInput.F;

            if (player != null && player.Dead && state == EyeState.Open) Close(false);

            switch (state)
            {
                case EyeState.Closed:
                    if (inp.eyeDown && inputEnabled)
                    {
                        if (CanOpen()) DoOpen();
                        else if (player != null && !player.Dead) { OpenDenied?.Invoke(); Sfx.Play("ui_back", 0.4f, 1.25f); }
                    }
                    break;

                case EyeState.Open:
                    if (!inp.eyeHeld || !inputEnabled)
                    {
                        Close(true);
                        break;
                    }
                    OpenTime += dt;
                    totalOpenSeconds += dt;
                    float back = cfg.BacklashTime(GameSession.difficulty);
                    if (!WarnShown && OpenTime >= back - cfg.eyeWarnLead)
                    {
                        WarnShown = true;
                        Warning?.Invoke();
                        Sfx.Play("eye_warn", 0.8f);
                    }
                    if (!IsBacklash && OpenTime >= back)
                    {
                        IsBacklash = true;
                        BacklashStarted?.Invoke();
                    }
                    float rate = (IsBacklash ? cfg.eyeDrainBacklash : cfg.eyeDrain) * cfg.EyeMul(GameSession.difficulty);
                    if (player != null) player.DrainHp(rate * dt);
                    break;

                case EyeState.Dazzle:
                    DazzleLeft -= dt;
                    if (DazzleLeft <= 0f)
                    {
                        DazzleLeft = 0f;
                        state = EyeState.Closed;
                        DazzleEnded?.Invoke();
                        Sfx.Play("eye_ready", 0.6f);
                    }
                    break;
            }

            // 反噬时的低频嗡鸣循环
            Sfx.SetLoop("eye_backlash_loop", state == EyeState.Open && IsBacklash ? 0.7f : 0f, 0.12f);

            // 眨眼过渡（用真实时间，顿帧时不卡）
            float target = state == EyeState.Open ? 1f : 0f;
            float speed = 1f / Mathf.Max(0.05f, cfg.eyeBlinkTime);
            Amount = Mathf.MoveTowards(Amount, target, speed * Time.unscaledDeltaTime);
            TimeFX.EyeScale = Mathf.Lerp(1f, cfg.eyeTimeScale, Amount);

            for (int i = Listeners.Count - 1; i >= 0; i--)
            {
                var l = Listeners[i];
                if (l == null) { Listeners.RemoveAt(i); continue; }
                l.OnEyeAmount(Amount, IsOpen);
            }
        }

        void DoOpen()
        {
            state = EyeState.Open;
            OpenTime = 0f;
            IsBacklash = false;
            WarnShown = false;
            openCount++;
            Sfx.Play("eye_open", 0.8f);
            Opened?.Invoke();
        }

        public void Close(bool withDazzle)
        {
            if (state != EyeState.Open) return;
            state = withDazzle ? EyeState.Dazzle : EyeState.Closed;
            DazzleLeft = withDazzle ? JTConfig.I.eyeDazzle : 0f;
            IsBacklash = false;
            OpenTime = 0f;
            WarnShown = false;
            Sfx.Play("eye_close", 0.65f);
            Closed?.Invoke();
        }

        /// <summary>过场/重生时重置。</summary>
        public void ResetState()
        {
            state = EyeState.Closed; Amount = 0f; OpenTime = 0f; DazzleLeft = 0f; IsBacklash = false; WarnShown = false;
            TimeFX.EyeScale = 1f;
            Sfx.SetLoop("eye_backlash_loop", 0f, 0.05f);
        }

        public static void Register(IEyeListener l) { if (!Listeners.Contains(l)) Listeners.Add(l); }
        public static void Unregister(IEyeListener l) { Listeners.Remove(l); }
    }
}
