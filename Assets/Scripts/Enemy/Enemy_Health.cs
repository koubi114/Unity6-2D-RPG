using UnityEngine;

public class Enemy_Health : Entity_Health
{
    private Enemy enemy;
    private Player_QuestManager questManager;

    protected override void Start()
    {
        base.Start();

        enemy = GetComponent<Enemy>();
        questManager = Player.instance.questManager;
    }

    public override bool TakeDamage(float damage, float elementalDamage, ElementType element, Transform damageDealer)
    {
        return TakeDamage(new DamageInfo(damage, elementalDamage, element, damageDealer));
    }

    public override bool TakeDamage(DamageInfo info)
    {
        if (canTakeDamage == false)
            return false;

        bool wasHit = base.TakeDamage(info);

        if (wasHit == false)
            return false;

        // 衰竭期伤害进了银行（lastDamageTaken == 0），此时不要打断衰竭状态
        if (lastDamageTaken > 0 && info.dealer != null && info.dealer.GetComponent<Player>() != null)
            enemy.TryEnterBattleState(info.dealer);

        return true;
    }

    protected override void Die()
    {
        base.Die();

        questManager.AddProgress(enemy.questTargetId);
    }
}
