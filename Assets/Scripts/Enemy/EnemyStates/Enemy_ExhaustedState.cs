using UnityEngine;

/// <summary>
/// 衰竭（破韧）状态：怪物在这段时间里无法行动，玩家可以尽情往银行里灌伤害。
/// 使用与硬直相同的 "stunned" 动画，但不施加击退，站位保持不动。
/// </summary>
public class Enemy_ExhaustedState : EnemyState
{
    public Enemy_ExhaustedState(Enemy enemy, StateMachine stateMachine, string animBoolName)
        : base(enemy, stateMachine, animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        enemy.EnableCounterWindow(false);
        stateTimer = enemy.exhaustionDuration;
        rb.linearVelocity = Vector2.zero;
    }

    public override void Update()
    {
        base.Update();

        if (stateTimer < 0)
            stateMachine.ChangeState(enemy.idleState);
    }
}
