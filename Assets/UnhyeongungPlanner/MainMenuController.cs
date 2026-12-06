
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using Unhyeongung.Tycoon;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject controlsPanel;

    private bool isLoading;
    private TMP_Text continueLabel;

    private void Start()
    {
        if (controlsPanel != null)
            controlsPanel.SetActive(false);
        if (TycoonSaveFile.Exists) AddContinueButton();
    }

    public void StartGame()
    {
        if (isLoading) return;
        TycoonSaveFile.Pending = null;
        BeginLoading();
    }

    private void AddContinueButton()
    {
        var start = GameObject.Find("StartButton").transform;
        var button = new GameObject("ContinueButton", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)button.transform;
        rect.SetParent(start.parent, false);
        rect.SetSiblingIndex(start.GetSiblingIndex() + 1);
        rect.anchorMin = new Vector2(.395f, .523f);
        rect.anchorMax = new Vector2(.605f, .58f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = button.GetComponent<Image>();
        image.color = new Color(.12f, .22f, .19f, .94f);
        button.GetComponent<Button>().targetGraphic = image;
        button.GetComponent<Button>().onClick.AddListener(ContinueGame);
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        continueLabel = label.GetComponent<TextMeshProUGUI>();
        var source = start.parent.GetComponentInChildren<TMP_Text>(true);
        if (source != null) continueLabel.font = source.font;
        var bounds = continueLabel.rectTransform;
        bounds.SetParent(rect, false);
        bounds.anchorMin = Vector2.zero; bounds.anchorMax = Vector2.one;
        bounds.offsetMin = bounds.offsetMax = Vector2.zero;
        continueLabel.raycastTarget = false;
        continueLabel.enableAutoSizing = true;
        continueLabel.fontSizeMin = 16; continueLabel.fontSizeMax = 32;
        continueLabel.alignment = TextAlignmentOptions.Center;
        continueLabel.text = string.IsNullOrEmpty(TycoonSaveFile.Notice) ? "이어하기" : TycoonSaveFile.Notice;
        TycoonSaveFile.Notice = null;
    }

    private void ContinueGame()
    {
        if (isLoading) return;
        if (!TycoonSaveFile.TryRead(out var game, out var message))
        {
            continueLabel.text = message;
            return;
        }
        TycoonSaveFile.Pending = game;
        BeginLoading();
    }

    private void BeginLoading()
    {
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
