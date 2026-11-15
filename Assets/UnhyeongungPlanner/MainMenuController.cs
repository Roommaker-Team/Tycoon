
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject controlsPanel;

    // 게임 시작 시 조작 방법 창 숨기기
    private void Start()
    {
        if (controlsPanel != null)
        {
            controlsPanel.SetActive(false);
        }
    }

    // 게임 시작 버튼
    public void StartGame()
    {
        SceneManager.LoadScene("UnhyeongungPlanner");
    }

    // 조작 방법 창 열기
    public void OpenControls()
    {
        if (controlsPanel != null)
        {
            controlsPanel.SetActive(true);
        }
    }

    // 조작 방법 창 닫기
    public void CloseControls()
    {
        if (controlsPanel != null)
        {
            controlsPanel.SetActive(false);
        }
    }

    // 게임 종료 버튼
    public void QuitGame()
    {
        Debug.Log("게임 종료");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
