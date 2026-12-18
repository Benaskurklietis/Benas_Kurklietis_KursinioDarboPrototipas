// Šis kodas buvo sugeneruotas naudojant Codex.
// Užklausos esmė: sukurti skriptą valdyti žaidimo būsenas(menu, pauze, pralaimėjimas).
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.Scripting.APIUpdating;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;

#endif
[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
[MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp", sourceClassName: "PauseMenuManager")]
public class GameStateManager : MonoBehaviour
{
    // atskiriam vykstanti zaidima, pauze ir pralaimejima
    private enum MenuState
    {
        Playing,
        Paused,
        GameOver
    }

    [SerializeField]
    private GameObject pauseMenuPanel;
    [SerializeField]
    private GameObject gameOverPanel;
    [SerializeField]
    private GameObject crosshair;
    [Tooltip("If empty, finds the player in this scene.")]
    [SerializeField]
    private PlayerHealth playerHealth;
    private MenuState state;
    private void Awake()
    {
        // be pauzes lango meniu valdymo nepaleidziam
        if (pauseMenuPanel == null)
        {
            Debug.LogError("GameStateManager: nepriskirtas pauzės langas.", this);
            enabled = false;
            return;
        }

        // nepriskirtu zaidejo gyvybiu ieskom scenoje
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        if (playerHealth == null)
        {
            Debug.LogError("GameStateManager: nepriskirtos žaidėjo gyvybės.", this);
        }

        // pradedant scena nustatom vykstancio zaidimo busena
        SetState(MenuState.Playing);
    }

    private void OnEnable()
    {
        // uzsisakom mirties ivyki, kad pralaimejima parodytumem iskart
        if (playerHealth != null)
        {
            playerHealth.Died += ShowGameOver;
        }
    }

    private void Update()
    {
        // po pralaimejimo pauzes mygtuko nebetikrinam
        if (state == MenuState.GameOver)
        {
            return;
        }

        // mirties busena papildomai tikrinam ir pagal zaidejo gyvybes
        if (playerHealth != null && playerHealth.IsDead)
        {
            ShowGameOver();
            return;
        }

        // escape mygtuku keiciam pauzes busena tik aktyviame zaidimo lange
        if (Application.isFocused && WasEscapePressed())
        {
            if (state == MenuState.Paused)
            {
                SetState(MenuState.Playing);
            }
            else
            {
                SetState(MenuState.Paused);
            }
        }
    }

    // escape paspaudima tikrinam pagal projekte ijungta ivesties sistema
    private static bool WasEscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    public void ResumeGame()
    {
        // pralaimejus zaidimo nebeleidziam pratesti
        if (state == MenuState.GameOver)
        {
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            ShowGameOver();
            return;
        }

        SetState(MenuState.Playing);
    }

    public void RestartGame()
    {
        LoadScene("MainScene");
    }

    public void GoToMainMenu()
    {
        LoadScene("MainMenu");
    }

    private void LoadScene(string sceneName)
    {
        // pries ikeldami kita scena grazinam normalu laiko greiti
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    private void ShowGameOver()
    {
        // pralaimejimo busena ijungiam tik viena karta
        if (state == MenuState.GameOver)
        {
            return;
        }

        SetState(MenuState.GameOver);
        if (gameOverPanel == null)
        {
            Debug.LogError("GameStateManager: nepriskirtas pralaimėjimo langas.", this);
        }
    }

    private void SetState(MenuState nextState)
    {
        // nuimam pasirinkta meniu mygtuka, kad jo pasirinkimas nepersikeltu i kita langa
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        // pagal nauja busena sustabdom arba paleidziam laika ir pakeiciam peles uzrakinima
        state = nextState;
        bool stopped = state != MenuState.Playing;
        if (stopped)
        {
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
        }

        // pagal busena rodom peles zymekli, meniu langus ir taikikli
        Cursor.visible = stopped;
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(state == MenuState.Paused);
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(state == MenuState.GameOver);
        }

        if (crosshair != null)
        {
            crosshair.SetActive(state == MenuState.Playing);
        }
    }

    private void OnDisable()
    {
        // atsisakom mirties ivykio, kai sis komponentas nebeveikia
        if (playerHealth != null)
        {
            playerHealth.Died -= ShowGameOver;
        }

        // isjungus pauzes valdikli nepaliekam zaidimo sustabdyto
        if (state == MenuState.Paused)
        {
            SetState(MenuState.Playing);
        }
    }
}
