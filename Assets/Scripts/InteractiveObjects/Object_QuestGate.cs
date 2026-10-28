using System.Linq;
using UnityEngine;

/// <summary>
/// 任务门：指定任务完成后自动解封。
/// 解封表现 = 砖墙淡出 + 关闭碰撞；未完成时挡路。
/// 判定走 Player_QuestManager.completedQuests（存档里的 completedQuests 也已在 LoadData 恢复）。
/// </summary>
public class Object_QuestGate : MonoBehaviour
{
    [Header("Unlock condition")]
    [Tooltip("QuestDataSO.questSaveId，留空则永不开启")]
    [SerializeField] private string requiredQuestSaveId;

    [Header("Barrier")]
    [SerializeField] private Collider2D[] barrierColliders;
    [SerializeField] private SpriteRenderer[] barrierRenderers;
    [SerializeField] private float fadeOutDuration = .6f;

    private bool unlocked;
    private float fadeTimer;

    private void Awake()
    {
        if (barrierColliders == null || barrierColliders.Length == 0)
            barrierColliders = GetComponentsInChildren<Collider2D>(true);

        if (barrierRenderers == null || barrierRenderers.Length == 0)
            barrierRenderers = GetComponentsInChildren<SpriteRenderer>(true);
    }

    private void Update()
    {
        if (unlocked == false)
        {
            if (QuestCompleted())
                Unlock();

            return;
        }

        fadeTimer += Time.deltaTime;
        float alpha = Mathf.Clamp01(1f - fadeTimer / Mathf.Max(.01f, fadeOutDuration));

        foreach (var sr in barrierRenderers)
        {
            if (sr == null) continue;
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        if (fadeTimer >= fadeOutDuration)
            gameObject.SetActive(false);
    }

    private bool QuestCompleted()
    {
        if (string.IsNullOrEmpty(requiredQuestSaveId))
            return false;

        Player player = Player.instance;
        if (player == null || player.questManager == null)
            return false;

        return player.questManager.completedQuests
            .Any(q => q != null && q.questDataSO != null && q.questDataSO.questSaveId == requiredQuestSaveId);
    }

    private void Unlock()
    {
        unlocked = true;
        fadeTimer = 0;

        foreach (var col in barrierColliders)
            if (col != null)
                col.enabled = false;

        Debug.Log($"[QUESTGATE] '{name}' unlocked by quest {requiredQuestSaveId}");
    }
}
