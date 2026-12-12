using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Manages the Title Screen, Main Menu (New Game / Load Game / Level Select),
/// and level unlocking/Gem persistence (Lab 5 + Flowboard).
/// </summary>
public sealed class MainMenuController : MonoBehaviour
{
    [Header("Panels & 3D Title")]
    [SerializeField] private GameObject titlePanel;
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject levelSelectPanel;
    [SerializeField] private Transform titleLogo3D;

    [Header("Buttons & Labels")]
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button level1Button;
    [SerializeField] private Button level2Button;
    [SerializeField] private Text level1StatusText;
    [SerializeField] private Text level2StatusText;
    [SerializeField] private Text saveSummaryText;

    private void Start()
    {
        Time.timeScale = 1f;
        bool openSelect = PlayerPrefs.GetInt(RunnerGame.KeyOpenLevelSelect, 0) == 1;
        PlayerPrefs.SetInt(RunnerGame.KeyOpenLevelSelect, 0);
        PlayerPrefs.Save();

        if (openSelect)
            ShowLevelSelect();
        else
            ShowTitleScreen();
    }

    private void Update()
    {
        if (titleLogo3D != null && titleLogo3D.gameObject.activeSelf)
        {
            float yaw = 180f + Mathf.Sin(Time.time * 1.4f) * 8f;
            titleLogo3D.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        if (titlePanel != null && titlePanel.activeSelf &&
            (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetButtonDown("Submit")))
        {
            ShowMainMenu();
        }
    }

    public void ShowTitleScreen()
    {
        SetPanels(title: true, main: false, select: false);
    }

    public void ShowMainMenu()
    {
        SetPanels(title: false, main: true, select: false);
        bool hasSave = PlayerPrefs.GetInt(RunnerGame.KeyHasSave, 0) == 1;
        if (loadGameButton != null)
            loadGameButton.interactable = hasSave;

        if (saveSummaryText != null)
        {
            int lives = PlayerPrefs.GetInt(RunnerGame.KeyLives, 3);
            int gems = PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 1, 0) + PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 2, 0);
            saveSummaryText.text = hasSave
                ? $"Saved Progress — Lives: {lives}  |  Gems: {gems}/2"
                : "No saved game yet — select New Game";
        }
    }

    public void NewGame()
    {
        PlayerPrefs.SetInt(RunnerGame.KeyHasSave, 1);
        PlayerPrefs.SetInt(RunnerGame.KeyLives, 3);
        PlayerPrefs.SetInt(RunnerGame.KeyUnlockedLevel, 1);
        PlayerPrefs.SetInt(RunnerGame.KeyGemPrefix + 1, 0);
        PlayerPrefs.SetInt(RunnerGame.KeyGemPrefix + 2, 0);
        PlayerPrefs.Save();
        ShowLevelSelect();
    }

    public void LoadGame()
    {
        if (PlayerPrefs.GetInt(RunnerGame.KeyHasSave, 0) == 0)
        {
            NewGame();
            return;
        }
        ShowLevelSelect();
    }

    public void ShowLevelSelect()
    {
        SetPanels(title: false, main: false, select: true);
        int unlocked = Mathf.Max(1, PlayerPrefs.GetInt(RunnerGame.KeyUnlockedLevel, 1));
        int lives = Mathf.Clamp(PlayerPrefs.GetInt(RunnerGame.KeyLives, 3), 1, 9);

        bool gem1 = PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 1, 0) == 1;
        bool gem2 = PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 2, 0) == 1;

        if (level1Button != null) level1Button.interactable = true;
        if (level2Button != null) level2Button.interactable = unlocked >= 2;

        if (level1StatusText != null)
            level1StatusText.text = $"1. N. Sanity Beach\n{(gem1 ? "[GEM EARNED]" : "[No Gem]")}";
        if (level2StatusText != null)
            level2StatusText.text = unlocked >= 2
                ? $"2. Arctic Antics\n{(gem2 ? "[GEM EARNED]" : "[No Gem]")}"
                : "2. Arctic Antics\n[LOCKED - Beat Level 1]";

        if (saveSummaryText != null)
            saveSummaryText.text = $"Current Lives: {lives}";
    }

    public void StartLevel1()
    {
        EnsureValidLivesBeforePlay();
        SceneManager.LoadScene("Level1");
    }

    public void StartLevel2()
    {
        int unlocked = PlayerPrefs.GetInt(RunnerGame.KeyUnlockedLevel, 1);
        if (unlocked < 2) return;
        EnsureValidLivesBeforePlay();
        SceneManager.LoadScene("Level2");
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void EnsureValidLivesBeforePlay()
    {
        int lives = PlayerPrefs.GetInt(RunnerGame.KeyLives, 3);
        if (lives <= 0) PlayerPrefs.SetInt(RunnerGame.KeyLives, 3);
        PlayerPrefs.SetInt(RunnerGame.KeyHasSave, 1);
        PlayerPrefs.Save();
    }

    private void SetPanels(bool title, bool main, bool select)
    {
        if (titlePanel != null) titlePanel.SetActive(title);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(main);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(select);
        if (titleLogo3D != null) titleLogo3D.gameObject.SetActive(title);
    }
}
