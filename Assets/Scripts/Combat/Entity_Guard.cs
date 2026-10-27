using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家格挡 / 完美格挡。
/// 按住 X（或 左Ctrl）进入格挡；按下后的 0.15s 内被命中判定为完美格挡。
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

    private InputAction blockAction;
    private Entity_Poise poise;
    private SpriteRenderer[] sprites;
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
        sprites = GetComponentsInChildren<SpriteRenderer>();

        blockAction = new InputAction("Block", InputActionType.Button);
        blockAction.AddBinding("<Keyboard>/x");
        blockAction.AddBinding("<Keyboard>/leftCtrl");
    }

    private void OnEnable()
    {
        blockAction.performed += OnBlockPressed;
        blockAction.canceled += OnBlockReleased;
        blockAction.Enable();
    }

    private void OnDisable()
    {
        blockAction.performed -= OnBlockPressed;
        blockAction.canceled -= OnBlockReleased;
        blockAction.Disable();
    }

    private void OnBlockPressed(InputAction.CallbackContext ctx)
    {
        IsGuarding = true;
        guardStartedAt = Time.time;
        perfectAvailable = true;
    }

    private void OnBlockReleased(InputAction.CallbackContext ctx)
    {
        IsGuarding = false;
        perfectAvailable = false;
    }

    private void Update()
    {
        if (IsGuarding && perfectAvailable && Time.time - guardStartedAt > parryWindow)
            perfectAvailable = false;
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

            // 已经打崩了就走衰竭，不需要额外硬直
            if (attackerBroke == false)
                ApplyStagger(info.dealer, parryEnemyStagger);

            CombatFeel.PerfectBlock(transform.position);
            HitStop.Trigger(parryHitStop, .05f);
            Flash(new Color(1f, .95f, .55f), .18f);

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
