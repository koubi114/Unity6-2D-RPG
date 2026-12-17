using System;
using UnityEngine;
using UnityEngine.UI;

public class Entity_Health : MonoBehaviour, IDamageable
{
    public event Action OnTakingDamage;
    public event Action OnHealthUpdate;


    private Slider healthBar;
    private Entity entity;
    private Entity_VFX entityVfx;
    private Entity_Stats entityStats;
    private Entity_DropManager dropManager;
    private Entity_Poise poise;
    private Entity_Guard guard;

    private bool miniHealthBarActive;
    [SerializeField] protected float currentHealth;
    [Header("Health regen")]
    [SerializeField] private float regenInterval = 1;
    [SerializeField] private bool canRegenerateHealth = true;
    public float lastDamageTaken { get; private set; }
    public bool isDead { get; private set; }
    protected bool canTakeDamage = true;

    [Header("On Damage Knockback")]
    [SerializeField] private Vector2 knockbackPower = new Vector2(1.5f, 2.5f);
    [SerializeField] private Vector2 heavyKnockbackPower = new Vector2(7, 7);
    [SerializeField] private float knockbackDuration = .2f;
    [SerializeField] private float heavyKnockbackDuration = .5f;
    [Header("On Heavy Damage ")]
    [SerializeField] private float heavyDamageThreshold = .3f; // Percentage of health you should lose to consider damage as heavy

    protected virtual void Awake()
    {
        entity = GetComponent<Entity>();
        entityVfx = GetComponent<Entity_VFX>();
        entityStats = GetComponent<Entity_Stats>();
        healthBar = GetComponentInChildren<Slider>();
        dropManager = GetComponent<Entity_DropManager>();
        poise = GetComponent<Entity_Poise>();
        guard = GetComponent<Entity_Guard>();

        SetupHealth();
    }

    protected virtual void Start()
    {

    }

    private void SetupHealth()
    {
        if (entityStats == null)
            return;

        currentHealth = entityStats.GetMaxHealth();
        OnHealthUpdate += UpdateHealthBar;

        UpdateHealthBar();
        InvokeRepeating(nameof(RegenerateHealth), 0, regenInterval);
    }

    public virtual bool TakeDamage(float damage,float elementalDamage,ElementType element,Transform damageDealer)
    {
        return TakeDamage(new DamageInfo(damage, elementalDamage, element, damageDealer));
    }

    /// <summary>
    /// 完整受击流程：闪避 → 格挡 / 完美格挡 → 护甲抗性 → 衰竭银行 或 正常扣血。
    /// </summary>
    public virtual bool TakeDamage(DamageInfo info)
    {
        if (isDead || canTakeDamage == false)
            return false;

        if (AttackEvaded())
        {
            Debug.Log($"{gameObject.name} evaded the attack!");
            return false;
        }

        // 格挡：普通格挡减伤 70%，完美格挡完全免伤并反削对方韧性
        if (guard != null)
        {
            GuardOutcome outcome = guard.Resolve(ref info, out bool _);

            if (outcome == GuardOutcome.Blocked || outcome == GuardOutcome.PerfectBlocked)
            {
                lastDamageTaken = 0;
                poise?.NotifyDamageTaken(0);
                OnTakingDamage?.Invoke();
                return false;
            }
        }

        Entity_Stats attackerStats = info.dealer != null ? info.dealer.GetComponent<Entity_Stats>() : null;
        float armorReduction = attackerStats != null ? attackerStats.GetArmorReduction() : 0;
        float mitigation = entityStats != null ? entityStats.GetArmorMitigation(armorReduction) : 0;
        float resistance = entityStats != null ? entityStats.GetElementalResistance(info.element) : 0;

        float physicalDamageTaken = info.physical * (1 - mitigation);
        float elementalDamageTaken = info.elemental * (1 - resistance);
        float totalDamage = physicalDamageTaken + elementalDamageTaken;

        // 衰竭期：伤害全部存进银行，血条不动，等衰竭结束一次性结算
        if (poise != null && poise.IsExhausted)
        {
            poise.BankDamage(totalDamage);
            lastDamageTaken = 0;
            poise.NotifyDamageTaken(0);
            OnTakingDamage?.Invoke();
            return true;
        }

        if (info.dealer != null)
            TakeKnockback(info.dealer, totalDamage);

        ReduceHealth(totalDamage);

        lastDamageTaken = totalDamage;
        poise?.NotifyDamageTaken(totalDamage);

        OnTakingDamage?.Invoke();
        return true;
    }

    public float GetMaxHealthSafe()
    {
        if (entityStats != null)
            return entityStats.GetMaxHealth();

        return Mathf.Max(1f, currentHealth);
    }

    public void SetCanTakeDamage(bool canTakeDamage) => this.canTakeDamage = canTakeDamage;

    private bool AttackEvaded()
    {
        if(entityStats == null)
            return false;
        else
            return UnityEngine.Random.Range(0, 100) < entityStats.GetEvasion();
    }
    
    private void RegenerateHealth()
    {
        if (canRegenerateHealth == false)
            return;

        float regenAmount = entityStats.resources.healthRegen.GetValue();
        IncreaseHealth(regenAmount);
    }

    public void IncreaseHealth(float healAmount)
    {
        if (isDead)
            return;

        float newHealth = currentHealth + healAmount;
        float maxHealth = entityStats.GetMaxHealth();

        currentHealth = Mathf.Min(newHealth, maxHealth);
        OnHealthUpdate?.Invoke();
    }

    public void ReduceHealth(float damage)
    {
        // 已经死了就不再吃伤害：持续伤害（燃烧）与破韧结算会绕过 TakeDamage 的守卫，
        // 不挡的话每次都再走一遍 Die()，经验与掉落会被重复发放。
        if (isDead)
            return;

        currentHealth = currentHealth - damage;

        entityVfx?.PlayOnDamageVfx();
        OnHealthUpdate?.Invoke();

        if (currentHealth <= 0)
            Die();
    }

    protected virtual void Die()
    {
        // 幂等：一次死亡只结算一次（经验、掉落、死亡状态）。
        if (isDead)
            return;

        isDead = true;
        entity?.EntityDeath();
        dropManager?.DropItems();
    }

    public float GetHealthPercent() => currentHealth / entityStats.GetMaxHealth();

    public void SetHealthToPercent(float percent)
    {
        currentHealth = entityStats.GetMaxHealth() * Mathf.Clamp01(percent);
        OnHealthUpdate?.Invoke();
    }

    public float GetCurrentHealth() => currentHealth;

    private void UpdateHealthBar()
    {
        if (healthBar == null && healthBar.transform.parent.gameObject.activeSelf == false)
            return;

        healthBar.value = currentHealth / entityStats.GetMaxHealth();
    }

    public void EnableHealthBar(bool enable) => healthBar?.transform.parent.gameObject.SetActive(enable);


    private void TakeKnockback(Transform damageDealer, float finalDamage)
    {
        Vector2 knockback = CalculateKnockback(finalDamage, damageDealer);
        float duration = CalculateDuration(finalDamage);

        entity?.ReciveKnockback(knockback, duration);
    }
    private Vector2 CalculateKnockback(float damage, Transform damageDealer)
    {
        int direction = transform.position.x > damageDealer.position.x ? 1 : -1;

        Vector2 knockback = IsHeavyDamage(damage) ? heavyKnockbackPower : knockbackPower;
        knockback.x = knockback.x * direction;

        return knockback;        
    }
    private float CalculateDuration(float damage) => IsHeavyDamage(damage) ? heavyKnockbackDuration : knockbackDuration;
    private bool IsHeavyDamage(float damage)
    {
        if(entityStats == null)
            return false;
        else
            return damage / entityStats.GetMaxHealth() > heavyDamageThreshold;
    }
}
