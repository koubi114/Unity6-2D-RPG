using UnityEngine;

public class Enemy_BattleState : EnemyState
{
    private Transform player;
    private Transform lastTarget;
    private float lastTimeWasInBattle;
    private Enemy_EliteCombat eliteCombat;

    public Enemy_BattleState(Enemy enemy, StateMachine stateMachine, string animBoolName) : base(enemy, stateMachine, animBoolName)
    {
    }


    public override void Enter()
    {
        base.Enter();
        UpdateBattleTimer();

        eliteCombat = enemy.GetComponent<Enemy_EliteCombat>();

        if(player == null)
            player = enemy.GetPlayerReference();

        if (ShouldRetreat())
        {
            rb.linearVelocity =
                new Vector2((enemy.retreatVelocity.x * enemy.activeSlowMultiplier) * -DirectionToPlayer(), enemy.retreatVelocity.y);
            enemy.HandleFlip(DirectionToPlayer());
        }
    }

    public override void Update()
    {
        base.Update();

        // 拴绳：自己跑出活动范围，或玩家跑到范围外 → 放弃追击（切回巡逻，会自动走回出生点）
        if (enemy.IsBeyondLeash || (player != null && enemy.IsPlayerWithinLeash(player) == false))
        {
            stateMachine.ChangeState(enemy.moveState);
            return;
        }

        if (enemy.PlayerDetected())
        {
            UpdateTargetIfNeeded();
            UpdateBattleTimer();
        }

        if (BattleTimeIsOver())
            stateMachine.ChangeState(enemy.idleState);

        if (WithinAttackRange() && enemy.PlayerDetected())
        {
            // 精英在连段冷却里就贴着玩家慢慢挪，不出手（= 技能释放频率低）
            if (eliteCombat != null && eliteCombat.CanAttack == false)
                enemy.SetVelocity(enemy.GetBattleMoveSpeed() * .35f * DirectionToPlayer(), rb.linearVelocity.y);
            else
                stateMachine.ChangeState(enemy.attackState);
        }
        else
            enemy.SetVelocity(enemy.GetBattleMoveSpeed() * DirectionToPlayer(), rb.linearVelocity.y);
    }

    private void UpdateTargetIfNeeded()
    {
        if (enemy.PlayerDetected() == false)
            return;

        Transform newTarget = enemy.PlayerDetected().transform;

        if (newTarget != lastTarget)
        {
            lastTarget = newTarget;
            player = newTarget;
        }
    }

    private void UpdateBattleTimer() => lastTimeWasInBattle = Time.time;

    private bool BattleTimeIsOver() => Time.time > lastTimeWasInBattle + enemy.battleTimeDuration;

    private bool WithinAttackRange() => DistanceToPlayer() < enemy.attackDistance;
    private bool ShouldRetreat() => DistanceToPlayer() < enemy.minRetreatDistance;

    private float DistanceToPlayer()
    {
        if (player == null)
            return float.MaxValue;

        return Mathf.Abs(player.position.x - enemy.transform.position.x);
    }

    private int DirectionToPlayer()
    {
        if (player == null)
            return 0;

        return player.position.x > enemy.transform.position.x ? 1 : -1;
    }

}
