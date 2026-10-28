using System.Collections;
using UnityEngine;

/// <summary>顿帧：结算/破韧瞬间冻结画面，比任何特效都更「重」。</summary>
public static class HitStop
{
    private static Runner runner;
    private static Coroutine routine;
    private static float previousScale = 1f;

    public static void Trigger(float duration, float timeScale = 0f)
    {
        if (duration <= 0) return;

        if (runner == null)
        {
            var go = new GameObject("~HitStop");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        if (routine != null)
        {
            runner.StopCoroutine(routine);
            Time.timeScale = previousScale;
        }

        routine = runner.StartCoroutine(Run(duration, timeScale));
    }

    private static IEnumerator Run(float duration, float timeScale)
    {
        previousScale = Time.timeScale <= .001f ? 1f : Time.timeScale;
        Time.timeScale = timeScale;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = previousScale;
        routine = null;
    }

    private class Runner : MonoBehaviour { }
}

/// <summary>战斗表现层：顿帧、震屏、数字、音效的统一入口。</summary>
public static class CombatFeel
{
    public const string SfxBreak = "poise_break";
    public const string SfxSettle = "settlement_impact";
    public const string SfxBlock = "guard_block";
    public const string SfxParry = "guard_perfect";
    public const string SfxParryHeavy = "guard_perfect_heavy";

    public static void PoiseBreak(Entity_Poise poise, float multiplier)
    {
        Vector3 pos = poise.transform.position + Vector3.up * 1.1f;

        HitStop.Trigger(.08f, .05f);
        CameraShaker.Shake(.14f, .1f);
        PlaySfx(SfxBreak);
        CombatHUD.PopText(pos, "破韧  \u00d7" + multiplier.ToString("0.00"), PopStyle.Break);
    }

    public static void PlayerPoiseBreak(Entity_Poise poise, float damage)
    {
        Vector3 pos = poise.transform.position + Vector3.up * 1.2f;

        HitStop.Trigger(.09f, .05f);
        CameraShaker.Shake(.32f, .2f);
        PlaySfx(SfxBreak);
        CombatHUD.PopText(pos, "你被破韧  -" + Mathf.RoundToInt(damage), PopStyle.PlayerBreak);
    }

    public static void Settlement(Entity_Poise poise, float damage, float multiplier, bool capped, bool finisher)
    {
        Vector3 pos = poise.transform.position + Vector3.up * 1.1f;

        HitStop.Trigger(finisher ? .14f : .1f, .02f);
        CameraShaker.Shake(finisher ? .38f : .26f, .16f);
        PlaySfx(SfxSettle);

        string label = finisher ? "处决" : "结算";
        string text = label + "  " + Mathf.RoundToInt(damage);
        if (capped)
            text += "  (上限)";

        CombatHUD.PopText(pos, text, PopStyle.Settlement);
    }

    public static void Block(Vector3 position)
    {
        CameraShaker.Shake(.1f, .06f);
        PlaySfx(SfxBlock);
        CombatHUD.PopText(position + Vector3.up * .9f, "格挡", PopStyle.Block);
    }

    public static void PerfectBlock(Vector3 position, bool heavy = false)
    {
        if (heavy)
        {
            CameraShaker.Shake(.32f, .2f);
            PlaySfx(SfxParryHeavy);
            CombatHUD.PopText(position + Vector3.up * 1f, "完美格挡·重击", PopStyle.Perfect);
            return;
        }

        CameraShaker.Shake(.16f, .1f);
        PlaySfx(SfxParry);
        CombatHUD.PopText(position + Vector3.up * 1f, "完美格挡", PopStyle.Perfect);
    }

    public static void Number(Vector3 position, float damage)
    {
        if (damage <= 0) return;
        CombatHUD.PopText(position, Mathf.RoundToInt(damage).ToString(), PopStyle.Normal);
    }

    private static void PlaySfx(string name)
    {
        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX(name);
    }
}

/// <summary>极简震屏：不改 Cinemachine 配置，只做短促偏移。</summary>
[DefaultExecutionOrder(1000)]
public class CameraShaker : MonoBehaviour
{
    private static CameraShaker instance;

    private float trauma;
    private float decay = 1f;
    private Vector3 basePosition;

    public static void Shake(float strength, float duration)
    {
        if (Camera.main == null) return;

        if (instance == null)
        {
            instance = Camera.main.GetComponent<CameraShaker>();
            if (instance == null)
                instance = Camera.main.gameObject.AddComponent<CameraShaker>();
        }

        instance.trauma = Mathf.Max(instance.trauma, strength);
        instance.decay = strength / Mathf.Max(.01f, duration);
        instance.basePosition = instance.transform.position;
    }

    private void LateUpdate()
    {
        if (trauma <= 0)
            return;

        trauma = Mathf.Max(0, trauma - decay * Time.unscaledDeltaTime);

        Vector2 offset = Random.insideUnitCircle * trauma;
        transform.position = new Vector3(basePosition.x + offset.x, basePosition.y + offset.y, basePosition.z);

        if (trauma <= 0)
            transform.position = basePosition;
    }
}
