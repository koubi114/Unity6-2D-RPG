using TMPro;
using UnityEngine;

public class UI_StatToolTip : UI_ToolTip
{
    private Player_Stats playerStats;
    private TextMeshProUGUI statToolTipText;

    protected override void Awake()
    {
        base.Awake();
        playerStats = FindFirstObjectByType<Player_Stats>();
        statToolTipText = GetComponentInChildren<TextMeshProUGUI>();
    }

    public void ShowToolTip(bool show, RectTransform targetRect,StatType statType)
    {
        base.ShowToolTip(show, targetRect);
        statToolTipText.text = GetStatTextByType(statType);
    }

    public string GetStatTextByType(StatType type)
    {
        switch (type)
        {
            // 主要属性
            case StatType.Strength:
                return "每点提升 1 点物理伤害。" +
                       "\n每点提升 0.5% 暴击伤害。";
            case StatType.Agility:
                return "每点提升 0.3% 暴击率。" +
                       "\n每点提升 0.5% 闪避。";
            case StatType.Intelligence:
                return "每点提升 0.5% 元素抗性。" +
                        "\n每点额外提供 1 点元素伤害。" +
                        "\n若三种元素伤害都为 0，该加成不生效。";
            case StatType.Vitality:
                return "每点提升 5 点最大生命。" +
                       "\n每点提升 1 点护甲。";

            // 物理伤害
            case StatType.Damage:
                return "决定你攻击的物理伤害。";
            case StatType.CritChance:
                return "攻击造成暴击的概率。";
            case StatType.CritPower:
                return "提升暴击造成的伤害。";
            case StatType.ArmorReduction:
                return "攻击无视目标护甲的百分比。";
            case StatType.AttackSpeed:
                return "决定你的攻击速度。";

            // 防御
            case StatType.MaxHealth:
                return "决定你的生命上限。";
            case StatType.HealthRegen:
                return "每秒恢复的生命值。";
            case StatType.Armor:
                return "减少受到的物理伤害。"
                    + "\n护甲减伤上限为 85%。"
                    + "当前减伤：" + playerStats.GetArmorMitigation(0) * 100 + "%。";
            case StatType.Evasion:
                return "完全躲避攻击的概率。" + "\n上限 85%。";

            // 元素伤害
            case StatType.IceDamage:
                return "决定你攻击的冰霜伤害。";
            case StatType.FireDamage:
                return "决定你攻击的火焰伤害。";
            case StatType.LightningDamage:
                return "决定你攻击的雷电伤害。";
            case StatType.ElementalDamage:
                return
                    "元素伤害综合三种元素。" +
                    "\n伤害最高的元素会附带对应的元素状态并造成全额伤害。" +
                    "\n另外两种元素按 50% 伤害作为加成。";

            // 元素抗性
            case StatType.IceResistance:
                return "减少受到的冰霜伤害。";
            case StatType.FireResistance:
                return "减少受到的火焰伤害。";
            case StatType.LightningResistance:
                return "减少受到的雷电伤害。";

            default:
                return "该属性暂无说明。";
        }
    }
}
