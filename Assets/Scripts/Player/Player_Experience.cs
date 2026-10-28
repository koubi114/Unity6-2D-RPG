using System.Collections;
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

    [Header("Skill points")]
    [Tooltip("每升一级给几点技能点（技能树里花）")]
    [SerializeField] private int skillPointsPerLevel = 1;

    private Entity_Stats stats;
    private Entity_Health health;
    private Entity_Poise poise;
    private UI_SkillTree skillTree;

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
        GrantSkillPoints(skillPointsPerLevel);
        PlayLevelUpFx();
        DifficultyManager.Refresh(applyToExisting: true);

        CombatHUD.PopText(transform.position + Vector3.up * 1.7f,
            $"LEVEL UP  Lv {level}" + (skillPointsPerLevel > 0 ? $"  +{skillPointsPerLevel} SP" : ""), PopStyle.Break);

        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX("checkpoint_activate");

        Debug.Log($"[XP] level up -> {level} (hp+{healthPerLevel} dmg+{damagePerLevel} poise+{poisePerLevel} sp+{skillPointsPerLevel})");
    }

    /// <summary>技能点是 UI_SkillTree 的序列化字段（已经有加减与存档），这里只是把升级接上去。</summary>
    private void GrantSkillPoints(int points)    {
        if (points <= 0)
            return;

        if (skillTree == null)
            skillTree = FindAnyObjectByType<UI_SkillTree>(FindObjectsInactive.Include);

        if (skillTree == null)
        {
            Debug.LogWarning("[XP] UI_SkillTree not found, skill point lost");
            return;
        }

        skillTree.AddSkillPoints(points);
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

    // ------------------------------------------------------------------ level up FX

    private void PlayLevelUpFx()
    {
        CombatHUD.FlashScreen(new Color(1f, .85f, .45f, .32f), .4f);
        CameraShaker.Shake(.3f, .25f);
        HitStop.Trigger(.08f, .05f);
        StartCoroutine(RingsCo());
    }

    private IEnumerator RingsCo()
    {
        for (int i = 0; i < 3; i++)
        {
            StartCoroutine(RingCo(1.1f + i * .5f, 2.6f + i * 1.2f, .34f + i * .07f));
            yield return new WaitForSeconds(.07f);
        }
    }

    private IEnumerator RingCo(float fromScale, float toScale, float duration)
    {
        var go = new GameObject("~LevelRing");
        go.transform.position = transform.position + Vector3.up * .9f;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = RingSprite;
        sr.color = new Color(1f, .86f, .42f, .95f);
        sr.sortingOrder = 30;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);

            go.transform.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, k);

            Color c = sr.color;
            c.a = .95f * (1f - k);
            sr.color = c;

            yield return null;
        }

        Destroy(go);
    }

    private static Sprite ringSprite;

    private static Sprite RingSprite
    {
        get
        {
            if (ringSprite != null)
                return ringSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - (size - 1) * .5f) / ((size - 1) * .5f);
                    float dy = (y - (size - 1) * .5f) / ((size - 1) * .5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - .8f) / .14f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, ring * ring));
                }
            }

            tex.Apply();
            ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            return ringSprite;
        }
    }

    private void Rebuild()
    {        if (stats != null)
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
