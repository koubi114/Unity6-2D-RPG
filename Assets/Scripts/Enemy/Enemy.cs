using System.Collections;
using UnityEngine;

public class Enemy : Entity
{
    [Header("Quest Info")]
    public string questTargetId;

    [Header("Experience")]
    [Tooltip("死亡时给玩家的经验值")]
    public int experienceReward = 10;


    public Entity_Stats stats { get; private set; }
    public Enemy_Health health { get; private set; }
    public Enemy_IdleState idleState;
    public Enemy_MoveState moveState;
    public Enemy_AttackState attackState;
    public Enemy_BattleState battleState;
    public Enemy_DeadState deadState;
    public Enemy_StunnedState stunnedState;
    public Enemy_ExhaustedState exhaustedState;

    [Header("Exhaustion (poise break)")]
    public float exhaustionDuration { get; private set; } = 3f;

    [Header("Battle details")]
    public float battleMoveSpeed = 3;
    public float attackDistance = 2;
    public float battleTimeDuration = 5;
    public float minRetreatDistance = 1;
    public Vector2 retreatVelocity;

    [Header("Stunned state details")]
    public float stunnedDuration = 1;
    public Vector2 stunnedVelocity = new Vector2(7, 7);
    [SerializeField] protected bool canBeStunned;

    [Header("Movement details")]
    public float idleTime = 2;
    public float moveSpeed = 1.4f;
    [Range(0,2)]
    public float moveAnimSpeedMultiplier = 1;

    [Header("Player detection")]
    [SerializeField] private LayerMask whatIsPlayer;
    [SerializeField] private Transform playerCheck;
    [SerializeField] private float playerCheckDistance = 10;
    public Transform player { get; private set; }
    public float activeSlowMultiplier { get; private set; } = 1;

    [Header("Leash（拴绳）")]
    [Tooltip("离出生点的最大活动距离（米）。超出后会放弃追击并走回去。")]
    public float leashRadius = 10f;
    [Tooltip("勾上则完全不受拴绳限制（Boss 用；Bone Sovereign 会自动识别）")]
    public bool ignoreLeash;
    [Tooltip("超出拴绳后往回走的到达判定")]
    public float leashReturnStopDistance = .6f;

    /// <summary>出生点（Start 时记录），拴绳以它为圆心。</summary>
    public Vector3 spawnPoint { get; private set; }
    public bool hasSpawnPoint { get; private set; }

    public float DistanceFromSpawn =>
        hasSpawnPoint ? Mathf.Abs(transform.position.x - spawnPoint.x) : 0f;

    /// <summary>是否已经跑出自己的活动范围。</summary>
    public bool IsBeyondLeash => ignoreLeash == false && hasSpawnPoint && DistanceFromSpawn > leashRadius;

    /// <summary>玩家是否在拴绳范围内 —— 不在就不主动开战。</summary>
    public bool IsPlayerWithinLeash(Transform target)
    {
        if (ignoreLeash || hasSpawnPoint == false || target == null)
            return true;

        return Mathf.Abs(target.position.x - spawnPoint.x) <= leashRadius;
    }

    /// <summary>指向出生点的方向（-1 / 0 / 1）。</summary>
    public int DirectionToSpawn
    {
        get
        {
            if (hasSpawnPoint == false)
                return 0;

            float delta = spawnPoint.x - transform.position.x;
            if (Mathf.Abs(delta) < .05f)
                return 0;

            return delta > 0 ? 1 : -1;
        }
    }

    public float GetMoveSpeed() => moveSpeed * activeSlowMultiplier;
    public float GetBattleMoveSpeed() => battleMoveSpeed * activeSlowMultiplier;

    private float appliedDifficulty = 1f;

    protected override void Start()
    {
        base.Start();

        // 拴绳圆心 = 出生点。运行时生成的召唤物也以生成点为准。
        spawnPoint = transform.position;
        hasSpawnPoint = true;

        // Boss 不吃拴绳：勾了 isBoss 的精英自动豁免
        var eliteCombat = GetComponent<Enemy_EliteCombat>();
        if (eliteCombat != null && eliteCombat.IsBoss)
            ignoreLeash = true;

        StartCoroutine(ApplyDifficultyCo());
    }

    /// <summary>等存档把玩家等级读出来之后再套难度，否则第一帧一定是 1 级。</summary>
    private System.Collections.IEnumerator ApplyDifficultyCo()
    {
        yield return null;
        yield return null;
        yield return null;

        ApplyDifficulty(DifficultyManager.GetScale());
    }

    /// <summary>按全局难度缩放生命与伤害（同一套 modifier，重复调用会先清旧值）。</summary>
    public void ApplyDifficulty(float scale)
    {
        if (stats == null || Mathf.Abs(scale - appliedDifficulty) < .001f)
            return;

        stats.resources.maxHealth.RemoveModifier("difficulty");
        stats.offense.damage.RemoveModifier("difficulty");

        float hpBase = stats.resources.maxHealth.GetValue();
        float dmgBase = stats.offense.damage.GetValue();

        float hpBonus = hpBase * (scale - 1f);
        float dmgBonus = dmgBase * (scale - 1f);

        stats.resources.maxHealth.AddModifier(hpBonus, "difficulty");
        stats.offense.damage.AddModifier(dmgBonus, "difficulty");

        health?.IncreaseHealth(hpBonus);
        appliedDifficulty = scale;

        Debug.Log($"[DIFF] {name} scale={scale:0.00} hp+{hpBonus:0} dmg+{dmgBonus:0.0}");
    }

    protected override void Awake()
    {
        base.Awake();
        health = GetComponent<Enemy_Health>();
        stats = GetComponent<Entity_Stats>();
    }

    protected override IEnumerator SlowDownEntityCo(float duration, float slowMultiplier)
    {

        activeSlowMultiplier = 1 - slowMultiplier;


        anim.speed = anim.speed * activeSlowMultiplier;

        yield return new WaitForSeconds(duration);
        StopSlowDown();
    }

    public override void StopSlowDown()
    {
        activeSlowMultiplier = 1;
        anim.speed = 1;
        base.StopSlowDown();
    }


    public void EnableCounterWindow(bool enable) => canBeStunned = enable;

    /// <summary>被破韧：进入衰竭状态（无法行动），时长由韧性组件给出。</summary>
    public void EnterExhaustion(float duration)
    {
        exhaustionDuration = Mathf.Max(duration, .1f);

        if (health != null && health.isDead)
            return;

        if (stateMachine.currentState == deadState)
            return;

        if (exhaustedState == null)
            return;

        stateMachine.ChangeState(exhaustedState);
    }

    public override void EntityDeath()
    {
        base.EntityDeath();

        stateMachine.ChangeState(deadState);

        // 给玩家经验（没有经验组件时静默跳过）
        if (experienceReward > 0 && Player.instance != null)
            Player.instance.GetComponent<Player_Experience>()?.AddXp(experienceReward);
    }

    private void HandlePlayerDeath()
    {
        stateMachine.ChangeState(idleState);
    }

    public void TryEnterBattleState(Transform player)
    {
        if (stateMachine.currentState == battleState)
            return;

        if (stateMachine.currentState == attackState)
            return;

        this.player = player;
        stateMachine.ChangeState(battleState);
    }

    public Transform GetPlayerReference()
    {
        if (player == null)
            player = PlayerDetected().transform;

        return player;
    }

    public RaycastHit2D PlayerDetected()
    {
        RaycastHit2D hit =
            Physics2D.Raycast(playerCheck.position, Vector2.right * facingDir, playerCheckDistance, whatIsPlayer | whatIsGround);

        if (hit.collider == null || hit.collider.gameObject.layer != LayerMask.NameToLayer("Player"))
            return default;

        return hit;
    }

    protected override void OnDrawGizmos()
    {
        base.OnDrawGizmos();

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(playerCheck.position, new Vector3(playerCheck.position.x + (facingDir * playerCheckDistance), playerCheck.position.y));
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(playerCheck.position, new Vector3(playerCheck.position.x + (facingDir * attackDistance), playerCheck.position.y));
        Gizmos.color = Color.green;
        Gizmos.DrawLine(playerCheck.position, new Vector3(playerCheck.position.x + (facingDir * minRetreatDistance), playerCheck.position.y));

    }

    private void OnEnable()
    {
        Player.OnPlayerDeath += HandlePlayerDeath;
    }

    private void OnDisable()
    {
       Player.OnPlayerDeath -= HandlePlayerDeath;  
    }
}
