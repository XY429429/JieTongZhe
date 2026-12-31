using UnityEngine;

namespace JT
{
    public enum Difficulty { Story = 0, Standard = 1, Asura = 2 }

    /// <summary>
    /// 所有玩法数值集中在这里（对应策划案“配置与迭代：所有数值都可热改”）。
    /// 资产位于 Resources/JTConfig，运行时可在 Inspector 里实时修改。
    /// </summary>
    [CreateAssetMenu(fileName = "JTConfig", menuName = "JT/Config")]
    public class JTConfig : ScriptableObject
    {
        [Header("跑酷 / 移动")]
        public float runSpeedStart = 8.8f;      // 跑酷段起始速度 m/s
        public float runSpeedMax = 10.6f;       // 随进度增长的上限
        public float runSpeedRamp = 0.0016f;    // 每米增长
        public float runInputRange = 0.14f;     // A/D 对跑酷速度的微调比例
        public float arenaMaxSpeed = 9.2f;      // Boss 战左右移动最大速度
        public float arenaAccel = 75f;
        public float arenaDecel = 95f;
        public float airControl = 0.9f;

        [Header("跳跃（可变高度/土狼/缓冲）")]
        public float jumpHeight = 2.7f;
        public float jumpTimeToApex = 0.37f;
        public float doubleJumpHeight = 2.2f;
        public float fallGravityMul = 1.6f;
        public float apexGravityMul = 0.55f;
        public float apexThreshold = 1.9f;
        public float terminalVelocity = 30f;
        public float jumpCutMul = 0.42f;
        public float minJumpTime = 0.07f;
        public float coyoteTime = 0.12f;
        public float jumpBuffer = 0.15f;

        [Header("滑铲")]
        public float slideDuration = 0.75f;
        public float slideSpeedMul = 1.18f;

        [Header("冲刺闪避")]
        public float dashDuration = 0.30f;
        public float dashDistance = 5.4f;
        public float dashCooldown = 1.0f;
        public float perfectWindow = 0.25f;

        [Header("攻击（三连斩 10/10/15）")]
        public int[] comboDamage = { 10, 10, 15 };
        public float[] comboWindup = { 0.05f, 0.05f, 0.08f };
        public float[] comboActive = { 0.09f, 0.09f, 0.12f };
        public float[] comboRecover = { 0.13f, 0.13f, 0.22f };
        public float comboChainWindow = 0.28f;
        public float attackBuffer = 0.16f;
        public float attackReachX = 1.9f;
        public float attackReachY = 1.7f;
        public float attackLunge = 2.2f;         // 出刀时的前冲速度

        [Header("慧眼")]
        public float eyeDrain = 5f;               // HP/秒
        public float eyeDrainBacklash = 10f;      // 连续超过阈值后
        public float eyeBacklashTime = 5f;
        public float eyeWarnLead = 1f;
        public float eyeDazzle = 2f;
        public float eyeOpenThreshold = 10f;      // 生命需大于该值才能开眼
        public float eyeTimeScale = 0.95f;
        public float eyeBlinkTime = 0.25f;
        public float eyeCameraZoom = 0.95f;       // 正交尺寸乘数（推近 5%）

        [Header("生命 / 洞察")]
        public float maxHp = 100f;
        public float respawnHp = 70f;
        public float healFirefly = 15f;
        public float healPhase = 15f;
        public int maxInsight = 3;
        public float insightBonus = 0.5f;
        public float hurtInvuln = 1.2f;
        public float fallDamage = 20f;

        [Header("障碍伤害")]
        public float crateDamage = 8f;
        public float signDamage = 6f;
        public float gearDamage = 15f;
        public float pendulumDamage = 15f;
        public float fogWallDamage = 10f;
        public float houndDamage = 15f;

        [Header("Boss")]
        public float bossHp = 600f;
        public float bossPhaseHp = 200f;
        public float[] bossDamage = { 20f, 24f, 28f };
        public float weakPointMul = 2f;
        public float deathPhaseRetain = 0.5f;     // Boss 战失败重开时阶段内伤害保留比例
        public float lastBreathDrain = 4f;        // 残喘：每秒侵蚀
        public float lastBreathThreshold = 0.10f;

        [Header("难度倍率")]
        public float storyEyeMul = 0.7f, asuraEyeMul = 1.3f;
        public float storyBossMul = 0.7f, asuraBossMul = 1.2f;
        public float storyPerfectWindow = 0.35f;
        public float asuraBacklashTime = 4f;

        // ───────── 派生值 ─────────
        public float Gravity => 2f * jumpHeight / (jumpTimeToApex * jumpTimeToApex);
        public float JumpVelocity => 2f * jumpHeight / jumpTimeToApex;
        public float DoubleJumpVelocity => Mathf.Sqrt(2f * Gravity * doubleJumpHeight);
        public float DashSpeed => dashDistance / dashDuration;

        public float EyeMul(Difficulty d) => d == Difficulty.Story ? storyEyeMul : d == Difficulty.Asura ? asuraEyeMul : 1f;
        public float BossMul(Difficulty d) => d == Difficulty.Story ? storyBossMul : d == Difficulty.Asura ? asuraBossMul : 1f;
        public float PerfectWindow(Difficulty d) => d == Difficulty.Story ? storyPerfectWindow : perfectWindow;
        public float BacklashTime(Difficulty d) => d == Difficulty.Asura ? asuraBacklashTime : eyeBacklashTime;

        static JTConfig _i;
        public static JTConfig I
        {
            get
            {
                if (_i == null)
                {
                    _i = Resources.Load<JTConfig>("JTConfig");
                    if (_i == null) _i = CreateInstance<JTConfig>();
                }
                return _i;
            }
        }
    }
}
