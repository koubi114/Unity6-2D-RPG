using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 处决（Finisher）：只在目标处于衰竭期可用。
/// 按 Z 消耗目标剩余银行，按额外加成立即结算 —— 把「攒着的炸弹」提前引爆。
/// </summary>
public class Player_Finisher : MonoBehaviour
{
    [Header("Finisher")]
    [SerializeField] private float searchRadius = 2.8f;
    [SerializeField] private float bonusMultiplier = 1.25f;
    [SerializeField] private float cooldown = .5f;

    private InputAction finisherAction;
    private float lastUseTime = -99f;

    private void Awake()
    {
        finisherAction = new InputAction("Finisher", InputActionType.Button);
        finisherAction.AddBinding("<Keyboard>/z");
        finisherAction.AddBinding("<Mouse>/middleButton");
    }

    private void OnEnable()
    {
        finisherAction.performed += OnFinisherPressed;
        finisherAction.Enable();
    }

    private void OnDisable()
    {
        finisherAction.performed -= OnFinisherPressed;
        finisherAction.Disable();
    }

    private void OnFinisherPressed(InputAction.CallbackContext ctx) => TryFinish();

    public void TryFinish()
    {
        if (Time.time - lastUseTime < cooldown)
            return;

        Entity_Poise target = FindExhaustedTarget();
        if (target == null)
            return;

        if (target.ExecuteFinisher(bonusMultiplier))
            lastUseTime = Time.time;
    }

    private Entity_Poise FindExhaustedTarget()
    {
        Entity_Poise best = null;
        float bestDistance = float.MaxValue;

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, searchRadius);

        foreach (var hit in hits)
        {
            Entity_Poise poise = hit.GetComponent<Entity_Poise>();
            if (poise == null || poise.IsPlayer || poise.IsExhausted == false)
                continue;

            float distance = Vector2.Distance(transform.position, hit.transform.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = poise;
            }
        }

        return best;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, .85f, .2f, .5f);
        Gizmos.DrawWireSphere(transform.position, searchRadius);
    }
}
