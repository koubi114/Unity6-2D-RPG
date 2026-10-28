using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum PopStyle { Normal, Break, Settlement, Block, Perfect, PlayerBreak }

/// <summary>
/// 战斗 HUD：运行时自建 Canvas，不依赖 Canvas 预制体。
/// · 玩家：左下角韧性条 + 待结算预览条 + 当前破韧倍率
/// · 怪物：头顶韧性条（长度按 maxPoise 缩放）+ 待结算预览条
/// · 飘字：普通伤害白字，破韧/结算金色大字 + 描边
/// </summary>
public class CombatHUD : MonoBehaviour
{
    private static CombatHUD instance;
    private static readonly List<Entity_Poise> poiseSources = new List<Entity_Poise>();

    private Canvas canvas;
    private RectTransform root;

    private Entity_Poise playerPoise;
    private Entity_Guard playerGuard;
    private BarWidget playerBar;
    private TextMeshProUGUI playerLabel;
    private TextMeshProUGUI levelLabel;
    private BarWidget levelBar;
    private UI_SkillTree skillTree;

    private class BarWidget
    {
        public RectTransform rect;
        public Image poiseFill;
        public Image bankFill;
        public Image poiseBg;
        public float width;
    }

    private class EnemyWidget
    {
        public Entity_Poise poise;
        public BarWidget bar;
    }

    private readonly List<EnemyWidget> enemies = new List<EnemyWidget>();
    private readonly Dictionary<Entity_Poise, EnemyWidget> lookup = new Dictionary<Entity_Poise, EnemyWidget>();

    private class Pop
    {
        public TextMeshProUGUI text;
        public Vector3 worldPos;
        public float life;
        public float duration;
        public float rise;
        public float scale;
    }

    private readonly List<Pop> pops = new List<Pop>();

    // 像素结算数字（只显示数字 + 感叹号）
    private class PixelPop
    {
        public Image image;
        public Sprite sprite;
        public Texture2D texture;
        public Vector3 worldPos;
        public float life;
        public float duration;
        public float rise;
    }

    private readonly List<PixelPop> pixelPops = new List<PixelPop>();

    // ---------------------------------------------------------------- lifecycle

    public static void Register(Entity_Poise poise)
    {
        if (poise == null || poiseSources.Contains(poise)) return;

        poiseSources.Add(poise);
        EnsureInstance();

        if (poise.IsPlayer)
            instance.playerPoise = poise;
        else
            instance.CreateEnemyWidget(poise);
    }

    public static void Unregister(Entity_Poise poise)
    {
        if (poise == null) return;
        poiseSources.Remove(poise);

        if (instance == null) return;

        if (instance.lookup.TryGetValue(poise, out var widget))
        {
            if (widget.bar.rect != null) Destroy(widget.bar.rect.gameObject);
            instance.lookup.Remove(poise);
            instance.enemies.Remove(widget);
        }
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;

        var go = new GameObject("~CombatHUD");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CombatHUD>();
        instance.Build();
    }

    public static void PopText(Vector3 worldPos, string content, PopStyle style)
    {
        EnsureInstance();
        instance.SpawnPop(worldPos, content, style);
    }

    /// <summary>全屏闪光（升级 / 强力事件用），自动淡出。</summary>
    public static void FlashScreen(Color color, float duration = .3f)    {
        EnsureInstance();
        instance.StartCoroutine(instance.FlashScreenCo(color, duration));
    }

    /// <summary>衰竭结算：像素数字 + 感叹号，不显示任何文字。</summary>
    public static void PopPixelNumber(Vector3 worldPos, float damage)
    {
        EnsureInstance();
        instance.SpawnPixelPop(worldPos, Mathf.Max(0, Mathf.RoundToInt(damage)) + "!");
    }

    private Image screenFlash;

    private System.Collections.IEnumerator FlashScreenCo(Color color, float duration)
    {
        if (screenFlash == null)
        {
            var rt = NewRect("ScreenFlash", root);
            screenFlash = rt.gameObject.AddComponent<Image>();
            screenFlash.raycastTarget = false;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        screenFlash.gameObject.SetActive(true);

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = color;
            c.a = color.a * (1f - t / duration);
            screenFlash.color = c;
            yield return null;
        }

        screenFlash.gameObject.SetActive(false);
    }

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        gameObject.AddComponent<GraphicRaycaster>();

        root = GetComponent<RectTransform>();
        if (root == null)
        {
            var rt = gameObject.AddComponent<RectTransform>();
            root = rt;
        }

        BuildPlayerBar();
    }

    private void BuildPlayerBar()
    {
        var holder = NewRect("PlayerPoise", root);
        holder.anchorMin = new Vector2(0, 1);
        holder.anchorMax = new Vector2(0, 1);
        holder.pivot = new Vector2(0, 1);
        holder.anchoredPosition = new Vector2(35, -80);
        holder.sizeDelta = new Vector2(320, 34);

        playerBar = CreateBar(holder, 320f, new Color(.35f, .18f, .05f), new Color(.95f, .62f, .18f));
        playerLabel = NewText("PlayerPoiseLabel", holder, 16, TextAlignmentOptions.TopLeft);
        playerLabel.rectTransform.anchorMin = new Vector2(0, 1);
        playerLabel.rectTransform.anchorMax = new Vector2(0, 1);
        playerLabel.rectTransform.pivot = new Vector2(0, 1);
        playerLabel.rectTransform.anchoredPosition = new Vector2(0, -10);
        playerLabel.rectTransform.sizeDelta = new Vector2(320, 20);
        playerLabel.text = "韧性";

        // 等级 / 经验（在韧性条上方）
        levelLabel = NewText("LevelLabel", root, 17, TextAlignmentOptions.TopLeft);
        levelLabel.rectTransform.anchorMin = new Vector2(0, 1);
        levelLabel.rectTransform.anchorMax = new Vector2(0, 1);
        levelLabel.rectTransform.pivot = new Vector2(0, 1);
        levelLabel.rectTransform.anchoredPosition = new Vector2(35, -40);
        levelLabel.rectTransform.sizeDelta = new Vector2(320, 22);
        levelLabel.text = "Lv 1";

        levelBar = CreateBar(root, 320f, new Color(.12f, .12f, .16f), new Color(.45f, .85f, .95f));
        levelBar.rect.anchorMin = new Vector2(0, 1);
        levelBar.rect.anchorMax = new Vector2(0, 1);
        levelBar.rect.pivot = new Vector2(0, 1);
        levelBar.rect.anchoredPosition = new Vector2(35, -64);
        levelBar.poiseFill.fillAmount = 0f;
    }

    private void CreateEnemyWidget(Entity_Poise poise)
    {
        var holder = NewRect("EnemyPoise", root);
        holder.anchorMin = Vector2.zero;
        holder.anchorMax = Vector2.zero;
        holder.pivot = new Vector2(.5f, 0f);
        holder.sizeDelta = new Vector2(10, 16);

        float width = Mathf.Clamp(30f + poise.MaxPoise * .35f, 40f, 110f);
        var bar = CreateBar(holder, width, new Color(.4f, .1f, .1f), new Color(.9f, .35f, .3f), true);
        bar.rect.sizeDelta = new Vector2(width, 16);

        var widget = new EnemyWidget { poise = poise, bar = bar };
        enemies.Add(widget);
        lookup[poise] = widget;
    }

    /// 返回的 rect 就是 poise 条容器（高度 5），bank 条在其下方
    private BarWidget CreateBar(RectTransform holder, float width, Color bgColor, Color fillColor, bool centered = false)
    {
        float left = centered ? -width * .5f : 0f;

        var bg = NewRect("Bg", holder);
        bg.anchorMin = new Vector2(0, 1);
        bg.anchorMax = new Vector2(0, 1);
        bg.pivot = new Vector2(0, 1);
        bg.anchoredPosition = new Vector2(left, 0);
        bg.sizeDelta = new Vector2(width, 6);
        var bgImage = bg.gameObject.AddComponent<Image>();
        bgImage.color = new Color(0, 0, 0, .65f);
        bgImage.raycastTarget = false;

        var fill = NewRect("Fill", bg);
        fill.anchorMin = new Vector2(0, 0);
        fill.anchorMax = new Vector2(0, 1);
        fill.pivot = new Vector2(0, .5f);
        fill.anchoredPosition = Vector2.zero;
        fill.sizeDelta = new Vector2(width, 0);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = fillColor;
        fillImage.raycastTarget = false;

        var bank = NewRect("Bank", holder);
        bank.anchorMin = new Vector2(0, 1);
        bank.anchorMax = new Vector2(0, 1);
        bank.pivot = new Vector2(0, 1);
        bank.anchoredPosition = new Vector2(left, -7);
        bank.sizeDelta = new Vector2(0, 4);
        var bankImage = bank.gameObject.AddComponent<Image>();
        bankImage.color = new Color(.65f, .06f, .06f, .95f);
        bankImage.raycastTarget = false;

        return new BarWidget { rect = holder, poiseFill = fillImage, bankFill = bankImage, poiseBg = bgImage, width = width };
    }

    private RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    private TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions align)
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
        UpdatePlayerBar();
        UpdateEnemyBars();
        UpdatePops();
        UpdatePixelPops();
        UpdateLevelBar();
    }

    // ------------------------------------------------------- pixel settlement

    private void SpawnPixelPop(Vector3 worldPos, string content)
    {
        const int pixelScale = 8;
        Texture2D texture = CreatePixelNumberTexture(content);
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(.5f, .5f), 1f);

        var rect = NewRect("PixelSettlement", root);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(texture.width * pixelScale, texture.height * pixelScale);

        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;

        pixelPops.Add(new PixelPop
        {
            image = image,
            sprite = sprite,
            texture = texture,
            worldPos = worldPos,
            life = 0,
            duration = 1.35f,
            rise = 105f
        });
    }

    private static Texture2D CreatePixelNumberTexture(string content)
    {
        const int glyphWidth = 5;
        const int glyphHeight = 7;
        const int glyphGap = 1;
        const int outline = 1;

        int cellWidth = glyphWidth + glyphGap;
        int width = content.Length * cellWidth + outline * 2;
        int height = glyphHeight + outline * 2;

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        var clear = new Color32(0, 0, 0, 0);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, y, clear);

        bool[,] mask = new bool[width, height];

        for (int i = 0; i < content.Length; i++)
        {
            string[] glyph = GetPixelGlyph(content[i]);
            int originX = outline + i * cellWidth;

            for (int row = 0; row < glyphHeight; row++)
            {
                for (int col = 0; col < glyphWidth; col++)
                {
                    if (glyph[row][col] != '1') continue;
                    mask[originX + col, outline + (glyphHeight - 1 - row)] = true;
                }
            }
        }

        // 描边
        var shadow = new Color32(40, 18, 4, 255);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (mask[x, y]) continue;

                bool near = false;
                for (int oy = -outline; oy <= outline && !near; oy++)
                {
                    for (int ox = -outline; ox <= outline; ox++)
                    {
                        int nx = x + ox;
                        int ny = y + oy;
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                        if (!mask[nx, ny]) continue;
                        near = true;
                        break;
                    }
                }

                if (near)
                    texture.SetPixel(x, y, shadow);
            }
        }

        // 主体：上白下金
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!mask[x, y]) continue;
                bool top = y > height * .55f;
                texture.SetPixel(x, y, top ? new Color32(255, 248, 186, 255) : new Color32(255, 186, 44, 255));
            }
        }

        texture.Apply();
        return texture;
    }

    private static string[] GetPixelGlyph(char value)
    {
        switch (value)
        {
            case '0': return new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" };
            case '1': return new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" };
            case '2': return new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" };
            case '3': return new[] { "11110", "00001", "00001", "01110", "00001", "00001", "11110" };
            case '4': return new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" };
            case '5': return new[] { "11111", "10000", "10000", "11110", "00001", "00001", "11110" };
            case '6': return new[] { "01110", "10000", "10000", "11110", "10001", "10001", "01110" };
            case '7': return new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" };
            case '8': return new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" };
            case '9': return new[] { "01110", "10001", "10001", "01111", "00001", "00001", "01110" };
            default: return new[] { "00100", "00100", "00100", "00100", "00100", "00000", "00100" };   // '!'
        }
    }

    private void UpdatePixelPops()
    {
        Camera cam = Camera.main;

        for (int i = pixelPops.Count - 1; i >= 0; i--)
        {
            var pop = pixelPops[i];
            pop.life += Time.unscaledDeltaTime;
            float t = pop.life / pop.duration;

            if (t >= 1f || pop.image == null)
            {
                DestroyPixelPop(pop);
                pixelPops.RemoveAt(i);
                continue;
            }

            if (cam == null) continue;

            Vector3 screen = cam.WorldToScreenPoint(pop.worldPos);
            screen.y += pop.rise * Mathf.Sqrt(t);
            pop.image.rectTransform.position = screen;

            float bounce = 1f + Mathf.Sin(Mathf.Clamp01(t * 4f) * Mathf.PI * .5f) * .3f;
            pop.image.rectTransform.localScale = Vector3.one * bounce;

            Color color = pop.image.color;
            color.a = t < .72f ? 1f : 1f - (t - .72f) / .28f;
            pop.image.color = color;
        }
    }

    private static void DestroyPixelPop(PixelPop pop)
    {
        if (pop.image != null) Destroy(pop.image.gameObject);
        if (pop.sprite != null) Destroy(pop.sprite);
        if (pop.texture != null) Destroy(pop.texture);
    }

    private void UpdateLevelBar()
    {
        if (levelLabel == null || levelBar == null)
            return;

        var xp = Player.instance != null ? Player.instance.GetComponent<Player_Experience>() : null;

        if (xp == null)
        {
            levelLabel.text = string.Empty;
            levelBar.poiseFill.fillAmount = 0f;
            return;
        }

        if (skillTree == null)
            skillTree = FindAnyObjectByType<UI_SkillTree>(FindObjectsInactive.Include);

        string points = skillTree != null ? $"    SP {skillTree.SkillPoints}" : string.Empty;

        levelLabel.text = $"Lv {xp.Level}    XP {xp.CurrentXp}/{xp.XpToNext}{points}";
        levelBar.poiseFill.fillAmount = xp.Progress;
    }

    private void UpdatePlayerBar()
    {
        if (playerBar == null)
            return;

        bool alive = playerPoise != null;
        playerBar.rect.gameObject.SetActive(alive);
        if (!alive) return;

        float poise01 = playerPoise.PoiseNormalized;
        playerBar.poiseFill.rectTransform.sizeDelta = new Vector2(playerBar.width * poise01, 0);
        playerBar.poiseFill.color = Color.Lerp(new Color(.95f, .25f, .2f), new Color(.95f, .7f, .2f), poise01);

        float bank01 = playerPoise.BankNormalized;
        playerBar.bankFill.rectTransform.sizeDelta = new Vector2(playerBar.width * bank01, 4);
        playerBar.bankFill.enabled = bank01 > .001f;

        string stateText = "韧性 " + Mathf.RoundToInt(playerPoise.CurrentPoise) + " / " + Mathf.RoundToInt(playerPoise.MaxPoise);
        if (playerPoise.State == PoiseState.Immune)
            stateText += "   免疫中";

        if (playerGuard == null)
            playerGuard = playerPoise.GetComponent<Entity_Guard>();

        string breakText = playerGuard != null
            ? "破韧加成 +" + playerGuard.MultiplierBonus.ToString("0.00")
            : "破韧 \u00d72.00";

        playerLabel.text = stateText + "    " + breakText;
        playerLabel.color = playerPoise.IsImmune
            ? new Color(.55f, .85f, 1f)
            : new Color(.92f, .9f, .85f);
    }

    private void UpdateEnemyBars()
    {
        Camera cam = Camera.main;

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var widget = enemies[i];
            if (widget.poise == null)
            {
                if (widget.bar.rect != null) Destroy(widget.bar.rect.gameObject);
                enemies.RemoveAt(i);
                continue;
            }

            bool show = widget.poise.PoiseNormalized < .999f || widget.poise.IsExhausted;
            if (widget.poise.CurrentPoise <= 0 && !widget.poise.IsExhausted) show = true;

            widget.bar.rect.gameObject.SetActive(show);
            if (!show) continue;

            if (cam == null) continue;

            Vector3 screen = cam.WorldToScreenPoint(widget.poise.transform.position + Vector3.up * 1.15f);
            if (screen.z < 0)
            {
                widget.bar.rect.gameObject.SetActive(false);
                continue;
            }

            widget.bar.rect.position = screen;

            float fill01 = widget.poise.IsExhausted
                ? widget.poise.ExhaustionNormalized
                : widget.poise.PoiseNormalized;
            widget.bar.poiseFill.rectTransform.sizeDelta = new Vector2(widget.bar.width * fill01, 0);

            if (widget.poise.IsExhausted)
                widget.bar.poiseFill.color = new Color(.55f, .9f, 1f);
            else
                widget.bar.poiseFill.color = Color.Lerp(new Color(.95f, .3f, .25f), new Color(.9f, .72f, .25f), fill01);

            float bank01 = widget.poise.BankNormalized;
            widget.bar.bankFill.rectTransform.sizeDelta = new Vector2(widget.bar.width * bank01, 4);
            widget.bar.bankFill.enabled = bank01 > .001f;
            widget.bar.poiseBg.color = widget.poise.IsExhausted
                ? new Color(.08f, .2f, .3f, .85f)
                : new Color(0, 0, 0, .65f);
        }
    }

    // ---------------------------------------------------------------- pops

    private void SpawnPop(Vector3 worldPos, string content, PopStyle style)
    {
        float size = 30f;
        float duration = .9f;
        float rise = 70f;
        float scale = 1f;
        Color color = Color.white;
        bool outline = false;

        switch (style)
        {
            case PopStyle.Normal:
                size = 30f; duration = .75f; rise = 60f; color = new Color(1f, .97f, .92f);
                break;
            case PopStyle.Break:
                size = 40f; duration = 1.1f; rise = 80f; scale = 1.1f; color = new Color(1f, .8f, .25f); outline = true;
                break;
            case PopStyle.Settlement:
                size = 74f; duration = 1.5f; rise = 110f; scale = 1.25f; color = new Color(1f, .82f, .2f); outline = true;
                break;
            case PopStyle.Block:
                size = 26f; duration = .6f; rise = 50f; color = new Color(.65f, .85f, 1f);
                break;
            case PopStyle.Perfect:
                size = 34f; duration = .9f; rise = 70f; color = new Color(1f, .95f, .6f); outline = true;
                break;
            case PopStyle.PlayerBreak:
                size = 34f; duration = 1f; rise = 70f; color = new Color(1f, .4f, .35f); outline = true;
                break;
        }

        var tmp = NewText("Pop", root, size, TextAlignmentOptions.Center);
        tmp.rectTransform.anchorMin = Vector2.zero;
        tmp.rectTransform.anchorMax = Vector2.zero;
        tmp.rectTransform.pivot = new Vector2(.5f, .5f);
        tmp.rectTransform.sizeDelta = new Vector2(420, 120);
        tmp.text = content;
        tmp.color = color;
        tmp.fontStyle = FontStyles.Bold;

        if (outline)
        {
            tmp.outlineWidth = .22f;
            tmp.outlineColor = new Color(0, 0, 0, .85f);
        }

        pops.Add(new Pop
        {
            text = tmp,
            worldPos = worldPos,
            life = 0,
            duration = duration,
            rise = rise,
            scale = scale
        });
    }

    private void UpdatePops()
    {
        Camera cam = Camera.main;

        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var pop = pops[i];
            pop.life += Time.unscaledDeltaTime;

            float t = pop.life / pop.duration;
            if (t >= 1f || pop.text == null)
            {
                if (pop.text != null) Destroy(pop.text.gameObject);
                pops.RemoveAt(i);
                continue;
            }

            if (cam == null) continue;

            Vector3 screen = cam.WorldToScreenPoint(pop.worldPos);
            screen.y += pop.rise * Mathf.Sqrt(t);
            pop.text.rectTransform.position = screen;

            float popScale = 1f + Mathf.Sin(Mathf.Clamp01(t * 4f) * Mathf.PI * .5f) * .25f;
            pop.text.rectTransform.localScale = Vector3.one * pop.scale * popScale;

            Color c = pop.text.color;
            c.a = t < .7f ? 1f : 1f - (t - .7f) / .3f;
            pop.text.color = c;
        }
    }
}
