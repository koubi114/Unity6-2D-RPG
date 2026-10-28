using System.Linq;
using UnityEngine;

/// <summary>
/// 全局难度缩放（怪物等级）：
///   · 怪物随玩家等级缓慢变强：+5% 生命/伤害 / 级
///   · 解锁全部技能之后，额外追加强度：+9% / 级（玩家成长停滞，敌人追上来）
///   · 上限 2.5 倍，下限 0.95 倍（到达限度就停）
///
/// 效果：前期玩家升级 + 学技能比怪物快 → 相对难度缓慢下降；
/// 学满技能后玩家只剩等级成长，怪物继续加班 → 难度缓慢上升，到 2.5 倍封顶。
/// </summary>
public static class DifficultyManager
{
    public const float PerLevel = .05f;
    public const float CatchUpPerLevel = .09f;
    public const float MinScale = .95f;
    public const float MaxScale = 2.5f;

    private static int cachedLevel = -1;
    private static bool cachedAllSkills;
    private static float current = 1f;

    public static float Current => current;
    public static bool AllSkillsUnlocked => cachedAllSkills;

    public static float ComputeScale(int playerLevel, bool allSkills, int allSkillsLevel)
    {
        float scale = 1f + Mathf.Max(0, playerLevel - 1) * PerLevel;

        if (allSkills)
            scale += Mathf.Max(0, playerLevel - Mathf.Max(1, allSkillsLevel)) * CatchUpPerLevel;

        return Mathf.Clamp(scale, MinScale, MaxScale);
    }

    /// <summary>重新计算当前缩放，并（可选）套到场上所有敌人身上。</summary>
    public static float Refresh(bool applyToExisting)
    {
        var exp = Player.instance != null ? Player.instance.GetComponent<Player_Experience>() : null;
        var tree = Object.FindFirstObjectByType<UI_SkillTree>(FindObjectsInactive.Include);
        var data = SaveManager.instance != null ? SaveManager.instance.GetGameData() : null;

        int level = exp != null ? exp.Level : 1;
        bool allSkills = tree != null && tree.AllSkillsUnlocked;

        // 追加强度从"真正学满技能的那一级"开始算；读档时沿用存档里记下的等级
        int unlockLevel = data != null && data.allSkillsUnlockLevel > 0 ? data.allSkillsUnlockLevel : 0;

        if (allSkills)
        {
            if (unlockLevel <= 0)
            {
                unlockLevel = level;

                if (data != null)
                    data.allSkillsUnlockLevel = level;
            }
        }
        else
        {
            unlockLevel = tree != null ? tree.MaxRequiredLevel : unlockLevel;
        }

        current = ComputeScale(level, allSkills, unlockLevel);
        cachedLevel = level;
        cachedAllSkills = allSkills;

        Debug.Log($"[DIFF] playerLevel={level} allSkills={allSkills} unlockLevel={unlockLevel} scale={current:0.00}");

        if (applyToExisting)
        {
            foreach (var enemy in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                enemy.ApplyDifficulty(current);
        }

        return current;
    }

    /// <summary>敌人出生时调用：只在等级/技能状态变化时重算，避免每个怪都刷一遍日志。</summary>
    public static float GetScale()
    {
        var exp = Player.instance != null ? Player.instance.GetComponent<Player_Experience>() : null;
        int level = exp != null ? exp.Level : 1;

        var tree = Object.FindFirstObjectByType<UI_SkillTree>(FindObjectsInactive.Include);
        bool allSkills = tree != null && tree.AllSkillsUnlocked;

        if (level != cachedLevel || allSkills != cachedAllSkills || cachedLevel < 0)
            Refresh(false);

        return current;
    }
}
