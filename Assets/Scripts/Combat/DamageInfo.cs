using UnityEngine;

public enum AttackCategory
{
    Standard,   // 普攻：伤害 ×1.0，削韧 ×1.0
    PoiseBreak, // 削韧型：伤害 ×0.6，削韧 ×2.0
    Damage,     // 输出型：伤害 ×1.5，削韧 ×0.5
    Finisher    // 处决：仅在衰竭期生效
}

public enum PoiseState
{
    Stable,
    Exhausted,
    Immune
}

public enum GuardOutcome
{
    None,
    Blocked,
    PerfectBlocked,
    Unblockable
}

/// <summary>
/// 一次伤害的完整描述：常规伤害 + 削韧 + 破韧结算所需的附加信息。
/// 保留旧的 4 参数重载，避免动到 Object_Chest 等其它 IDamageable 实现。
/// </summary>
public struct DamageInfo
{
    public float physical;
    public float elemental;
    public ElementType element;
    public Transform dealer;

    public float poiseDamage;
    public AttackCategory category;
    public bool unblockable;
    /// <summary>重击：完美格挡时用「铛」的音效与更重的反馈。</summary>
    public bool heavy;

    public DamageInfo(float physical, float elemental, ElementType element, Transform dealer,
        float poiseDamage = 0, AttackCategory category = AttackCategory.Standard, bool unblockable = false,
        bool heavy = false)
    {
        this.physical = physical;
        this.elemental = elemental;
        this.element = element;
        this.dealer = dealer;
        this.poiseDamage = poiseDamage;
        this.category = category;
        this.unblockable = unblockable;
        this.heavy = heavy;
    }

    public static DamageInfo From(AttackData data, Transform dealer)
    {
        return new DamageInfo(data.phyiscalDamage, data.elementalDamage, data.element,
            dealer, data.poiseDamage, data.category, data.unblockable, data.heavyAttack);
    }
}
