using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 存档往返：GameData → JSON → 文件 → 读回，关键字段必须原样恢复；
/// 坏档不能把游戏带崩，只能读回空档。
/// 明文与加密两条路径都要覆盖（工程当前用明文，XOR 那条仍要保证对称）。
/// </summary>
public class SaveDataTests
{
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Application.temporaryCachePath, "save-tests-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempDir))
            Directory.Delete(tempDir, true);
    }

    [Test]
    public void 存档往返_明文与加密两种模式都能恢复关键字段()
    {
        foreach (bool encrypt in new[] { false, true })
        {
            var handler = new FileDataHandler(tempDir, "save-" + encrypt + ".json", encrypt);

            var source = BuildSampleData();
            handler.SaveData(source);

            var loaded = handler.LoadData();

            Assert.IsNotNull(loaded, $"encrypt={encrypt} 读档返回空");

            Assert.AreEqual(123, loaded.gold, $"encrypt={encrypt} 金币");
            Assert.AreEqual(7, loaded.skillPoints, $"encrypt={encrypt} 技能点");
            Assert.AreEqual(9, loaded.playerLevel, $"encrypt={encrypt} 等级");
            Assert.AreEqual("LeveL_2", loaded.lastScenePlayed, $"encrypt={encrypt} 上次场景");

            Assert.AreEqual(1.5f, loaded.lastPlayerPosition.x, .001f, $"encrypt={encrypt} 位置 x");
            Assert.AreEqual(-2.5f, loaded.lastPlayerPosition.y, .001f, $"encrypt={encrypt} 位置 y");

            Assert.AreEqual(3, loaded.inventory["potion"], $"encrypt={encrypt} 背包");
            Assert.IsTrue(loaded.skillTreeUI["dash"], $"encrypt={encrypt} 技能解锁");
            Assert.IsTrue(loaded.completedQuests["quest-1"], $"encrypt={encrypt} 任务完成");
        }
    }

    [Test]
    public void 坏档_读档返回空且不抛异常()
    {
        var handler = new FileDataHandler(tempDir, "broken.json", false);
        File.WriteAllText(Path.Combine(tempDir, "broken.json"), "这不是存档，只是一段乱码");

        // FileDataHandler 会把解析失败打成 Debug.LogError，这是预期行为，先声明掉
        LogAssert.Expect(LogType.Error, new Regex("Error on trying to load data from file"));

        GameData loaded = null;

        Assert.DoesNotThrow(() => loaded = handler.LoadData(), "坏档必须被吃掉，不能冒泡");
        Assert.IsNull(loaded, "坏档应该读回 null，让上层开新档");
    }

    private static GameData BuildSampleData()
    {
        var data = new GameData
        {
            gold = 123,
            skillPoints = 7,
            playerLevel = 9,
            lastScenePlayed = "LeveL_2",
            lastPlayerPosition = new Vector3(1.5f, -2.5f, 0f)
        };

        data.inventory["potion"] = 3;
        data.skillTreeUI["dash"] = true;
        data.completedQuests["quest-1"] = true;

        return data;
    }
}
