using System.Collections;
using UnityEngine;

/// <summary>
/// 精英攻击导演：把同一段挥砍动画编排成 普攻 / 2 连击 / 3 连击 / 蓄力重击。
///
/// 设计约束（按需求）：
///   · 无远程 —— 全部近身挥砍，没有任何投射物/技能
///   · 机动性弱 —— 移动速度交给 Enemy 的 moveSpeed / battleMoveSpeed（由场景实例调低），这里不做冲刺
///   · 频率低 —— 一套连段结束后进入 2.4~3.6s 冷却，蓄力重击额外 ×1.5
///   · 蓄力重击带 heavyAttack 标记 —— 玩家完美格挡时播「铛」，普通弹刀播「叮」
///
/// 实现方式：借用攻击动画自带的动画事件（0.583s 处 AttackTrigger）造成伤害，
/// 这里只负责「什么时候播、播几段、以什么速度播、用哪套伤害倍率」。
/// </summary>
public class Enemy_EliteCombat : MonoBehaviour
{
    public enum Pattern { Single, Double, Triple, ChargedHeavy }

    [Header("Damage scales")]
    [SerializeField] private DamageScaleData normalSwing = new DamageScaleData { phyiscal = 1f, elemental = 0f, poiseDamage = 15f };
    [SerializeField] private DamageScaleData comboFinisher = new DamageScaleData { phyiscal = 1.25f, elemental = 0f, poiseDamage = 18f };
    [SerializeField] private DamageScaleData heavySwing = new DamageScaleData
    {
        phyiscal = 2.2f, elemental = 0f, poiseDamage = 30f, heavyAttack = true
    };

    [Header("Clip timing")]
    [Tooltip("攻击动画里命中帧的时间（skeletonAttack = 0.583s）")]
    [SerializeField] private float hitTime = .5833f;
    [SerializeField] private float strikeSpeed = 1.35f;
    [SerializeField] private float swingRecovery = .35f;
    [SerializeField] private float comboGap = .12f;

    [Header("Charged heavy")]
    [SerializeField] private float heavyWindup = .55f;
    [SerializeField] private float heavyWindupSpeed = .3f;
    [SerializeField] private float heavyRecovery = .5f;

    [Header("Frequency")]
    [SerializeField] private float patternRecovery = .3f;
    [SerializeField] private float firstAttackDelay = 1.2f;
    [SerializeField] private float cooldownMin = 2.4f;
    [SerializeField] private float cooldownMax = 3.6f;
    [SerializeField] private float heavyCooldownMultiplier = 1.5f;
    [Range(0f, 1f)][SerializeField] private float singleWeight = .35f;
    [Range(0f, 1f)][SerializeField] private float doubleWeight = .3f;
    [Range(0f, 1f)][SerializeField] private float tripleWeight = .2f;
    [Range(0f, 1f)][SerializeField] private float heavyWeight = .15f;

    [Header("Behaviour")]
    [Tooltip("玩家跑出这个距离就收手，不追")]
    [SerializeField] private float giveUpDistance = 5f;
    [Tooltip("玩家贴身站在背后时也会转身（默认单向射线看不见背后）")]
    [SerializeField] private float behindAwarenessDistance = 4.5f;
    [SerializeField] private bool debugLogs = true;

    private Enemy enemy;
    private Entity_Combat combat;
    private Entity_Health health;
    private Entity_Poise poise;
    private Animator anim;

    private static readonly int AttackStateHash = Animator.StringToHash("Base Layer.skeletonAttack");

    private Coroutine patternCo;
    private float nextAttackTime;
    private Pattern lastPattern = Pattern.Single;

    public bool IsPatternRunning { get; private set; }
    public Pattern LastPattern => lastPattern;

    /// <summary>BattleState 用它决定「现在能不能出手」。</summary>
    public bool CanAttack
    {
        get
        {
            if (IsPatternRunning) return false;
            if (Time.time < nextAttackTime) return false;
            if (health != null && health.isDead) return false;
            if (poise != null && poise.IsExhausted) return false;

            return true;
        }
    }

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        combat = GetComponent<Entity_Combat>();
        health = GetComponent<Entity_Health>();
        poise = GetComponent<Entity_Poise>();
        anim = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        nextAttackTime = Time.time + firstAttackDelay;

        // 换掉默认的单段攻击状态：默认实现动画一结束就回战斗、立刻再挥
        if (enemy != null)
            enemy.attackState = new Enemy_EliteAttackState(enemy, enemy.StateMachineRef, "attack", this);
    }

    // ------------------------------------------------------------------ awareness

    private void Update()
    {
        if (IsPatternRunning || health == null || health.isDead)
            return;

        // 出手/受击/死亡动作中不转身
        EntityState state = enemy.StateMachineRef.currentState;
        if (state is Enemy_EliteAttackState || state is Enemy_StunnedState || state is Enemy_DeadState)
            return;

        Player player = Player.instance;
        if (player == null || player.health == null || player.health.isDead)
            return;

        float dx = player.transform.position.x - transform.position.x;

        if (Mathf.Abs(dx) > behindAwarenessDistance)
            return;

        if (Mathf.Abs(player.transform.position.y - transform.position.y) > 1.8f)
            return;

        enemy.HandleFlip(dx);
    }

    // ------------------------------------------------------------------ pattern

    private struct Swing
    {
        public DamageScaleData scale;
        public float speed;
        public float windup;
        public float recovery;
    }

    public void BeginPattern()
    {
        if (patternCo != null)
            StopCoroutine(patternCo);

        patternCo = StartCoroutine(PatternCo());
    }

    public void AbortPattern()
    {
        if (patternCo != null)
        {
            StopCoroutine(patternCo);
            patternCo = null;
        }

        IsPatternRunning = false;

        if (anim != null)
            anim.speed = 1f;

        RestoreScale();
    }

    private IEnumerator PatternCo()
    {
        IsPatternRunning = true;

        Pattern pattern = ChoosePattern();
        lastPattern = pattern;

        Swing[] swings = BuildSwings(pattern);
        Log($"start pattern={pattern} swings={swings.Length}");

        for (int i = 0; i < swings.Length; i++)
        {
            yield return SwingCo(swings[i], i);

            if (i < swings.Length - 1 && comboGap > 0f)
                yield return new WaitForSeconds(comboGap);

            if (PlayerOutOfRange())
            {
                Log("player left, stop pattern");
                break;
            }
        }

        if (patternRecovery > 0f)
            yield return new WaitForSeconds(patternRecovery);

        float cooldown = Random.Range(cooldownMin, cooldownMax);
        if (pattern == Pattern.ChargedHeavy)
            cooldown *= heavyCooldownMultiplier;

        nextAttackTime = Time.time + cooldown;
        IsPatternRunning = false;
        patternCo = null;

        RestoreScale();
        Log($"end next in {cooldown:0.0}s");
    }

    private IEnumerator SwingCo(Swing swing, int index)
    {
        if (combat != null)
            combat.basicAttackScale = swing.scale;

        anim.speed = 1f;
        anim.Play(AttackStateHash, 0, 0f);

        float clipTime = 0f;

        if (swing.windup > 0f)
        {
            // 蓄力：用很慢的播放速度把起手动作拉长，给玩家读招时间
            anim.speed = heavyWindupSpeed;
            yield return new WaitForSeconds(swing.windup);
            clipTime = heavyWindupSpeed * swing.windup;
        }

        anim.speed = swing.speed;

        float remaining = Mathf.Max(0f, hitTime - clipTime);
        yield return new WaitForSeconds(remaining / Mathf.Max(.01f, swing.speed));

        Log($"swing {index + 1} hit heavy={swing.scale.heavyAttack}");

        if (swing.recovery > 0f)
            yield return new WaitForSeconds(swing.recovery);
    }

    private Swing[] BuildSwings(Pattern pattern)
    {
        switch (pattern)
        {
            case Pattern.Double:
                return new[]
                {
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(comboFinisher, strikeSpeed * 1.05f, 0f, swingRecovery)
                };

            case Pattern.Triple:
                return new[]
                {
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(comboFinisher, strikeSpeed * 1.1f, 0f, swingRecovery)
                };

            case Pattern.ChargedHeavy:
                return new[] { MakeSwing(heavySwing, 1f, heavyWindup, heavyRecovery) };

            default:
                return new[] { MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery) };
        }
    }

    private static Swing MakeSwing(DamageScaleData scale, float speed, float windup, float recovery) =>
        new Swing { scale = scale, speed = speed, windup = windup, recovery = recovery };

    private Pattern ChoosePattern()
    {
        // 蓄力重击不连发
        float heavy = lastPattern == Pattern.ChargedHeavy ? 0f : heavyWeight;
        float total = singleWeight + doubleWeight + tripleWeight + heavy;

        if (total <= 0f)
            return Pattern.Single;

        float roll = Random.value * total;

        if ((roll -= singleWeight) < 0f) return Pattern.Single;
        if ((roll -= doubleWeight) < 0f) return Pattern.Double;
        if ((roll -= tripleWeight) < 0f) return Pattern.Triple;

        return Pattern.ChargedHeavy;
    }

    private bool PlayerOutOfRange()
    {
        Player player = Player.instance;

        if (player == null || player.health == null || player.health.isDead)
            return true;

        return Mathf.Abs(player.transform.position.x - transform.position.x) > giveUpDistance;
    }

    private void RestoreScale()
    {
        if (combat != null)
            combat.basicAttackScale = normalSwing;
    }

    private void Log(string message)
    {
        if (debugLogs)
            Debug.Log($"[ELITE] {name} {message}");
    }
}
