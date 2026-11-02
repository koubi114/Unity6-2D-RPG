using UnityEngine;

public class Enemy_GroundedState : EnemyState
{
    public Enemy_GroundedState(Enemy enemy, StateMachine stateMachine, string animBoolName) : base(enemy, stateMachine, animBoolName)
    {
    }

    public override void Update()
    {
        base.Update();

        if (enemy.PlayerDetected() == false)
            return;

        // 拴绳：玩家站在活动范围之外就不主动开战（Boss 除外）
        Transform target = enemy.PlayerDetected().transform;
        if (enemy.IsPlayerWithinLeash(target))
            stateMachine.ChangeState(enemy.battleState);
    }

}
