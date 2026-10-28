using UnityEngine;

/// <summary>
/// 玩家经验 / 等级。
///   · 击杀敌人给经验（Enemy.experienceReward），升级时加最大生命、伤害、韧性上限
///   · 成长走 Stat 的 modifier（source = "level"），重复应用会先清掉旧加成，读档不会翻倍
///   · 等级与经验进存档（GameData.playerLevel / playerXp / playerXpToNext）
/// </summary>
public class Player_Experience : MonoBehaviour, ISaveable
{
    private const string ModifierSource = "level";

    [Header("Progression")]
    [SerializeField] private int level = 1;
    [SerializeField] private int currentXp;
    [SerializeField] private int xpToNext = 20;
    [Tooltip("每级所需经验 = 上一级 × 这个系数")]
    [SerializeField] private float xpGrowth = 1.25f;

    [Header("Per level gains")]
    [SerializeField] private int healthPerLevel = 10;
    [SerializeField] private int damagePerLevel = 1;
    [SerializeField] private float poisePerLevel = 2f;

    private Entity_Stats stats;
    private Entity_Health health;
    private Entity_Poise poise;

    public int Level => level;
    public int CurrentXp => currentXp;
    public int XpToNext => xpToNext;
    public float Progress => xpToNext <= 0 ? 0f : Mathf.Clamp01((float)currentXp / xpToNext);

    private void Awake()
    {
        stats = GetComponent<Entity_Stats>();
        health = GetComponent<Entity_Health>();
        poise = GetComponent<Entity_Poise>();
    }

    public void AddXp(int amount)
    {
        if (amount <= 0)
            return;

        currentXp += amount;

        while (currentXp >= xpToNext)
        {
            currentXp -= xpToNext;
            LevelUp();
        }
    }

    private void LevelUp()
    {
        level++;
        xpToNext = Mathf.RoundToInt(xpToNext * xpGrowth);

        ApplyGains(1, heal: true);

        CombatHUD.PopText(transform.position + Vector3.up * 1.7f, $"LEVEL UP  Lv {level}", PopStyle.Break);

        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX("checkpoint_activate");

        Debug.Log($"[XP] level up -> {level} (hp+{healthPerLevel} dmg+{damagePerLevel} poise+{poisePerLevel})");
    }

    private void ApplyGains(int levels, bool heal)
    {
        if (stats != null)
        {
            stats.resources.maxHealth.AddModifier(healthPerLevel * levels, ModifierSource);
            stats.offense.damage.AddModifier(damagePerLevel * levels, ModifierSource);
        }

        poise?.ApplyMaxPoiseBonus(poisePerLevel * (level - 1));

        if (heal && health != null)
            health.IncreaseHealth(healthPerLevel * levels);
    }

    private void Rebuild()
    {
        if (stats != null)
        {
            stats.resources.maxHealth.RemoveModifier(ModifierSource);
            stats.offense.damage.RemoveModifier(ModifierSource);
        }

        int gained = level - 1;
        if (gained > 0 && stats != null)
        {
            stats.resources.maxHealth.AddModifier(healthPerLevel * gained, ModifierSource);
            stats.offense.damage.AddModifier(damagePerLevel * gained, ModifierSource);
        }

        poise?.ApplyMaxPoiseBonus(poisePerLevel * Mathf.Max(0, gained));
        health?.IncreaseHealth(0);
    }

    public void LoadData(GameData data)
    {
        level = Mathf.Max(1, data.playerLevel);
        currentXp = Mathf.Max(0, data.playerXp);
        xpToNext = data.playerXpToNext > 0 ? data.playerXpToNext : Mathf.RoundToInt(20f * Mathf.Pow(xpGrowth, level - 1));

        Rebuild();
        Debug.Log($"[XP] loaded level={level} xp={currentXp}/{xpToNext}");
    }

    public void SaveData(ref GameData data)
    {
        data.playerLevel = level;
        data.playerXp = currentXp;
        data.playerXpToNext = xpToNext;
    }
}
