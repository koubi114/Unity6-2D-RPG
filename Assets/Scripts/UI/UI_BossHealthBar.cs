using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Boss 专属血条：屏幕顶部独立 Canvas（sortingOrder 高于普通 HUD），
/// 只认带 <see cref="Enemy_EliteCombat.IsBoss"/> 的敌人，玩家靠近才淡入。
/// 二阶段狂暴（<see cref="Enemy_EliteCombat.IsEnraged"/>）后血条转亮红并持续脉冲，
/// 右侧出现「狂暴」标、狂暴阈值处留一道刻度线。
/// </summary>
public class UI_BossHealthBar : MonoBehaviour
{
    private const int CanvasOrder = 700;
    private const float ShowDistance = 34f;
    private const float BarWidth = 980f;

    private static UI_BossHealthBar instance;

    private Canvas canvas;
    private CanvasGroup group;
    private RectTransform root;

    private Image frame;
    private Image fill;
    private Image ghost;
    private Image rageGlow;
    private Image thresholdTick;
    private Image poiseFill;
    private Image poiseBg;
    private TMP_Text nameLabel;
    private TMP_Text hpHint;
    private TMP_Text rageLabel;

    private Entity_Health health;
    private Enemy_EliteCombat elite;
    private Entity_Poise poise;

    private float displayRatio = 1f;
    private float ghostRatio = 1f;
    private float targetAlpha;
    private float deathHold;
    private bool raging;

    public static UI_BossHealthBar Instance => instance;

    public bool IsVisible => group != null && group.alpha > .5f;
    public bool IsRaging => raging;
    public Entity_Health BossHealth => health;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
        Rebind();
    }

    public static void Ensure()
    {
        if (instance != null) return;

        var go = new GameObject("~BossHealthBar", typeof(RectTransform));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UI_BossHealthBar>();
        instance.Build();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => Rebind();

    /// <summary>换场景后重新找 Boss；没有 Boss 的场景就一直隐藏。</summary>
    public static void Rebind()
    {
        Ensure();
        instance.Bind(null, null);
    }

    /// <summary>绑定一个 Boss；传 null 表示不显示。</summary>
    public void Bind(Entity_Health bossHealth, Enemy_EliteCombat bossElite)
    {
        if (bossHealth == null && bossElite == null)
        {
            foreach (var candidate in FindObjectsByType<Enemy_EliteCombat>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (candidate == null || candidate.IsBoss == false) continue;

                bossElite = candidate;
                bossHealth = candidate.GetComponent<Entity_Health>();
                break;
            }
        }

        health = bossHealth;
        elite = bossElite;
        poise = elite != null ? elite.GetComponent<Entity_Poise>() : null;

        deathHold = 0f;
        displayRatio = health != null ? Mathf.Clamp01(health.GetHealthPercent()) : 1f;
        ghostRatio = displayRatio;

        if (health == null)
            targetAlpha = 0f;

        if (nameLabel != null && elite != null)
            nameLabel.text = DisplayName(elite.gameObject.name);
    }

    private static string DisplayName(string objectName)
    {
        const string prefix = "Enemy_Elite - ";
        string clean = objectName.StartsWith(prefix) ? objectName.Substring(prefix.Length) : objectName;
        return clean.Replace("Bone Sovereign", "骸骨君主　BONE SOVEREIGN")
                    .Replace("Bone Warden", "骨卫　BONE WARDEN")
                    .Replace("Bone Sentinel", "骨哨兵　BONE SENTINEL");
    }

    // ---------------------------------------------------------------- build

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasOrder;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        root = GetComponent<RectTransform>();

        if (root == null)
            root = gameObject.AddComponent<RectTransform>();

        root.anchorMin = root.anchorMax = new Vector2(.5f, 1f);
        root.pivot = new Vector2(.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -40f);
        root.sizeDelta = new Vector2(BarWidth + 40f, 96f);

        // 狂暴时在血条外围呼吸的红色光晕
        rageGlow = NewImage("RageGlow", root, new Color(1f, .22f, .12f, 0f));
        rageGlow.rectTransform.anchorMin = rageGlow.rectTransform.anchorMax = new Vector2(.5f, 1f);
        rageGlow.rectTransform.pivot = new Vector2(.5f, 1f);
        rageGlow.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        rageGlow.rectTransform.sizeDelta = new Vector2(BarWidth + 32f, 44f);

        nameLabel = NewText("BossName", root, 22f, TextAlignmentOptions.Center);
        nameLabel.rectTransform.anchorMin = nameLabel.rectTransform.anchorMax = new Vector2(.5f, 1f);
        nameLabel.rectTransform.pivot = new Vector2(.5f, 1f);
        nameLabel.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        nameLabel.rectTransform.sizeDelta = new Vector2(BarWidth, 28f);
        nameLabel.color = new Color(.82f, .78f, .70f);
        nameLabel.text = "";

        rageLabel = NewText("RageLabel", root, 20f, TextAlignmentOptions.Right);
        rageLabel.rectTransform.anchorMin = rageLabel.rectTransform.anchorMax = new Vector2(.5f, 1f);
        rageLabel.rectTransform.pivot = new Vector2(1f, 1f);
        rageLabel.rectTransform.anchoredPosition = new Vector2(BarWidth * .5f, 0f);
        rageLabel.rectTransform.sizeDelta = new Vector2(160f, 28f);
        rageLabel.color = new Color(1f, .35f, .25f, 0f);
        rageLabel.text = "狂　暴";

        hpHint = NewText("HpHint", root, 14f, TextAlignmentOptions.Right);
        hpHint.rectTransform.anchorMin = hpHint.rectTransform.anchorMax = new Vector2(.5f, 1f);
        hpHint.rectTransform.pivot = new Vector2(1f, 1f);
        hpHint.rectTransform.anchoredPosition = new Vector2(BarWidth * .5f, -78f);
        hpHint.rectTransform.sizeDelta = new Vector2(200f, 18f);
        hpHint.color = new Color(.55f, .50f, .45f);

        // 外框
        frame = NewImage("Frame", root, new Color(.34f, .11f, .11f, .96f));
        frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = new Vector2(.5f, 1f);
        frame.rectTransform.pivot = new Vector2(.5f, 1f);
        frame.rectTransform.anchoredPosition = new Vector2(0f, -32f);
        frame.rectTransform.sizeDelta = new Vector2(BarWidth + 6f, 30f);

        var bg = NewImage("Bg", frame.rectTransform, new Color(.04f, .035f, .05f, .92f));
        bg.rectTransform.anchorMin = Vector2.zero;
        bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = new Vector2(3f, 3f);
        bg.rectTransform.offsetMax = new Vector2(-3f, -3f);

        // 掉血拖影（白），比实际血量掉得慢
        ghost = NewImage("Ghost", bg.rectTransform, new Color(.95f, .85f, .72f, .40f));
        ghost.rectTransform.anchorMin = new Vector2(0f, 0f);
        ghost.rectTransform.anchorMax = new Vector2(0f, 1f);
        ghost.rectTransform.pivot = new Vector2(0f, .5f);
        ghost.rectTransform.offsetMin = Vector2.zero;
        ghost.rectTransform.offsetMax = Vector2.zero;

        fill = NewImage("Fill", bg.rectTransform, new Color(.62f, .12f, .12f, 1f));
        fill.rectTransform.anchorMin = new Vector2(0f, 0f);
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.pivot = new Vector2(0f, .5f);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        // 狂暴阈值刻度
        thresholdTick = NewImage("Threshold", bg.rectTransform, new Color(1f, .55f, .35f, .55f));
        thresholdTick.rectTransform.anchorMin = new Vector2(.3f, 0f);
        thresholdTick.rectTransform.anchorMax = new Vector2(.3f, 1f);
        thresholdTick.rectTransform.pivot = new Vector2(.5f, .5f);
        thresholdTick.rectTransform.sizeDelta = new Vector2(2f, 0f);

        // 韧性细条
        poiseBg = NewImage("PoiseBg", root, new Color(0f, 0f, 0f, .55f));
        poiseBg.rectTransform.anchorMin = poiseBg.rectTransform.anchorMax = new Vector2(.5f, 1f);
        poiseBg.rectTransform.pivot = new Vector2(.5f, 1f);
        poiseBg.rectTransform.anchoredPosition = new Vector2(0f, -66f);
        poiseBg.rectTransform.sizeDelta = new Vector2(BarWidth + 6f, 7f);

        poiseFill = NewImage("PoiseFill", poiseBg.rectTransform, new Color(.86f, .72f, .34f, .9f));
        poiseFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        poiseFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        poiseFill.rectTransform.pivot = new Vector2(0f, .5f);
        poiseFill.rectTransform.offsetMin = Vector2.zero;
        poiseFill.rectTransform.offsetMax = Vector2.zero;
    }

    private Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);

        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    private TMP_Text NewText(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        tmp.text = "";

        return tmp;
    }

    // ---------------------------------------------------------------- update

    private void LateUpdate()
    {
        if (group == null) return;

        bool alive = health != null && health.isDead == false;
        bool near = alive && Player.instance != null &&
                    Vector2.Distance(Player.instance.transform.position, health.transform.position) <= ShowDistance;

        if (alive && near)
        {
            targetAlpha = 1f;
            deathHold = 0f;
        }
        else if (health != null && health.isDead)
        {
            // 死后让血条在空中停一下再淡出
            deathHold += Time.unscaledDeltaTime;
            targetAlpha = deathHold > 1.2f ? 0f : 1f;
            displayRatio = 0f;
        }
        else
        {
            targetAlpha = 0f;
        }

        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime * 4f);

        if (group.alpha <= .001f)
            return;

        raging = elite != null && elite.IsEnraged;

        float actual = health != null ? Mathf.Clamp01(health.GetHealthPercent()) : 1f;
        displayRatio = Mathf.MoveTowards(displayRatio, actual, Time.unscaledDeltaTime * 1.6f);
        ghostRatio = Mathf.MoveTowards(ghostRatio, displayRatio, Time.unscaledDeltaTime * .35f);

        fill.rectTransform.anchorMax = new Vector2(displayRatio, 1f);
        ghost.rectTransform.anchorMax = new Vector2(Mathf.Max(displayRatio, ghostRatio), 1f);

        UpdateRage();
        UpdatePoise();
        UpdateText(actual);
    }

    private void UpdateRage()
    {
        if (rageGlow == null) return;

        if (raging)
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * 5.2f) + 1f) * .5f;

            rageGlow.color = new Color(1f, .18f, .10f, Mathf.Lerp(.10f, .42f, pulse));
            fill.color = Color.Lerp(new Color(.80f, .10f, .08f), new Color(1f, .38f, .16f), pulse);

            // 血条随心跳轻微放大
            frame.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.012f, pulse);
            nameLabel.color = Color.Lerp(new Color(.82f, .78f, .70f), new Color(1f, .45f, .35f), pulse);
            rageLabel.color = new Color(1f, .35f, .25f, Mathf.Lerp(.45f, 1f, pulse));
            rageLabel.text = "狂　暴";
        }
        else
        {
            rageGlow.color = new Color(1f, .22f, .12f, 0f);
            fill.color = new Color(.62f, .12f, .12f, 1f);
            frame.rectTransform.localScale = Vector3.one;
            nameLabel.color = new Color(.82f, .78f, .70f);
            rageLabel.color = new Color(1f, .35f, .25f, 0f);
        }
    }

    private void UpdatePoise()
    {
        if (poiseBg == null) return;

        if (poise == null)
        {
            poiseBg.enabled = false;
            poiseFill.enabled = false;
            return;
        }

        poiseBg.enabled = true;
        poiseFill.enabled = true;

        float ratio = Mathf.Clamp01(poise.PoiseNormalized);
        poiseFill.rectTransform.anchorMax = new Vector2(ratio, 1f);

        // 衰竭期整条变蓝，和头顶血条的语言保持一致
        poiseFill.color = poise.IsExhausted
            ? new Color(.35f, .80f, .95f, .95f)
            : (raging ? new Color(1f, .55f, .30f, .95f) : new Color(.86f, .72f, .34f, .90f));
    }

    private void UpdateText(float actual)
    {
        if (hpHint != null && health != null)
        {
            float max = Mathf.Max(1f, health.GetMaxHealthSafe());
            hpHint.text = $"{Mathf.CeilToInt(actual * max)} / {Mathf.CeilToInt(max)}";
        }

        if (thresholdTick != null && elite != null)
        {
            float tick = Mathf.Clamp01(elite.EnrageHealthPercent);
            thresholdTick.rectTransform.anchorMin = new Vector2(tick, 0f);
            thresholdTick.rectTransform.anchorMax = new Vector2(tick, 1f);
        }
    }
}
