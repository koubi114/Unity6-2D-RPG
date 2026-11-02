using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家格挡 / 完美格挡。
/// 按住 X（或 左Ctrl）进入格挡姿态；按下的 0.15s 内被命中判定为完美格挡。
/// 完美格挡是「投资」：给破韧倍率 +0.25，并大幅削敌人韧性。
/// </summary>
public class Entity_Guard : MonoBehaviour
{
    [Header("Parry timing")]
    [SerializeField] private float parryWindow = .15f;

    [Header("Normal block")]
    [Tooltip("普通格挡后仍承受的伤害比例：0.3 = 减伤 70%")]
    [Range(0f, 1f)][SerializeField] private float blockDamageMultiplier = .3f;
    [SerializeField] private float blockPoiseToAttacker = 8f;
    [SerializeField] private float blockSelfPoiseCost = 6f;

    [Header("Perfect block")]
    [SerializeField] private float parryPoiseToAttacker = 30f;
    [SerializeField] private float parrySelfPoiseCost = 1f;
    [SerializeField] private float parryEnemyStagger = .4f;
    [SerializeField] private float parryMultiplierGain = .25f;
    [SerializeField] private float maxMultiplierBonus = 1f;
    [SerializeField] private float parryHitStop = .07f;

    [Header("Riposte damage（反击真实伤害）")]
    [Tooltip("反击伤害 = 玩家基础伤害 × 该倍数 + 目标最大韧性 × 韧性系数")]
    [SerializeField] private float riposteDamageMultiplier = 3f;
    [Tooltip("按目标最大韧性缩放：小怪 40 / 精英 90 / Boss 120 各自吃到对应比例")]
    [SerializeField] private float ripostePoiseScale = .6f;

    [Header("Animation / VFX")]
    [Tooltip("格挡时显示护盾光环")]
    [SerializeField] private bool showBlockShield = true;

    private Entity_Poise poise;
    private Player player;
    private Entity_Stats stats;
    private SpriteRenderer[] sprites;
    private SpriteRenderer shield;
    private Coroutine flashCo;

    private float guardStartedAt = -99f;
    private bool perfectAvailable;

    public bool IsGuarding { get; private set; }
    public bool PerfectWindowOpen => IsGuarding && perfectAvailable &&
                                     Time.time - guardStartedAt <= parryWindow;

    /// <summary>完美格挡攒下的破韧倍率加成（0 ~ 1.0，即 ×2.00 → ×3.00）。</summary>
    public float MultiplierBonus { get; private set; }

    public void ConsumeMultiplierBonus() => MultiplierBonus = 0f;

    private void Awake()
    {
        poise = GetComponent<Entity_Poise>();
        player = GetComponent<Player>();
        stats = GetComponent<Entity_Stats>();
        sprites = GetComponentsInChildren<SpriteRenderer>();

        if (showBlockShield)
            BuildShield();
    }

    private void Update()
    {
        bool held = IsBlockHeld();

        if (held && IsGuarding == false)
        {
            IsGuarding = true;
            guardStartedAt = Time.time;
            perfectAvailable = true;
            player?.EnterBlockState();
        }
        else if (held == false && IsGuarding)
        {
            IsGuarding = false;
            perfectAvailable = false;
            player?.ExitBlockState();
        }

        if (IsGuarding && perfectAvailable && Time.time - guardStartedAt > parryWindow)
            perfectAvailable = false;

        UpdateShield();
    }

    /// <summary>直接读设备状态：鼠标右键（主）/ X / 左Ctrl（备用），按下当帧即生效。</summary>
    private static bool IsBlockHeld()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
            return true;

        Keyboard kb = Keyboard.current;
        return kb != null && (kb.xKey.isPressed || kb.leftCtrlKey.isPressed);
    }

    /// <summary>
    /// 结算一次来袭伤害。返回前会改写 info.physical / info.elemental。
    /// </summary>
    public GuardOutcome Resolve(ref DamageInfo info, out bool isPerfect)
    {
        isPerfect = false;

        if (!IsGuarding)
            return GuardOutcome.None;

        if (info.unblockable)
        {
            Flash(new Color(1f, .25f, .2f), .12f);
            return GuardOutcome.Unblockable;
        }

        Entity_Poise attackerPoise = info.dealer != null ? info.dealer.GetComponent<Entity_Poise>() : null;

        if (perfectAvailable)
        {
            perfectAvailable = false;
            isPerfect = true;

            info.physical = 0;
            info.elemental = 0;

            // 格挡也算“交战”，但不给破韧追加伤害
            poise?.NotifyDamageTaken(0f);

            bool attackerBroke = attackerPoise != null && attackerPoise.ApplyPoiseDamage(parryPoiseToAttacker);
            poise?.ApplyPoiseDamage(parrySelfPoiseCost);

            // 把倍率攒起来：每次 +0.25，上限 +1.00（×2.00 → ×3.00）
            MultiplierBonus = Mathf.Clamp(MultiplierBonus + parryMultiplierGain, 0f, maxMultiplierBonus);

            // 反击伤害：真实伤害，不吃护甲、不吃结算上限。
            // 这是完美格挡的主要输出收益 —— 否则倍率会被「单次结算上限」吃掉（Boss 尤其明显）。
            ApplyRiposteDamage(info.dealer, attackerPoise);

            // 已经打崩了就走衰竭，不需要额外硬直
            if (attackerBroke == false)
                ApplyStagger(info.dealer, parryEnemyStagger);

            CombatFeel.PerfectBlock(transform.position, info.heavy);
            HitStop.Trigger(info.heavy ? Mathf.Max(parryHitStop, .1f) : parryHitStop, .05f);
            Flash(new Color(1f, .95f, .55f), .18f);

            // 完美格挡成功 → 接一段反击动画（原 Q 弹反的动作）
            player?.PlayRiposte();

            return GuardOutcome.PerfectBlocked;
        }

        info.physical *= blockDamageMultiplier;
        info.elemental *= blockDamageMultiplier;

        poise?.NotifyDamageTaken(0f);
        attackerPoise?.ApplyPoiseDamage(blockPoiseToAttacker);
        poise?.ApplyPoiseDamage(blockSelfPoiseCost);

        CombatFeel.Block(transform.position);
        Flash(new Color(.55f, .8f, 1f), .12f);

        return GuardOutcome.Blocked;
    }

    private static void ApplyStagger(Transform attacker, float duration)
    {
        if (attacker == null) return;

        Enemy enemy = attacker.GetComponent<Enemy>();
        if (enemy != null)
            enemy.EnterExhaustion(Mathf.Max(duration, .2f));
    }

    /// <summary>
    /// 完美格挡的反击伤害 = 玩家基础伤害 × 倍数 + 目标最大韧性 × 系数。
    /// 直接走 ReduceHealth（真实伤害）：不吃护甲、不进银行、不触发削韧、不受结算上限约束。
    /// </summary>
    private void ApplyRiposteDamage(Transform attacker, Entity_Poise attackerPoise)
    {
        if (attacker == null)
            return;

        float baseDamage = stats != null ? stats.GetBaseDamage() : 0f;
        float riposte = baseDamage * riposteDamageMultiplier;
        if (attackerPoise != null)
            riposte += attackerPoise.MaxPoise * ripostePoiseScale;

        if (riposte <= 0f)
            return;

        Entity_Health attackerHealth = attacker.GetComponent<Entity_Health>();
        if (attackerHealth == null || attackerHealth.isDead)
            return;

        attackerHealth.ReduceHealth(riposte);
        CombatFeel.Number(attacker.position + Vector3.up * .9f, riposte);
    }

    // ------------------------------------------------------------------ shield

    private void BuildShield()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - (size - 1) * .5f) / ((size - 1) * .5f);
                float dy = (y - (size - 1) * .5f) / ((size - 1) * .5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - .74f) / .26f);
                float glow = Mathf.Clamp01(1f - d) * .18f;
                float a = Mathf.Clamp01(ring * ring * .85f + glow);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();

        var go = new GameObject("BlockShield");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(.55f, .05f, 0f);
        go.transform.localScale = Vector3.one * 1.15f;

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        shield = go.AddComponent<SpriteRenderer>();
        shield.sprite = sprite;
        shield.color = new Color(.55f, .82f, 1f, 0f);

        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            shield.sortingLayerID = sr.sortingLayerID;
            shield.sortingOrder = sr.sortingOrder + 1;
        }

        go.SetActive(false);
    }

    private void UpdateShield()
    {
        if (shield == null)
            return;

        if (shield.gameObject.activeSelf != IsGuarding)
            shield.gameObject.SetActive(IsGuarding);

        if (!IsGuarding)
            return;

        float alpha = .28f + Mathf.Sin(Time.time * 6f) * .08f;
        Color c = shield.color;
        c.a = alpha;
        shield.color = c;
    }

    private void Flash(Color color, float duration)
    {
        if (flashCo != null) StopCoroutine(flashCo);
        flashCo = StartCoroutine(FlashCo(color, duration));
    }

    private IEnumerator FlashCo(Color color, float duration)
    {
        float t = 0;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = 1f - t / duration;
            foreach (var s in sprites)
                if (s != null) s.color = Color.Lerp(Color.white, color, k * .9f);
            yield return null;
        }

        foreach (var s in sprites)
            if (s != null) s.color = Color.white;
    }
}
