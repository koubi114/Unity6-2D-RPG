using System;
using UnityEngine;

[Serializable]
public class AttackData 
{
    public float phyiscalDamage;
    public float elementalDamage;
    public bool isCrit;
    public ElementType element;

    [Header("Poise")]
    public float poiseDamage;
    public AttackCategory category;
    public bool unblockable;

    [Header("Heavy")]
    public bool heavyAttack;

    public ElementalEffectData effectData;


    public AttackData(Entity_Stats entityStats, DamageScaleData scaleData)
    {
        float damageMultiplier = DamageMultiplier(scaleData.category);
        float poiseMultiplier = PoiseMultiplier(scaleData.category);

        phyiscalDamage = entityStats.GetPhyiscalDamage(out isCrit, scaleData.phyiscal * damageMultiplier);
        elementalDamage = entityStats.GetElementalDamage(out element, scaleData.elemental * damageMultiplier);

        poiseDamage = scaleData.poiseDamage * poiseMultiplier;
        category = scaleData.category;
        unblockable = scaleData.unblockable;
        heavyAttack = scaleData.heavyAttack;

        effectData = new ElementalEffectData(entityStats, scaleData);
    }

    /// <summary>技能分化：削韧型伤害低，输出型伤害高。</summary>
    public static float DamageMultiplier(AttackCategory category)
    {
        switch (category)
        {
            case AttackCategory.PoiseBreak: return .6f;
            case AttackCategory.Damage: return 1.5f;
            default: return 1f;
        }
    }

    /// <summary>技能分化：削韧型削韧翻倍，输出型几乎不削韧。</summary>
    public static float PoiseMultiplier(AttackCategory category)
    {
        switch (category)
        {
            case AttackCategory.PoiseBreak: return 2f;
            case AttackCategory.Damage: return .5f;
            default: return 1f;
        }
    }
}
