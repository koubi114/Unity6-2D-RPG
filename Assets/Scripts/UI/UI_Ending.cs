using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 通关结算界面：显示本次存档的成长数据，并把玩家送回主菜单。
/// 由 Ending 场景的 Canvas 持有；按钮在 Awake 里挂事件，不依赖场景里的持久监听。
/// </summary>
public class UI_Ending : MonoBehaviour
{
    [SerializeField] private TMP_Text statsText;
    [SerializeField] private Button backButton;
    [SerializeField] private UI_FadeScreen fadeScreen;

    private bool leaving;

    private void Awake()
    {
        if (backButton != null)
            backButton.onClick.AddListener(ReturnToMainMenu);
    }

    private void Start()
    {
        if (fadeScreen != null)
            fadeScreen.DoFadeIn(1.2f);

        if (AudioManager.instance != null)
            AudioManager.instance.StartBGM("playlist_mainMenu");

        StartCoroutine(FillStatsCo());
    }

    /// <summary>存档是 SaveManager 在第一帧之后才异步读进来的，这里等它读完再填表。</summary>
    private IEnumerator FillStatsCo()
    {
        float timeout = 3f;

        while (timeout > 0f && (SaveManager.instance == null || SaveManager.instance.GetGameData() == null))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (statsText != null)
            statsText.text = BuildStats();
    }

    private void Update()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            ReturnToMainMenu();
    }

    public void ReturnToMainMenu()
    {
        if (leaving)
            return;

        leaving = true;

        if (AudioManager.instance != null)
            AudioManager.instance.PlayGlobalSFX("button_click");

        if (GameManager.instance != null)
            GameManager.instance.ChangeScene("MainMenu", RespawnType.NonSpecific);
        else
            SceneManager.LoadScene("MainMenu"); // 直接打开 Ending 调试时兜底
    }

    private string BuildStats()
    {
        var data = SaveManager.instance != null ? SaveManager.instance.GetGameData() : null;

        if (data == null)
            return "旅程结束";

        int skills = data.skillTreeUI != null ? data.skillTreeUI.Values.Count(v => v) : 0;
        int quests = data.completedQuests != null ? data.completedQuests.Values.Count(v => v) : 0;

        return $"最终等级　Lv {Mathf.Max(1, data.playerLevel)}\n" +
               $"技能点　{data.skillPoints}　　金币　{data.gold}\n" +
               $"已解锁技能　{skills}　　完成任务　{quests}";
    }
}
