using UnityEngine;

namespace JT
{
    /// <summary>第三幕·无相之庭：竞技场模式（左右自由移动），Boss 战；失败从当前阶段重开（阶段内伤害保留 50%）。</summary>
    public class BossLevel : LevelManager
    {
        public BossController boss;
        // 仅在本幕内复用，切场景时随关卡一起释放。
        internal readonly System.Collections.Generic.Stack<BossBullet> masks = new System.Collections.Generic.Stack<BossBullet>();
        internal readonly System.Collections.Generic.Stack<BossBullet> orbs = new System.Collections.Generic.Stack<BossBullet>();
        protected override bool RunnerHud => false;
        protected override void UpdateMusic() { }

        protected override void OnActStart()
        {
            player.mode = MoveMode.Arena;
            player.canDoubleJump = player.canDash = player.canAirDash = true;
            player.SetFacing(1);
            if (cam != null) { cam.clampX = false; cam.SetMode(CameraRig.RigMode.Arena); }
            boss.player = player;
            boss.OnDefeated = () => CompleteAct();
            if (AudioManager.I != null)
            {
                AudioManager.I.SetLayer("mus_boss_rhythm", 0.8f, 1f);
                AudioManager.I.SetLayer("mus_boss_melody", 0f, 0.1f);
                AudioManager.I.SetLayer("mus_boss_chant", 0f, 0.1f);
            }
            Invoke(nameof(StartBoss), 2.0f);
        }

        void StartBoss() { boss.Begin(); }

        protected override void Update()
        {
            cinematic = boss != null && boss.Dying;   // 解体演出期间不允许暂停
            base.Update();
        }

        public override void RespawnAt(Checkpoint cp)
        {
            boss.ResetForRetry();
            player.RespawnAt(startPoint != null ? (Vector2)startPoint.position : new Vector2(-9f, 0.05f), JTConfig.I.respawnHp, 2f);
            player.mode = MoveMode.Arena;
            CameraRig.Snap();
            TimeFX.ResetAll();
            InkEyeState.Dawn = boss.Phase == 2 ? 0.55f : 0f;
        }

        public override void CompleteAct()
        {
            GameSession.finalHp = player.Hp;
            GameSession.storyId = "ending"; GameSession.storyNext = "Title";
            nextScene = "Story";
            base.CompleteAct();
        }
    }
}
