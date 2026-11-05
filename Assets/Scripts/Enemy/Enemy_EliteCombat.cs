using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 精英攻击导演：把同一段挥砍动画编排成 普攻 / 2 连击 / 3 连击 / 蓄力重击。
///
/// 设计约束（按需求）：
///   · 无远程 —— 全部近身挥砍，没有任何投射物/技能
///   · 机动性弱 —— 移动速度交给 Enemy 的 moveSpeed / battleMoveSpeed（由场景实例调低），这里不做冲刺
///   · 频率低 —— 一套连段结束后进入 2.4~3.6s 冷却，蓄力重击额外 ×1.5
///   · 蓄力重击带 heavyAttack 标记 —— 玩家完美格挡时播「铛」，普通弹刀播「叮」
///
/// 实现方式：借用攻击动画自带的动画事件（0.583s 处 AttackTrigger）造成伤害，
/// 这里只负责「什么时候播、播几段、以什么速度播、用哪套伤害倍率」。
/// </summary>
public class Enemy_EliteCombat : MonoBehaviour
{
    public enum Pattern { Single, Double, Triple, ChargedHeavy, SlamCombo }

    [Header("Damage scales")]
    [SerializeField] private DamageScaleData normalSwing = new DamageScaleData { phyiscal = 1f, elemental = 0f, poiseDamage = 15f };
    [SerializeField] private DamageScaleData comboFinisher = new DamageScaleData { phyiscal = 1.25f, elemental = 0f, poiseDamage = 18f };
    [SerializeField] private DamageScaleData heavySwing = new DamageScaleData
    {
        phyiscal = 2.2f, elemental = 0f, poiseDamage = 30f, heavyAttack = true
    };

    [Header("Boss slam（三连后的蓄力震地）")]
    [SerializeField] private bool isBoss;
    [SerializeField] private DamageScaleData slamSwing = new DamageScaleData
    {
        phyiscal = 1.4f, elemental = 0f, poiseDamage = 40f, heavyAttack = true
    };
    [Tooltip("震地判定：以脚底为中心的扁盒子，跳起来可以躲")]
    [SerializeField] private float slamRadius = 4.5f;
    [SerializeField] private float slamHeight = 1.4f;
    [SerializeField] private float slamWindup = .75f;
    [Range(0f, 1f)][SerializeField] private float slamWeight = .3f;

    [Header("Clip timing")]
    [Tooltip("攻击动画里命中帧的时间（skeletonAttack = 0.583s）")]
    [SerializeField] private float hitTime = .5833f;
    [SerializeField] private float strikeSpeed = 1.35f;
    [SerializeField] private float swingRecovery = .35f;
    [SerializeField] private float comboGap = .12f;

    [Header("Charged heavy")]
    [SerializeField] private float heavyWindup = .55f;
    [SerializeField] private float heavyWindupSpeed = .3f;
    [SerializeField] private float heavyRecovery = .5f;

    [Header("Frequency")]
    [SerializeField] private float patternRecovery = .3f;
    [SerializeField] private float firstAttackDelay = 1.2f;
    [SerializeField] private float cooldownMin = 2.4f;
    [SerializeField] private float cooldownMax = 3.6f;
    [SerializeField] private float heavyCooldownMultiplier = 1.5f;
    [Range(0f, 1f)][SerializeField] private float singleWeight = .35f;
    [Range(0f, 1f)][SerializeField] private float doubleWeight = .3f;
    [Range(0f, 1f)][SerializeField] private float tripleWeight = .2f;
    [Range(0f, 1f)][SerializeField] private float heavyWeight = .15f;

    [Header("Boss enrage（血量低于阈值狂暴）")]
    [Tooltip("0.3 = 30% 血触发，只触发一次")]
    [Range(0f, 1f)][SerializeField] private float enrageHealthPercent = .3f;
    [SerializeField] private float enrageCooldownMultiplier = .55f;
    [SerializeField] private float enrageAnimSpeed = 1.2f;
    [SerializeField] private float enrageMoveMultiplier = 1.3f;

    [Header("Boss phase 2（狂暴时召唤 + 双震地）")]
    [SerializeField] private GameObject minionPrefab;
    [SerializeField] private int minionCount = 2;
    [SerializeField] private float minionSpawnOffset = 2.6f;
    [Tooltip("狂暴后震地蓄力时间倍率")]
    [Range(.2f, 1f)][SerializeField] private float enrageSlamWindupMultiplier = .7f;

    [Header("Behaviour")]
    [Tooltip("玩家跑出这个距离就收手，不追")]
    [SerializeField] private float giveUpDistance = 5f;
    [Tooltip("玩家贴身站在背后时也会转身（默认单向射线看不见背后）")]
    [SerializeField] private float behindAwarenessDistance = 4.5f;
    [SerializeField] private bool debugLogs = true;

    private Enemy enemy;
    private Entity_Combat combat;
    private Entity_Health health;
    private Entity_Poise poise;
    private Entity_Stats stats;
    private Animator anim;

    private static readonly int AttackStateHash = Animator.StringToHash("Base Layer.skeletonAttack");

    private Coroutine patternCo;
    private float nextAttackTime;
    private Pattern lastPattern = Pattern.Single;
    private bool enraged;

    public bool IsPatternRunning { get; private set; }
    public Pattern LastPattern => lastPattern;

    /// <summary>Boss 不吃拴绳，Enemy.Start 会读这个标记。</summary>
    public bool IsBoss => isBoss;

    /// <summary>血量降到阈值后进入狂暴（只触发一次）。Boss 专属血条读它来决定要不要放狂暴特效。</summary>
    public bool IsEnraged => enraged;

    /// <summary>狂暴触发的血量比例，供 UI 做阈值刻度。</summary>
    public float EnrageHealthPercent => enrageHealthPercent;

    /// <summary>BattleState 用它决定「现在能不能出手」。</summary>
    public bool CanAttack
    {
        get
        {
            if (IsPatternRunning) return false;
            if (Time.time < nextAttackTime) return false;
            if (health != null && health.isDead) return false;
            if (poise != null && poise.IsExhausted) return false;

            return true;
        }
    }

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        combat = GetComponent<Entity_Combat>();
        health = GetComponent<Entity_Health>();
        poise = GetComponent<Entity_Poise>();
        stats = GetComponent<Entity_Stats>();
        anim = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        nextAttackTime = Time.time + firstAttackDelay;

        // 换掉默认的单段攻击状态：默认实现动画一结束就回战斗、立刻再挥
        if (enemy != null)
            enemy.attackState = new Enemy_EliteAttackState(enemy, enemy.StateMachineRef, "attack", this);
    }

    // ------------------------------------------------------------------ awareness

    private void Update()
    {
        if (health == null || health.isDead)
            return;

        CheckEnrage();

        if (IsPatternRunning)
            return;

        // 出手/受击/死亡动作中不转身
        EntityState state = enemy.StateMachineRef.currentState;
        if (state is Enemy_EliteAttackState || state is Enemy_StunnedState || state is Enemy_DeadState)
            return;

        Player player = Player.instance;
        if (player == null || player.health == null || player.health.isDead)
            return;

        float dx = player.transform.position.x - transform.position.x;

        if (Mathf.Abs(dx) > behindAwarenessDistance)
            return;

        if (Mathf.Abs(player.transform.position.y - transform.position.y) > 1.8f)
            return;

        enemy.HandleFlip(dx);
    }

    // ------------------------------------------------------------------ enrage

    private void CheckEnrage()
    {
        if (isBoss == false || enraged)
            return;

        if (health.GetHealthPercent() > enrageHealthPercent)
            return;

        Enrage();
    }

    private void Enrage()
    {
        enraged = true;

        cooldownMin *= enrageCooldownMultiplier;
        cooldownMax *= enrageCooldownMultiplier;

        if (enemy != null)
        {
            enemy.moveSpeed *= enrageMoveMultiplier;
            enemy.battleMoveSpeed *= enrageMoveMultiplier;
        }

        foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            sr.color = new Color(1f, .34f, .3f, sr.color.a);

        CameraShaker.Shake(.5f, .35f);
        HitStop.Trigger(.12f, .05f);

        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX("poise_break");

        StartCoroutine(ShockwaveCo(transform.position));

        SpawnMinions();
        Log($"ENRAGE at {health.GetHealthPercent():P0} hp, cooldown x{enrageCooldownMultiplier} (phase 2)");
    }

    private void SpawnMinions()
    {
        if (minionPrefab == null || minionCount <= 0)
            return;

        int spawned = 0;

        for (int i = 0; i < minionCount; i++)
        {
            float dir = i % 2 == 0 ? -1f : 1f;
            float offset = minionSpawnOffset * (1 + i / 2);

            Vector3 pos = transform.position + new Vector3(dir * offset, .2f, 0f);
            var minion = Instantiate(minionPrefab, pos, Quaternion.identity);

            if (minion != null)
            {
                minion.name = "Boss Minion";
                spawned++;
            }
        }

        Log($"PHASE2 minions={spawned}");
    }

    // ------------------------------------------------------------------ pattern

    private struct Swing
    {
        public DamageScaleData scale;
        public float speed;
        public float windup;
        public float recovery;
        public bool slam;
    }

    public void BeginPattern()
    {
        if (patternCo != null)
            StopCoroutine(patternCo);

        patternCo = StartCoroutine(PatternCo());
    }

    public void AbortPattern()
    {
        if (patternCo != null)
        {
            StopCoroutine(patternCo);
            patternCo = null;
        }

        IsPatternRunning = false;

        if (anim != null)
            anim.speed = 1f;

        RestoreScale();
    }

    private IEnumerator PatternCo()
    {
        IsPatternRunning = true;

        Pattern pattern = ChoosePattern();
        lastPattern = pattern;

        Swing[] swings = BuildSwings(pattern);
        Log($"start pattern={pattern} swings={swings.Length}");

        for (int i = 0; i < swings.Length; i++)
        {
            yield return SwingCo(swings[i], i);

            if (i < swings.Length - 1 && comboGap > 0f)
                yield return new WaitForSeconds(comboGap);

            if (PlayerOutOfRange())
            {
                Log("player left, stop pattern");
                break;
            }
        }

        if (patternRecovery > 0f)
            yield return new WaitForSeconds(patternRecovery);

        float cooldown = Random.Range(cooldownMin, cooldownMax);
        if (pattern == Pattern.ChargedHeavy || pattern == Pattern.SlamCombo)
            cooldown *= heavyCooldownMultiplier;

        nextAttackTime = Time.time + cooldown;
        IsPatternRunning = false;
        patternCo = null;

        RestoreScale();
        Log($"end next in {cooldown:0.0}s");
    }

    private IEnumerator SwingCo(Swing swing, int index)
    {
        if (combat != null)
            combat.basicAttackScale = swing.scale;

        anim.speed = 1f;
        anim.Play(AttackStateHash, 0, 0f);

        float clipTime = 0f;

        if (swing.windup > 0f)
        {
            // 蓄力：用很慢的播放速度把起手动作拉长，给玩家读招时间
            anim.speed = heavyWindupSpeed;
            yield return new WaitForSeconds(swing.windup);
            clipTime = heavyWindupSpeed * swing.windup;
        }

        anim.speed = swing.speed * (enraged ? enrageAnimSpeed : 1f);

        float remaining = Mathf.Max(0f, hitTime - clipTime);
        yield return new WaitForSeconds(remaining / Mathf.Max(.01f, anim.speed));

        Log($"swing {index + 1} hit heavy={swing.scale.heavyAttack}");

        if (swing.slam)
            PerformSlam();

        if (swing.recovery > 0f)
            yield return new WaitForSeconds(swing.recovery);
    }

    // ------------------------------------------------------------------ boss slam

    /// <summary>震地：脚底一个扁盒子判定，跳起来能躲；命中带 heavy 标记（完美格挡会响「铛」）。</summary>
    private void PerformSlam()
    {
        Vector2 center = (Vector2)transform.position + Vector2.up * .4f;
        var hits = Physics2D.OverlapBoxAll(center, new Vector2(slamRadius * 2f, slamHeight), 0f,
            LayerMask.GetMask("Player"));

        bool hitPlayer = false;

        foreach (var hit in hits)
        {
            var targetHealth = hit.GetComponent<Entity_Health>();
            if (targetHealth == null)
                continue;

            var data = stats.GetAttackData(slamSwing);
            hitPlayer = targetHealth.TakeDamage(DamageInfo.From(data, transform)) || hitPlayer;
            break;
        }

        CameraShaker.Shake(.45f, .25f);
        HitStop.Trigger(.09f, .05f);

        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX("settlement_impact");

        StartCoroutine(ShockwaveCo(center));
        Log($"SLAM targets={hits.Length} hit={hitPlayer}");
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
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - .78f) / .16f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, ring * ring));
                }
            }

            tex.Apply();
            ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            return ringSprite;
        }
    }

    private IEnumerator ShockwaveCo(Vector2 center)
    {
        var go = new GameObject("~BossShockwave");
        go.transform.position = center;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = RingSprite;
        sr.color = new Color(1f, .72f, .32f, .95f);
        sr.sortingOrder = 20;

        float t = 0f;
        const float duration = .38f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);

            go.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, slamRadius * 2.2f, k);

            Color c = sr.color;
            c.a = .95f * (1f - k);
            sr.color = c;

            yield return null;
        }

        Destroy(go);
    }

    private Swing[] BuildSwings(Pattern pattern)
    {
        switch (pattern)
        {
            case Pattern.Double:
                return new[]
                {
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(comboFinisher, strikeSpeed * 1.05f, 0f, swingRecovery)
                };

            case Pattern.Triple:
                return new[]
                {
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery),
                    MakeSwing(comboFinisher, strikeSpeed * 1.1f, 0f, swingRecovery)
                };

            case Pattern.ChargedHeavy:
                return new[] { MakeSwing(heavySwing, 1f, heavyWindup, heavyRecovery) };

            case Pattern.SlamCombo:
            {
                // 三连压起身 → 长蓄力震地；狂暴后再补一记震地
                var slamWindupNow = enraged ? slamWindup * enrageSlamWindupMultiplier : slamWindup;

                var combo = new List<Swing>
                {
                    MakeSwing(normalSwing, strikeSpeed * 1.15f, 0f, swingRecovery * .7f),
                    MakeSwing(normalSwing, strikeSpeed * 1.15f, 0f, swingRecovery * .7f),
                    MakeSwing(comboFinisher, strikeSpeed * 1.15f, 0f, comboGap),
                    new Swing
                    {
                        scale = slamSwing, speed = 1f, windup = slamWindupNow, recovery = heavyRecovery, slam = true
                    }
                };

                if (enraged)
                {
                    combo.Add(new Swing
                    {
                        scale = slamSwing, speed = 1f, windup = slamWindupNow * .6f, recovery = heavyRecovery, slam = true
                    });
                }

                return combo.ToArray();
            }

            default:
                return new[] { MakeSwing(normalSwing, strikeSpeed, 0f, swingRecovery) };
        }
    }

    private static Swing MakeSwing(DamageScaleData scale, float speed, float windup, float recovery) =>
        new Swing { scale = scale, speed = speed, windup = windup, recovery = recovery };

    private Pattern ChoosePattern()
    {
        // 蓄力重击 / 震地不连发
        float heavy = lastPattern == Pattern.ChargedHeavy ? 0f : heavyWeight;
        float slam = isBoss && lastPattern != Pattern.SlamCombo ? slamWeight : 0f;

        float total = singleWeight + doubleWeight + tripleWeight + heavy + slam;

        if (total <= 0f)
            return Pattern.Single;

        float roll = Random.value * total;

        if ((roll -= singleWeight) < 0f) return Pattern.Single;
        if ((roll -= doubleWeight) < 0f) return Pattern.Double;
        if ((roll -= tripleWeight) < 0f) return Pattern.Triple;
        if ((roll -= heavy) < 0f) return Pattern.ChargedHeavy;

        return Pattern.SlamCombo;
    }

    private bool PlayerOutOfRange()
    {
        Player player = Player.instance;

        if (player == null || player.health == null || player.health.isDead)
            return true;

        return Mathf.Abs(player.transform.position.x - transform.position.x) > giveUpDistance;
    }

    private void RestoreScale()
    {
        if (combat != null)
            combat.basicAttackScale = normalSwing;
    }

    private void Log(string message)
    {
        if (debugLogs)
            Debug.Log($"[ELITE] {name} {message}");
    }
}
