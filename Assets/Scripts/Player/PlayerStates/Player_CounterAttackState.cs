/// <summary>
/// 反击状态。原本是课程里「弹反」使用的状态，现在改为：
/// 完美格挡成功后自动进入，直接播放 counterAttack_performed 反击动画。
/// 不再由单独的弹反按键触发；格挡键还按着的话，动作结束会回到格挡姿势。
/// </summary>
public class Player_CounterAttackState : PlayerState
{
    private Player_Combat combat;
    private bool counteredSombody;

    public Player_CounterAttackState(Player player, StateMachine stateMachine, string animBoolName) : base(player, stateMachine, animBoolName)
    {
        combat = player.GetComponent<Player_Combat>();
    }

    public override void Enter()
    {
        base.Enter();

        stateTimer = combat.GetCounterRecoveryDuration();

        // 完美格挡触发的反击一定播放 performed 版本
        counteredSombody = player.ConsumeRiposteRequest();

        anim.SetBool("counterAttackPerformed", counteredSombody);
    }

    public override void Update()
    {
        base.Update();
        player.SetVelocity(0, rb.linearVelocity.y);

        bool finished = triggerCalled || (stateTimer < 0 && counteredSombody == false);

        if (!finished)
            return;

        if (player.BlockHeld)
            stateMachine.ChangeState(player.blockState);
        else
            stateMachine.ChangeState(player.idleState);
    }

    public override void Exit()
    {
        // 必须复位，否则下一次进入格挡姿势会直接跳到 performed 动画
        anim.SetBool("counterAttackPerformed", false);
        base.Exit();
    }
}
