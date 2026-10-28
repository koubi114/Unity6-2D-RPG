using TMPro;
using UnityEngine;

/// <summary>
/// 主菜单显示当前存档摘要：等级 / 经验 / 金币。
/// 直接读加密存档文件（和 SaveManager 同一个 FileDataHandler 配置）。
/// </summary>
public class UI_SaveSummary : MonoBehaviour
{
    [SerializeField] private string fileName = "unityalexdev.json";
    [SerializeField] private bool encrypted = true;

    private void Start()
    {
        var data = new FileDataHandler(Application.persistentDataPath, fileName, encrypted).LoadData();

        string text = data == null
            ? "新冒险  ·  Lv 1"
            : $"Lv {Mathf.Max(1, data.playerLevel)}    XP {data.playerXp}/{data.playerXpToNext}    金币 {data.gold}";

        var canvas = FindAnyObjectByType<Canvas>();
        var go = new GameObject("SaveSummary");

        go.transform.SetParent(canvas != null ? canvas.transform : transform, false);

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 26;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.color = new Color(1f, .92f, .75f);
        tmp.raycastTarget = false;

        var rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(40, -40);
        rt.sizeDelta = new Vector2(700, 40);

        Debug.Log($"[MENU] save summary: {text}");
    }
}
