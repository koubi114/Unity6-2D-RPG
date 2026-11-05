using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 韧性 / 破韧 / 衰竭 / 延迟结算 的规则测试。
/// 数值取自工程当前配置：小怪 40 韧、普攻削韧 12、衰竭 3 秒、倍率 2.0、上限 3.0、结算后免疫 1.5 秒。
/// 时间推进走 <see cref="Entity_Poise.Tick"/>，不依赖 Time.deltaTime，所以结果是确定的。
/// </summary>
public class PoiseRulesTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (var go in spawned)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);

        spawned.Clear();
    }

    // ------------------------------------------------------------------ 01

    [Test]
    public void 小怪四十韧_普攻削韧十二_第四下破韧()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f);

        Assert.IsFalse(poise.ApplyPoiseDamage(12f), "第 1 刀不该破韧");
        Assert.AreEqual(28f, poise.CurrentPoise, .001f);

        Assert.IsFalse(poise.ApplyPoiseDamage(12f), "第 2 刀不该破韧");
        Assert.IsFalse(poise.ApplyPoiseDamage(12f), "第 3 刀不该破韧");
        Assert.AreEqual(4f, poise.CurrentPoise, .001f);

        Assert.IsTrue(poise.ApplyPoiseDamage(12f), "第 4 刀应破韧");
        Assert.IsTrue(poise.IsExhausted);
        Assert.AreEqual(0f, poise.CurrentPoise, .001f);
    }

    // ------------------------------------------------------------------ 02

    [Test]
    public void 衰竭期间_伤害全部进银行_不结算()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f);
        poise.ApplyPoiseDamage(40f);

        int settled = 0;
        poise.OnSettled += (_, __) => settled++;

        poise.BankDamage(50f);
        poise.BankDamage(30f);

        Assert.AreEqual(80f, poise.BankedDamage, .001f, "两笔伤害都该进银行");
        Assert.AreEqual(0, settled, "衰竭没结束前不能结算");

        poise.Tick(1f);
        Assert.AreEqual(80f, poise.BankedDamage, .001f, "衰竭 3 秒，1 秒时银行不变");
        Assert.AreEqual(0, settled);
    }

    // ------------------------------------------------------------------ 03

    [Test]
    public void 衰竭结束_银行乘倍率_一次性结算()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f);
        poise.ApplyPoiseDamage(40f);

        float settledDamage = -1f;
        poise.OnSettled += (_, amount) => settledDamage = amount;

        poise.BankDamage(100f);
        poise.Tick(3.01f);

        Assert.AreEqual(200f, settledDamage, .001f, "银行 100 × 倍率 2.0");
        Assert.AreEqual(0f, poise.BankedDamage, .001f, "结算后银行清零");
        Assert.IsTrue(poise.IsImmune);
    }

    // ------------------------------------------------------------------ 04

    [Test]
    public void 结算后_韧性回满并免疫_免疫期内不吃削韧()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f, immunity: 1.5f);
        poise.ApplyPoiseDamage(40f);
        poise.BankDamage(10f);
        poise.Tick(3.01f);

        Assert.AreEqual(40f, poise.CurrentPoise, .001f, "结算后韧性回满");
        Assert.IsTrue(poise.IsImmune);

        Assert.IsFalse(poise.ApplyPoiseDamage(10f), "免疫期内不该被削韧");
        Assert.AreEqual(40f, poise.CurrentPoise, .001f);

        poise.Tick(1.51f);
        Assert.IsFalse(poise.IsImmune, "免疫结束后回到稳定态");
    }

    // ------------------------------------------------------------------ 05

    [Test]
    public void 玩家破韧_该次伤害乘一点五_且不进银行()
    {
        var poise = NewPoise(isPlayer: true, maxPoise: 80f);

        float brokenMultiplier = -1f;
        int playerBreakCount = 0;
        poise.OnBroken += (_, multiplier) => brokenMultiplier = multiplier;
        poise.OnPlayerBroken += _ => playerBreakCount++;

        poise.NotifyDamageTaken(100f);
        Assert.IsTrue(poise.ApplyPoiseDamage(80f), "韧性归零应该破韧");

        Assert.AreEqual(1.5f, brokenMultiplier, .001f, "玩家破韧倍率固定 1.5");
        Assert.AreEqual(1, playerBreakCount);
        Assert.IsTrue(poise.IsImmune);
        Assert.AreEqual(0f, poise.BankedDamage, .001f, "玩家没有衰竭窗口，不该有银行");
        Assert.AreEqual(80f, poise.CurrentPoise, .001f, "玩家破韧后韧性立即回满");
    }

    // ------------------------------------------------------------------ 06

    [Test]
    public void 处决_只在衰竭期可用_按额外倍数立即结算()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f);

        Assert.IsFalse(poise.ExecuteFinisher(), "没破韧不能处决");

        poise.ApplyPoiseDamage(40f);

        float settledDamage = -1f;
        poise.OnSettled += (_, amount) => settledDamage = amount;

        poise.BankDamage(100f);
        Assert.IsTrue(poise.ExecuteFinisher(1.25f), "衰竭期可以处决");

        Assert.AreEqual(250f, settledDamage, .001f, "100 × 2.0 × 1.25");
        Assert.IsFalse(poise.IsExhausted, "处决后离开衰竭期");
    }

    // ------------------------------------------------------------------ 07

    [Test]
    public void 完美格挡叠倍率_最高三倍_破韧瞬间沿用该倍率()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f);

        Assert.AreEqual(2f, poise.BreakMultiplier, .001f, "基础倍率 2.0");

        for (int i = 0; i < 4; i++)
            poise.AddBreakMultiplier(.25f);

        Assert.AreEqual(3f, poise.BreakMultiplier, .001f, "四次完美格挡把倍率抬到上限 3.0");

        poise.AddBreakMultiplier(.25f);
        Assert.AreEqual(3f, poise.BreakMultiplier, .001f, "超过上限不再增加");

        float brokenMultiplier = -1f;
        poise.OnBroken += (_, multiplier) => brokenMultiplier = multiplier;
        poise.ApplyPoiseDamage(40f);

        Assert.AreEqual(3f, brokenMultiplier, .001f, "破韧时锁定的是攒满的倍率");
    }

    // ------------------------------------------------------------------ 08

    [Test]
    public void 韧性延迟回复_按秒恢复且不超过上限()
    {
        var poise = NewPoise(isPlayer: false, maxPoise: 40f, regenDelay: 3f, regenRate: 4f);

        poise.ApplyPoiseDamage(20f);
        Assert.AreEqual(20f, poise.CurrentPoise, .001f);

        // 延迟期内不回
        for (int i = 0; i < 25; i++)
            poise.Tick(.1f);

        Assert.AreEqual(20f, poise.CurrentPoise, .001f, "2.5 秒还在 3 秒延迟内");

        // 延迟过后按 4/秒 回
        for (int i = 0; i < 20; i++)
            poise.Tick(.1f);

        Assert.Greater(poise.CurrentPoise, 20f, "超过延迟后应该开始回韧");
        Assert.LessOrEqual(poise.CurrentPoise, 40f);

        for (int i = 0; i < 200; i++)
            poise.Tick(.1f);

        Assert.AreEqual(40f, poise.CurrentPoise, .001f, "回满后停在上限");
    }

    // ------------------------------------------------------------------ helper

    private Entity_Poise NewPoise(bool isPlayer, float maxPoise, float exhaustion = 3f,
        float regenDelay = 3f, float regenRate = 4f, float immunity = 1.5f, float cap = 0f)
    {
        var go = new GameObject("poise-test");
        spawned.Add(go);

        var poise = go.AddComponent<Entity_Poise>();

        Set(poise, "isPlayer", isPlayer);
        Set(poise, "maxPoise", maxPoise);
        Set(poise, "poiseRegenDelay", regenDelay);
        Set(poise, "poiseRegenRate", regenRate);
        Set(poise, "exhaustionDuration", exhaustion);
        Set(poise, "immunityAfterBreak", immunity);
        Set(poise, "settlementHealthCap", cap);

        // AddComponent 时已经跑过一次 Awake，这里按测试参数重跑，让 currentPoise / baseMaxPoise 对上
        typeof(Entity_Poise).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(poise, null);

        return poise;
    }

    private static void Set(Entity_Poise poise, string field, object value)
    {
        var info = typeof(Entity_Poise).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);

        if (info == null)
            throw new ArgumentException($"Entity_Poise 没有字段 {field}");

        info.SetValue(poise, value);
    }
}
