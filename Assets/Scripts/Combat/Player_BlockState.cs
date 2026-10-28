using UnityEngine;

/// <summary>
/// 格挡姿态：复用动画控制器里已有的 counterAttack 状态（单帧举剑姿势），
/// 按下当帧就切过去，不做任何延迟/定格，保证格挡「瞬发」。
/// 格挡期间锁水平移动；松开 X 回到地面/下落状态。
/// </summary>
public class Player_BlockState : PlayerState
{
    public Player_BlockState(Player player, StateMachine stateMachine, string animBoolName)
        : base(player, stateMachine, animBoolName)
    {
    }

    public override void Enter()
    {
        // animBoolName = "counterAttack" → anim.SetBool 立刻切到举剑姿态
        base.Enter();

        player.SetVelocity(0, rb.linearVelocity.y);
    }

    public override void Update()
    {
        player.SetVelocity(0, rb.linearVelocity.y);
    }

    public override void Exit()
    {
        anim.speed = 1f;
        base.Exit();
    }
}
