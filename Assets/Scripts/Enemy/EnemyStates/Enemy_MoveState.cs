using UnityEngine;

public class Enemy_MoveState : Enemy_GroundedState
{
    public Enemy_MoveState(Enemy enemy, StateMachine stateMachine, string animBoolName) : base(enemy, stateMachine, animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();

        if (enemy.groundDetected == false || enemy.wallDetected)
            enemy.Flip();
    }


    public override void Update()
    {
        base.Update();

        // base 可能已经把状态切到战斗
        if (stateMachine.currentState != this)
            return;

        // 拴绳：跑出活动范围就往出生点走，走到附近再停下
        if (enemy.IsBeyondLeash)
        {
            int dirToHome = enemy.DirectionToSpawn;

            if (dirToHome != 0 && dirToHome != enemy.facingDir)
                enemy.Flip();

            enemy.SetVelocity(enemy.GetMoveSpeed() * dirToHome, rb.linearVelocity.y);

            if (enemy.DistanceFromSpawn <= enemy.leashReturnStopDistance)
                stateMachine.ChangeState(enemy.idleState);

            return;
        }

        // 快到边界又朝外走 → 提前掉头，避免自己慢慢溜出去
        if (enemy.DistanceFromSpawn > enemy.leashRadius * .85f)
        {
            int dirToHome = enemy.DirectionToSpawn;
            if (dirToHome != 0 && dirToHome != enemy.facingDir)
                enemy.Flip();
        }

        enemy.SetVelocity(enemy.GetMoveSpeed() * enemy.facingDir, rb.linearVelocity.y);

        if (enemy.groundDetected == false || enemy.wallDetected)
            stateMachine.ChangeState(enemy.idleState);
    }
}
