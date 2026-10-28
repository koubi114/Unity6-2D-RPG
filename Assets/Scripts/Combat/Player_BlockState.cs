using System.Collections;
using UnityEngine;

/// <summary>
/// 格挡姿态：借助动画控制器里已有的 counterAttack 状态（举剑架势），
/// 播放一小段后用 animator.speed = 0 定格，松开 X 再放开。
/// </summary>
public class Player_BlockState : PlayerState
{
    private readonly Entity_Guard guard;
    private Coroutine freezeCo;

    public Player_BlockState(Player player, StateMachine stateMachine, string animBoolName)
        : base(player, stateMachine, animBoolName)
    {
        guard = player.GetComponent<Entity_Guard>();
    }

    public override void Enter()
    {
        // animBoolName = "counterAttack"，直接复用控制器里已有的举剑状态
        base.Enter();

        player.SetVelocity(0, rb.linearVelocity.y);

        if (freezeCo != null)
            player.StopCoroutine(freezeCo);

        freezeCo = player.StartCoroutine(FreezeCo(guard != null ? guard.BlockPoseDelay : .12f));
    }

    public override void Update()
    {
        player.SetVelocity(0, rb.linearVelocity.y);
    }

    public override void Exit()
    {
        if (freezeCo != null)
        {
            player.StopCoroutine(freezeCo);
            freezeCo = null;
        }

        anim.speed = 1f;
        base.Exit();   // 复位 counterAttack 参数
    }

    private IEnumerator FreezeCo(float delay)
    {
        yield return new WaitForSeconds(delay);
        anim.speed = 0f;
        freezeCo = null;
    }
}
