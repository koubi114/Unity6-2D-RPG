using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 韧性 / 衰竭 / 延迟结算 的核心。
///
/// 时间轴：
///   削韧累积 → 韧性归零 → 破韧（倍率锁定）→ 衰竭期（伤害进银行，血条不动）
///   → 衰竭结束 → 银行 × 倍率 一次性结算 → 韧性回满 + 免疫
///
/// 玩家与怪物的不对称：
///   · 怪物：有 3 / 5 / 10 秒衰竭窗口，期间伤害全部进银行
///   · 玩家：没有窗口，破韧那一下立刻把该次伤害 ×1.5 打出，然后硬直 + 长免疫
/// </summary>
public class Entity_Poise : MonoBehaviour
{
    /// 韧性或状态变化（用于 UI 刷新）
    public event Action<Entity_Poise> OnPoiseChanged;
    /// 破韧瞬间（参数为锁定后的倍率）
    public event Action<Entity_Poise, float> OnBroken;
    /// 结算完成（参数为最终伤害）
    public event Action<Entity_Poise, float> OnSettled;
    /// 玩家破韧（用于受击反馈）
    public event Action<Entity_Poise> OnPlayerBroken;

    [Header("Identity")]
    [SerializeField] private bool isPlayer;

    [Header("Poise pool")]
    [SerializeField] private float maxPoise = 40f;
    [SerializeField] private float poiseRegenDelay = 3f;
    [SerializeField] private float poiseRegenRate = 4f;

    [Header("Break / Exhaustion")]
    [SerializeField] private float exhaustionDuration = 3f;
    [SerializeField] private float baseBreakMultiplier = 2f;
    [SerializeField] private float maxBreakMultiplier = 3f;
    [SerializeField] private float immunityAfterBreak = 1.5f;
    [Tooltip("0 = 不设上限；0.25 = 单次结算最多扣 25% 最大生命（Boss / 精英）")]
    [Range(0f, 1f)][SerializeField] private float settlementHealthCap = 0f;

    [Header("Player break (instant, no window)")]
    [SerializeField] private float playerBreakDamageMultiplier = 1.5f;
    [SerializeField] private float playerBreakStun = 1.2f;
    [SerializeField] private float playerBreakImmunity = 4f;

    private Entity_Health health;
    private Entity entity;
    private Enemy enemy;
    private Player player;

    private float currentPoise;
    private float bankedDamage;
    private float lastHitDamage;
    private float stateTimer;
    private float regenTimer;
    private float lockedMultiplier;
    private float baseMaxPoise;
    private PoiseState state = PoiseState.Stable;

    public bool IsPlayer => isPlayer;
    public bool IsExhausted => state == PoiseState.Exhausted;
    public bool IsImmune => state == PoiseState.Immune;
    public PoiseState State => state;
    public float MaxPoise => maxPoise;
    public float CurrentPoise => currentPoise;
    public float BankedDamage => bankedDamage;
    public float BreakMultiplier => state == PoiseState.Exhausted ? lockedMultiplier : baseBreakMultiplier;
    public float ExhaustionDuration => exhaustionDuration;

    /// 韧性条 0..1
    public float PoiseNormalized => maxPoise <= 0 ? 0 : Mathf.Clamp01(currentPoise / maxPoise);
    /// 衰竭剩余 0..1（1 = 刚破韧，0 = 即将结算）
    public float ExhaustionNormalized => state != PoiseState.Exhausted || exhaustionDuration <= 0
        ? 0 : Mathf.Clamp01(stateTimer / exhaustionDuration);
    /// 银行占最大生命的比例（待结算预览条）
    public float BankNormalized
    {
        get
        {
            if (health == null) return 0;
            float max = health.GetMaxHealthSafe();
            return max <= 0 ? 0 : Mathf.Clamp01((bankedDamage * lockedMultiplier) / max);
        }
    }

    private void Awake()
    {
        health = GetComponent<Entity_Health>();
        entity = GetComponent<Entity>();
        enemy = GetComponent<Enemy>();
        player = GetComponent<Player>();

        currentPoise = maxPoise;
        lockedMultiplier = baseBreakMultiplier;
        baseMaxPoise = maxPoise;
    }

    private void Start()
    {
        CombatHUD.Register(this);
        RaiseChanged();
    }

    private void OnDestroy() => CombatHUD.Unregister(this);

    private void Update() => Tick(Time.deltaTime);

    /// <summary>
    /// 推进状态计时。运行时由 Update 传 Time.deltaTime；
    /// 测试可以直接给固定步长，保证「3 秒衰竭」这类规则能在 EditMode 里确定性验证。
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (health != null && health.isDead)
            return;

        switch (state)
        {
            case PoiseState.Exhausted:
                stateTimer -= deltaTime;
                if (stateTimer <= 0)
                    Settle();
                break;

            case PoiseState.Immune:
                stateTimer -= deltaTime;
                if (stateTimer <= 0)
                {
                    state = PoiseState.Stable;
                    regenTimer = 0;
                    RaiseChanged();
                }
                break;

            case PoiseState.Stable:
                Regenerate(deltaTime);
                break;
        }
    }

    private void Regenerate(float deltaTime)
    {
        if (currentPoise >= maxPoise)
            return;

        regenTimer -= deltaTime;
        if (regenTimer > 0)
            return;

        currentPoise = Mathf.Min(maxPoise, currentPoise + poiseRegenRate * deltaTime);
        RaiseChanged();
    }

    /// <summary>记录最近一次实际受到的伤害，供玩家破韧时的 ×1.5 使用。</summary>
    public void NotifyDamageTaken(float amount)
    {
        lastHitDamage = amount;
        regenTimer = poiseRegenDelay;
    }

    /// <summary>命中削韧。返回是否触发破韧。</summary>
    /// <param name="amount">削韧值</param>
    /// <param name="breakBonus">攻击方通过完美格挡攒下的倍率加成（只有玩家会有）</param>
    public bool ApplyPoiseDamage(float amount, float breakBonus = 0f)
    {
        if (amount <= 0 || state != PoiseState.Stable)
            return false;

        if (health != null && health.isDead)
            return false;

        currentPoise -= amount;
        regenTimer = poiseRegenDelay;
        RaiseChanged();

        if (currentPoise > 0)
            return false;

        Break(breakBonus);
        return true;
    }

    private void Break(float breakBonus)
    {
        // 破韧瞬间锁定倍率：基础 2.0 + 完美格挡攒的加成，上限 3.0
        lockedMultiplier = Mathf.Clamp(baseBreakMultiplier + breakBonus, 1f, maxBreakMultiplier);

        if (isPlayer)
        {
            BreakAsPlayer();
            return;
        }

        state = PoiseState.Exhausted;
        stateTimer = exhaustionDuration;
        bankedDamage = 0;
        currentPoise = 0;

        enemy?.EnterExhaustion(exhaustionDuration);
        OnBroken?.Invoke(this, lockedMultiplier);
        CombatFeel.PoiseBreak(this, lockedMultiplier);
        RaiseChanged();
    }

    private void BreakAsPlayer()
    {
        // 玩家没有衰竭窗口：该次伤害 ×1.5 立即结算
        float bonus = Mathf.Max(0, lastHitDamage * (playerBreakDamageMultiplier - 1f));
        if (bonus > 0)
            health?.ReduceHealth(bonus);

        player?.SlowDownEntity(playerBreakStun, 1f, true);

        state = PoiseState.Immune;
        stateTimer = playerBreakImmunity;
        currentPoise = maxPoise;

        OnPlayerBroken?.Invoke(this);
        OnBroken?.Invoke(this, playerBreakDamageMultiplier);
        CombatFeel.PlayerPoiseBreak(this, lastHitDamage * playerBreakDamageMultiplier);
        RaiseChanged();
    }

    /// <summary>衰竭期间把伤害存进银行（血条不动）。</summary>
    public void BankDamage(float damage)
    {
        if (state != PoiseState.Exhausted || damage <= 0)
            return;

        bankedDamage += damage;
        RaiseChanged();
    }

    /// <summary>完美格挡把倍率往上叠（上限 3.0）。</summary>
    public void AddBreakMultiplier(float amount)
    {
        if (state == PoiseState.Exhausted)
            return;

        baseBreakMultiplier = Mathf.Clamp(baseBreakMultiplier + amount, 1f, maxBreakMultiplier);
        RaiseChanged();
    }

    /// <summary>处决：消耗剩余银行，按额外加成立即结算。</summary>
    public bool ExecuteFinisher(float bonusMultiplier = 1.25f)
    {
        if (state != PoiseState.Exhausted)
            return false;

        Settle(lockedMultiplier * bonusMultiplier, true);
        return true;
    }

    private void Settle(float multiplierOverride = -1f, bool isFinisher = false)
    {
        float multiplier = multiplierOverride > 0 ? multiplierOverride : lockedMultiplier;
        float raw = bankedDamage * multiplier;

        float cap = settlementHealthCap > 0 && health != null
            ? health.GetMaxHealthSafe() * settlementHealthCap
            : float.MaxValue;
        float final = Mathf.Min(raw, cap);
        bool capped = raw > cap;

        bankedDamage = 0;
        lockedMultiplier = baseBreakMultiplier;
        currentPoise = maxPoise;
        state = PoiseState.Immune;
        stateTimer = immunityAfterBreak;

        if (final > 0)
            health?.ReduceHealth(final);

        OnSettled?.Invoke(this, final);
        CombatFeel.Settlement(this, final, multiplier, capped, isFinisher);
        RaiseChanged();
    }

    private void RaiseChanged() => OnPoiseChanged?.Invoke(this);

    /// <summary>角色死亡后清空状态，避免 UI 残留。</summary>
    public void ResetForDeath()
    {
        bankedDamage = 0;
        state = PoiseState.Immune;
        stateTimer = 999f;
        RaiseChanged();
    }

    /// <summary>等级成长用：在基础韧性之上加一个固定加成（重复调用会覆盖，不会叠加）。</summary>
    public void ApplyMaxPoiseBonus(float bonus)
    {
        maxPoise = Mathf.Max(1f, baseMaxPoise + bonus);
        currentPoise = maxPoise;
        RaiseChanged();
    }

    private void OnValidate()
    {
        maxPoise = Mathf.Max(1f, maxPoise);
        baseBreakMultiplier = Mathf.Clamp(baseBreakMultiplier, 1f, maxBreakMultiplier);
    }
}
