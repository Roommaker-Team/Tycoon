
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject controlsPanel;

    private bool isLoading;

    private void Start()
    {
        if (controlsPanel != null)
            controlsPanel.SetActive(false);
    }

    public void StartGame()
    {
        if (isLoading) return;

        if (!Application.CanStreamedLevelBeLoaded("LoadingScene"))
        {
            Debug.LogError("LoadingScene scene is not in the build scene list.");
            return;
        }

        isLoading = true;
        CloseControls();

        SceneManager.LoadScene("LoadingScene");
    }

    public void OpenControls()
    {
        if (!isLoading && controlsPanel != null)
            controlsPanel.SetActive(true);
    }

    public void CloseControls()
    {
        if (controlsPanel != null)
            controlsPanel.SetActive(false);
    }

    public void QuitGame()
    {
        if (isLoading) return;

        Debug.Log("게임 종료");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
