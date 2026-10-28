using UnityEngine;

/// <summary>
/// 精英专用的攻击状态：整段连招由 Enemy_EliteCombat 驱动，
/// 这里只负责「停下来、播动画、等连段打完再回战斗」。
/// </summary>
public class Enemy_EliteAttackState : Enemy_AttackState
{
    private readonly Enemy_EliteCombat eliteCombat;

    public Enemy_EliteAttackState(Enemy enemy, StateMachine stateMachine, string animBoolName, Enemy_EliteCombat eliteCombat)
        : base(enemy, stateMachine, animBoolName)
    {
        this.eliteCombat = eliteCombat;
    }

    public override void Enter()
    {
        base.Enter();

        // 出手时刹住横向速度，避免边砍边滑
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        eliteCombat.BeginPattern();
    }

    public override void Update()
    {
        // 不调用 base.Update()：默认实现收到动画末尾事件就回战斗状态，
        // 而精英要等整套连段（2 连 / 3 连 / 蓄力）打完。
        stateTimer -= Time.deltaTime;
        UpdateAnimationParameters();

        if (eliteCombat != null && eliteCombat.IsPatternRunning == false)
            stateMachine.ChangeState(enemy.battleState);
    }

    public override void Exit()
    {
        eliteCombat?.AbortPattern();

        anim.speed = 1f;
        base.Exit();
    }
}
