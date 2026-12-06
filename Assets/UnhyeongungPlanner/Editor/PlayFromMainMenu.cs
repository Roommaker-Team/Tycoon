
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PlayFromMainMenu
{
    static PlayFromMainMenu()
    {
        SceneAsset mainMenu = AssetDatabase.LoadAssetAtPath<SceneAsset>(
            "Assets/UnhyeongungPlanner/Scenes/MainMenu.unity"
        );

        if (mainMenu != null)
        {
            EditorSceneManager.playModeStartScene = mainMenu;
        }
        else
        {
            Debug.LogWarning("MainMenu scene not found.");
        }
    }
}
