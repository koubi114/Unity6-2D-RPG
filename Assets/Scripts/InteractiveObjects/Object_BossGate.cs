using System.Linq;
using UnityEngine;

/// <summary>
/// Boss 门：指定的 Boss 死亡后才解封（砖墙淡出 + 关闭碰撞），解封前挡在通关门前面。
/// 判定直接看 <see cref="Entity_Health.isDead"/>；Boss 被销毁也算死亡。
/// </summary>
public class Object_BossGate : MonoBehaviour
{
    [Header("Unlock condition")]
    [Tooltip("留空则永远不开")]
    [SerializeField] private Entity_Health boss;

    [Header("Barrier")]
    [SerializeField] private Collider2D[] barrierColliders;
    [SerializeField] private SpriteRenderer[] barrierRenderers;
    [SerializeField] private float fadeOutDuration = .8f;

    private bool unlocked;
    private float fadeTimer;

    private void Awake()
    {
        // 自动收集：挡路的是实体碰撞（isTrigger=false），触发盒不算
        if (barrierColliders == null || barrierColliders.Length == 0)
            barrierColliders = GetComponentsInChildren<Collider2D>(true).Where(c => c != null && !c.isTrigger).ToArray();

        if (barrierRenderers == null || barrierRenderers.Length == 0)
            barrierRenderers = GetComponentsInChildren<SpriteRenderer>(true);
    }

    private void Update()
    {
        if (unlocked == false)
        {
            if (BossDead())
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

        if (fadeTimer < fadeOutDuration)
            return;

        foreach (var sr in barrierRenderers)
            if (sr != null)
                sr.gameObject.SetActive(false);
    }

    private bool BossDead() => boss == null || boss.isDead;

    private void Unlock()
    {
        unlocked = true;
        fadeTimer = 0;

        foreach (var col in barrierColliders)
            if (col != null)
                col.enabled = false;

        Debug.Log($"[BOSSGATE] '{name}' unlocked（Boss 已死亡）");
    }
}
