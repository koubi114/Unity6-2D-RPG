using UnityEngine;

public class LevelManager : MonoBehaviour
{
    [SerializeField] private string musicGroupName;

    private void Start()
    {
        // 直接打开某个关卡（没有经过带 AudioManager 的场景）时 instance 为空，不能直接解引用
        if (AudioManager.instance == null)
            return;

        AudioManager.instance.StartBGM(musicGroupName);
    }
}
