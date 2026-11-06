#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// 第三关的两条链路用例（PlayMode）：
///   1. 井口掉进地下大厅 → Boss 没死门锁着 → 杀 Boss 门开 → 走进通关门进 Ending
///   2. Boss 血条靠近出现、满血不狂暴、掉到 25% 变狂暴
///
/// 这两条依赖真实场景与物理，所以只能放 PlayMode。
/// 用例会推进存档（切到 Ending 时会写一次），用 OneTimeSetUp / OneTimeTearDown 把玩家原存档挪开再放回。
/// </summary>
public class BossEndingPlayModeTests
{
    private const string LevelScene = "LeveL_2";
    private const float WellX = 41.5f;
    private const float FallTimeout = 3f;

    private static string SavePath => Path.Combine(Application.persistentDataPath, "unityalexdev.json");
    private static string SaveBackup => SavePath + ".testbak";

    [OneTimeSetUp]
    public void BackupPlayerSave()
    {
        if (File.Exists(SavePath))
            File.Copy(SavePath, SaveBackup, true);

        if (File.Exists(SavePath))
            File.Delete(SavePath);
    }

    [OneTimeTearDown]
    public void RestorePlayerSave()
    {
        if (File.Exists(SaveBackup))
        {
            File.Copy(SaveBackup, SavePath, true);
            File.Delete(SaveBackup);
        }
    }

    [UnitySetUp]
    public IEnumerator LoadLevel()
    {
        SceneManager.LoadScene(LevelScene);
        yield return null;
        yield return new WaitForSeconds(1.5f); // 等 SaveManager 读完档、管理器就位
    }

    // ------------------------------------------------------------------ 链路

    [UnityTest]
    public IEnumerator 井口下井_杀Boss开门_进入结算()
    {
        var player = Player.instance;
        Assert.IsNotNull(player, "场景里没有 Player");

        var rb = player.GetComponent<Rigidbody2D>();
        player.enabled = false; // 关掉玩家状态机，由测试直接推刚体

        // 站到走廊尽头，往右走进井口
        rb.position = new Vector2(WellX, .5f);
        rb.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(.3f);

        for (int i = 0; i < 120 && rb.position.x < 44.2f; i++)
        {
            rb.MovePosition(Vector2.MoveTowards(rb.position, new Vector2(44.5f, rb.position.y), 3.5f * Time.fixedDeltaTime));
            yield return new WaitForFixedUpdate();
        }

        yield return new WaitForSeconds(FallTimeout);

        Assert.Less(rb.position.y, -18f, "应该从井口掉进地下大厅（世界顶面 -23）");

        var gate = FindTransform("BOSS_GATE");
        Assert.IsNotNull(gate, "场景里没有 BOSS_GATE");

        var barrier = gate.Find("Barrier").GetComponent<Collider2D>();
        Assert.IsTrue(barrier.enabled, "Boss 还活着，门应该是锁的");

        var boss = FindBoss();
        Assert.IsNotNull(boss, "场景里没有 Boss");
        KillBoss(boss);

        yield return new WaitForSeconds(2f);
        Assert.IsFalse(barrier.enabled, "Boss 死了门应该解封");

        // 一路向右走进通关门
        for (int i = 0; i < 900 && SceneManager.GetActiveScene().name != "Ending"; i++)
        {
            if (rb == null) break; // 场景已经切走

            rb.MovePosition(Vector2.MoveTowards(rb.position, new Vector2(76.2f, rb.position.y), 4f * Time.fixedDeltaTime));
            yield return new WaitForFixedUpdate();
        }

        yield return new WaitForSeconds(1.5f);

        Assert.AreEqual("Ending", SceneManager.GetActiveScene().name, "走通关门应该进结算场景");
    }

    // ------------------------------------------------------------------ 血条

    [UnityTest]
    public IEnumerator Boss血条_靠近出现_满血不狂暴_两成血进狂暴()
    {
        var player = Player.instance;
        Assert.IsNotNull(player);

        player.enabled = false;
        var rb = player.GetComponent<Rigidbody2D>();
        rb.position = new Vector2(52f, -21.5f); // 大厅里、Boss 左边
        rb.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();

        yield return new WaitForSeconds(1.5f);

        var bar = UI_BossHealthBar.Instance;
        Assert.IsNotNull(bar, "Boss 血条的 Canvas 没建出来");
        Assert.IsTrue(bar.IsVisible, "站在 Boss 面前，血条应该已经淡入");
        Assert.IsFalse(bar.IsRaging, "满血不该是狂暴状态");

        var health = bar.BossHealth;
        Assert.IsNotNull(health, "血条没绑到 Boss");

        health.ReduceHealth(health.GetMaxHealthSafe() * .75f); // 剩 25%
        yield return new WaitForSeconds(1.5f);

        Assert.Less(health.GetHealthPercent(), .3f, "血量应低于 30% 阈值");
        Assert.IsTrue(bar.IsRaging, "掉到阈值以下，血条应该进入狂暴表现");
    }

    // ------------------------------------------------------------------ helpers

    private static Transform FindTransform(string name)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name)
                return t;

        return null;
    }

    private static Enemy FindBoss()
    {
        foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (e.name.Contains("Bone Sovereign"))
                return e;

        return null;
    }

    /// <summary>Entity_Health.Die 是 protected，测试里用反射触发真实死亡流程（会走 Enemy 的死亡状态）。</summary>
    private static void KillBoss(Enemy boss)
    {
        var health = boss.GetComponent<Entity_Health>();
        Assert.IsNotNull(health, "Boss 上没有 Entity_Health");

        var die = typeof(Entity_Health).GetMethod("Die", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(die, "找不到 Entity_Health.Die");

        die.Invoke(health, null);
    }
}
#endif
