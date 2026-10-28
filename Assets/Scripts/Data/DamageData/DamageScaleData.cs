using System;
using UnityEngine;

[Serializable]
public class DamageScaleData 
{
    [Header("Damage")]
    public float phyiscal = 1;
    public float elemental = 1;

    [Header("Chill")]
    public float chillDuration = 3;
    public float chillSlowMulitplier = .2f;

    [Header("Burn")]
    public float burnDuratin = 3;
    public float burnDamageScale = 1;


    [Header("Shock")]
    public float shockDuration = 3;
    public float shockDamageScale = 1;
    public float shockCharge = .4f;

    [Header("Poise (破韧)")]
    [Tooltip("Standard = 普攻；PoiseBreak = 削韧型（伤害×0.6 / 削韧×2）；Damage = 输出型（伤害×1.5 / 削韧×0.5）")]
    public AttackCategory category = AttackCategory.Standard;
    [Tooltip("基础削韧值：普攻 12，重击 12.5（×2 后 = 25）")]
    public float poiseDamage = 12f;
    [Tooltip("不可格挡：格挡也挡不住，只能躲")]
    public bool unblockable;

    [Header("Heavy")]
    [Tooltip("重击：被完美格挡时播放「铛」而不是「叮」，顿帧也更重")]
    public bool heavyAttack;
}
