using UnityEngine;

public class Player_FallState : Player_AiredState
{
    private const float GroundProbeDistance = 60f;
    private const float VoidDeathDelay = 2f;

    private float voidTimer;

    public Player_FallState(Player player, StateMachine stateMachine, string animBoolName) : base(player, stateMachine, animBoolName)
    {
    }

    public override void Enter()
    {
        base.Enter();
        voidTimer = 0f;
    }

    public override void Update()
    {
        base.Update();

        if (player.groundDetected)
        {
            stateMachine.ChangeState(player.idleState);
            return;
        }

        if (player.wallDetected)
        {
            stateMachine.ChangeState(player.wallSlideState);
            return;
        }

        HandleVoidFall();
    }

    /// <summary>下方完全没有地面（掉出关卡）时，2 秒后判死，避免卡在无底洞里。</summary>
    private void HandleVoidFall()
    {
        bool groundBelow = Physics2D.Raycast(player.transform.position, Vector2.down,
            GroundProbeDistance, player.whatIsGround);

        if (groundBelow)
        {
            voidTimer = 0f;
            return;
        }

        voidTimer += Time.deltaTime;

        if (voidTimer >= VoidDeathDelay)
        {
            voidTimer = 0f;
            player.KillByFall();
        }
    }
}
