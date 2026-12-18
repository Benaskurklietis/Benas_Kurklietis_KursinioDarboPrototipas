using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    // Kai main menu atidarytas, rodom pele
    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    // Kai paspaudziam start game, laika atpauzinam ir pakeiciam dabartine scena i MainScene
    public void StartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainScene", LoadSceneMode.Single);
    }
    // Kai paspaudziam quit game, jei esam unity editor, sustabdom play mode, jei ne, uzdarom zaidima
    public void QuitGame()
    {
    #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
    #else
            Application.Quit();
    #endif
    }
}
