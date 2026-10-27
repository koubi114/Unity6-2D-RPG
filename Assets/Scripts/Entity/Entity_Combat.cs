using System;
using UnityEngine;

public class Entity_Combat : MonoBehaviour
{
    public event Action<float> OnDoingPhysicalDamage;

    private Entity_SFX sfx;
    private Entity_VFX vfx;
    private Entity_Stats stats;
    private Entity_Guard guard;

    public DamageScaleData basicAttackScale;

    [Header("Target detection")]
    [SerializeField] private Transform targetCheck;
    [SerializeField] private float targetCheckRadius = 1;
    [SerializeField] private LayerMask whatIsTarget;


    private void Awake()
    {
        vfx = GetComponent<Entity_VFX>();
        sfx = GetComponent<Entity_SFX>();
        stats = GetComponent<Entity_Stats>();
        guard = GetComponent<Entity_Guard>();
    }

    public void PerformAttack()
    {
        bool targetGotHit = false;

        foreach (var target in GetDetectedColliders())
        {
            IDamageable damageable = target.GetComponent<IDamageable>();

            if (damageable == null)
                continue; // skip target, go to next target

            AttackData attackData = stats.GetAttackData(basicAttackScale);
            Entity_StatusHandler statusHandler = target.GetComponent<Entity_StatusHandler>();
            Entity_Health targetHealth = target.GetComponent<Entity_Health>();

            DamageInfo info = DamageInfo.From(attackData, transform);

            bool hit = targetHealth != null
                ? targetHealth.TakeDamage(info)
                : damageable.TakeDamage(info.physical, info.elemental, info.element, transform);

            targetGotHit |= hit;

            if (attackData.element != ElementType.None)
                statusHandler?.ApplyStatusEffect(attackData.element, attackData.effectData);

            if (hit)
            {
                // 削韧：命中后扣目标韧性，归零则进入衰竭。
                // 攻击方通过完美格挡攒下的倍率会在破韧瞬间锁定，用掉后清零。
                Entity_Poise targetPoise = target.GetComponent<Entity_Poise>();
                if (targetPoise != null)
                {
                    float breakBonus = guard != null ? guard.MultiplierBonus : 0f;
                    if (targetPoise.ApplyPoiseDamage(attackData.poiseDamage, breakBonus) && breakBonus > 0f)
                        guard.ConsumeMultiplierBonus();
                }

                OnDoingPhysicalDamage?.Invoke(attackData.phyiscalDamage);
                vfx.CreateOnHitVFX(target.transform, attackData.isCrit, attackData.element);
                sfx?.PlayAttackHit();

                if (targetHealth != null && targetHealth.lastDamageTaken > 0)
                    CombatFeel.Number(target.transform.position + Vector3.up * .8f, targetHealth.lastDamageTaken);
            }
        }

        if (targetGotHit == false)
            sfx?.PlayAttackMiss();
    }

    protected Collider2D[] GetDetectedColliders()
    {
        return Physics2D.OverlapCircleAll(targetCheck.position,targetCheckRadius, whatIsTarget);
    }

    private void OnDrawGizmos()
    {
        Gizmos.DrawWireSphere(targetCheck.position, targetCheckRadius);
    }
}
