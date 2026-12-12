using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Central Crash Bandicoot level and progression manager.
/// Tracks lives, Wumpa Fruit (100 = +1 life), Aku Aku masks, checkpoints, crates,
/// Gem eligibility, Canvas HUD/menus, PlayerPrefs persistence, and game audio (Lab 5).
/// </summary>
public sealed class RunnerGame : MonoBehaviour
{
    public enum GameState
    {
        Playing,
        Paused,
        GameOver,
        LevelComplete
    }

    public const string KeyLives = "Crash_Lives";
    public const string KeyUnlockedLevel = "Crash_UnlockedLevel";
    public const string KeyGemPrefix = "Crash_Gem_";
    public const string KeyHasSave = "Crash_HasSave";
    public const string KeyOpenLevelSelect = "Crash_OpenLevelSelect";

    public static RunnerGame Instance { get; private set; }

    [Header("Level Settings")]
    [SerializeField] private int levelIndex = 1;
    [SerializeField] private string levelDisplayName = "N. Sanity Beach";
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private string nextLevelSceneName = "Level2";
    [SerializeField] private float pitDeathY = -4f;
    [SerializeField] private float respawnDelay = 1f;

    [Header("Rules (Homeplay 3)")]
    [SerializeField] private int startingLives = 3;
    [SerializeField] private int maxLives = 9;
    [SerializeField] private int fruitForExtraLife = 100;
    [SerializeField] private int maxMasks = 3;
    [SerializeField] private float protectionDuration = 2f;

    [Header("Scene References")]
    [SerializeField] private RunnerPlayerController player;
    [SerializeField] private RunnerCameraFollow cameraFollow;

    [Header("Canvas UI (Lab 5)")]
    [SerializeField] private Text livesText;
    [SerializeField] private Text fruitText;
    [SerializeField] private Text masksText;
    [SerializeField] private Text cratesText;
    [SerializeField] private GameObject promptPanel;
    [SerializeField] private Text promptText;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject levelCompletePanel;
    [SerializeField] private Text levelCompleteDetailsText;
    [SerializeField] private Button nextLevelButton;

    [Header("Audio (Lab 5)")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip jumpClip;
    [SerializeField] private AudioClip spinClip;
    [SerializeField] private AudioClip wumpaClip;
    [SerializeField] private AudioClip crateBreakClip;
    [SerializeField] private AudioClip extraLifeClip;
    [SerializeField] private AudioClip maskClip;
    [SerializeField] private AudioClip checkpointClip;
    [SerializeField] private AudioClip tickClip;
    [SerializeField] private AudioClip explosionClip;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioClip deathClip;
    [SerializeField] private AudioClip enemyDefeatClip;
    [SerializeField] private AudioClip levelCompleteClip;
    [SerializeField] private AudioClip bgmClip;

    private GameState state = GameState.Playing;
    private int lives;
    private int livesAtLevelStart;
    private int wumpaFruit;
    private int masks;
    private int cratesBroken;
    private int totalCountedCrates;
    private int deathsInAttempt;
    private float protectionTimer;
    private float promptTimer;
    private Vector3 respawnPosition;
    private bool pendingRespawn;

    public GameState State => state;
    public bool IsPlaying => state == GameState.Playing;
    public bool IsProtected => protectionTimer > 0f;
    public int Lives => lives;
    public int WumpaFruit => wumpaFruit;
    public int Masks => masks;
    public int CratesBroken => cratesBroken;
    public int TotalCountedCrates => totalCountedCrates;
    public int DeathsInAttempt => deathsInAttempt;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Time.timeScale = 1f;

        if (player == null) player = FindAnyObjectByType<RunnerPlayerController>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<RunnerCameraFollow>();

        SetupAudio();
    }

    private void Start()
    {
        if (player != null)
            respawnPosition = player.transform.position;

        int savedLives = PlayerPrefs.GetInt(KeyLives, startingLives);
        lives = Mathf.Clamp(savedLives <= 0 ? startingLives : savedLives, 1, maxLives);
        livesAtLevelStart = lives;
        wumpaFruit = 0;
        masks = 0;
        cratesBroken = 0;
        deathsInAttempt = 0;

        CountCratesInScene();
        if (pausePanel != null) pausePanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (levelCompletePanel != null) levelCompletePanel.SetActive(false);
        if (promptPanel != null) promptPanel.SetActive(false);

        RefreshHud();
        StartMusic();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
        {
            if (state == GameState.Playing && !pendingRespawn)
                PauseGame();
            else if (state == GameState.Paused)
                ResumeGame();
        }

        if (state == GameState.Playing)
        {
            if (protectionTimer > 0f)
                protectionTimer = Mathf.Max(0f, protectionTimer - Time.deltaTime);

            if (promptTimer > 0f)
            {
                promptTimer -= Time.deltaTime;
                if (promptTimer <= 0f && promptPanel != null)
                    promptPanel.SetActive(false);
            }

            if (!pendingRespawn && player != null && !player.IsDead && player.PhysicsPosition.y < pitDeathY)
            {
                DieFromPit();
            }
        }
    }

    private void CountCratesInScene()
    {
        totalCountedCrates = 0;
        CrashCrate[] crates = FindObjectsByType<CrashCrate>();
        for (int i = 0; i < crates.Length; i++)
        {
            if (crates[i] != null && crates[i].CountsTowardGem)
                totalCountedCrates++;
        }
    }

    public void CollectWumpa(int amount)
    {
        if (!IsPlaying || amount <= 0) return;
        wumpaFruit += amount;
        PlaySfx(wumpaClip, 0.65f);

        while (wumpaFruit >= fruitForExtraLife && lives < maxLives)
        {
            wumpaFruit -= fruitForExtraLife;
            lives++;
            PlaySfx(extraLifeClip, 0.8f);
            SaveLives();
        }

        RefreshHud();
    }

    public void AddLife(int amount)
    {
        if (!IsPlaying || amount <= 0) return;
        int prev = lives;
        lives = Mathf.Min(maxLives, lives + amount);
        if (lives > prev)
            PlaySfx(extraLifeClip, 0.8f);
        SaveLives();
        RefreshHud();
    }

    public void AddMask()
    {
        if (!IsPlaying) return;
        if (masks < maxMasks)
            masks++;
        PlaySfx(maskClip, 0.75f);
        RefreshHud();
    }

    public void SetCheckpoint(Vector3 position)
    {
        if (!IsPlaying) return;
        respawnPosition = position;
        PlaySfx(checkpointClip, 0.75f);
        ShowPrompt("Checkpoint reached!", 2.5f);
    }

    public void RegisterCrateBroken(bool countsTowardGem)
    {
        if (countsTowardGem)
            cratesBroken++;
        PlaySfx(crateBreakClip, 0.7f);
        RefreshHud();
    }

    public void TakeHit()
    {
        if (!IsPlaying || pendingRespawn || IsProtected) return;
        if (player != null && player.IsDead) return;

        if (masks > 0)
        {
            masks--;
            protectionTimer = protectionDuration;
            PlaySfx(hitClip, 0.8f);
            RefreshHud();
            return;
        }

        Die(false);
    }

    public void DieFromPit()
    {
        if (!IsPlaying || pendingRespawn) return;
        if (player != null && player.IsDead) return;
        Die(true);
    }

    private void Die(bool isPitDeath)
    {
        pendingRespawn = true;
        masks = 0;
        lives = Mathf.Max(0, lives - 1);
        deathsInAttempt++;
        protectionTimer = 0f;

        PlaySfx(deathClip, 0.85f);
        player?.SetDeadState(true, isPitDeath);
        RefreshHud();
        StartCoroutine(DeathSequenceRoutine());
    }

    private IEnumerator DeathSequenceRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (lives <= 0)
        {
            state = GameState.GameOver;
            pendingRespawn = false;
            SaveLives();
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
            yield break;
        }

        SaveLives();
        if (player != null)
            player.RespawnAt(respawnPosition);
        protectionTimer = protectionDuration;
        cameraFollow?.ResetToTarget();
        pendingRespawn = false;
        RefreshHud();
    }

    public void CompleteLevel()
    {
        if (!IsPlaying || pendingRespawn) return;
        state = GameState.LevelComplete;
        Time.timeScale = 1f;

        bool earnedGem = (cratesBroken >= totalCountedCrates) && (deathsInAttempt == 0);
        SaveProgressOnComplete(earnedGem);
        PlaySfx(levelCompleteClip, 0.85f);

        if (levelCompletePanel != null)
            levelCompletePanel.SetActive(true);

        if (levelCompleteDetailsText != null)
        {
            string gemLine = earnedGem
                ? "GEM EARNED! Every crate broken with 0 deaths!"
                : $"No Gem (Crates {cratesBroken}/{totalCountedCrates}, Deaths {deathsInAttempt})";
            levelCompleteDetailsText.text =
                $"{levelDisplayName} Complete!\n\n" +
                $"Crates Broken: {cratesBroken} / {totalCountedCrates}\n" +
                $"Lives Remaining: {lives}\n" +
                gemLine;
        }

        if (nextLevelButton != null)
            nextLevelButton.gameObject.SetActive(!string.IsNullOrEmpty(nextLevelSceneName));
    }

    public void PauseGame()
    {
        if (state != GameState.Playing || pendingRespawn) return;
        state = GameState.Paused;
        Time.timeScale = 0f;
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    public void ResumeGame()
    {
        if (state != GameState.Paused) return;
        state = GameState.Playing;
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(KeyLives, livesAtLevelStart);
        PlayerPrefs.Save();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void RetryFromGameOver()
    {
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(KeyLives, startingLives);
        PlayerPrefs.SetInt(KeyHasSave, 1);
        PlayerPrefs.Save();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void LoadNextLevel()
    {
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(nextLevelSceneName))
            SceneManager.LoadScene(nextLevelSceneName);
        else
            QuitToMenu();
    }

    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        if (lives <= 0)
            PlayerPrefs.SetInt(KeyLives, startingLives);
        PlayerPrefs.SetInt(KeyOpenLevelSelect, state == GameState.LevelComplete ? 1 : 0);
        PlayerPrefs.Save();
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void ShowPrompt(string message, float duration = 3.5f)
    {
        if (string.IsNullOrEmpty(message)) return;
        promptTimer = duration;
        if (promptText != null) promptText.text = message;
        if (promptPanel != null) promptPanel.SetActive(true);
    }

    private void RefreshHud()
    {
        if (livesText != null) livesText.text = $"LIVES  {lives}";
        if (fruitText != null) fruitText.text = $"WUMPA  {wumpaFruit} / {fruitForExtraLife}";
        if (masksText != null) masksText.text = $"MASKS  {masks} / {maxMasks}";
        if (cratesText != null) cratesText.text = $"CRATES  {cratesBroken} / {totalCountedCrates}";
    }

    private void SaveLives()
    {
        PlayerPrefs.SetInt(KeyHasSave, 1);
        PlayerPrefs.SetInt(KeyLives, Mathf.Clamp(lives, 0, maxLives));
        PlayerPrefs.Save();
    }

    private void SaveProgressOnComplete(bool earnedGem)
    {
        PlayerPrefs.SetInt(KeyHasSave, 1);
        PlayerPrefs.SetInt(KeyLives, Mathf.Clamp(lives, 1, maxLives));

        int unlocked = PlayerPrefs.GetInt(KeyUnlockedLevel, 1);
        PlayerPrefs.SetInt(KeyUnlockedLevel, Mathf.Max(unlocked, levelIndex + 1));

        string gemKey = KeyGemPrefix + levelIndex;
        if (earnedGem || PlayerPrefs.GetInt(gemKey, 0) == 1)
            PlayerPrefs.SetInt(gemKey, 1);

        PlayerPrefs.Save();
    }

    public void PlayJumpSound() => PlaySfx(jumpClip, 0.45f);
    public void PlaySpinSound() => PlaySfx(spinClip, 0.5f);
    public void PlayTickSound() => PlaySfx(tickClip, 0.5f);
    public void PlayExplosionSound() => PlaySfx(explosionClip, 0.85f);
    public void PlayEnemyDefeatSound() => PlaySfx(enemyDefeatClip, 0.7f);

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip, volume);
    }

    private void SetupAudio()
    {
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.volume = 0.22f;
            musicSource.spatialBlend = 0f;
        }

        if (jumpClip == null) jumpClip = MakeSweepTone("Jump", 340f, 640f, 0.11f);
        if (spinClip == null) spinClip = MakeSweepTone("Spin", 260f, 440f, 0.16f);
        if (wumpaClip == null) wumpaClip = MakeSweepTone("Wumpa", 720f, 1080f, 0.08f);
        if (crateBreakClip == null) crateBreakClip = MakeNoiseBurst("CrateBreak", 0.12f, 240f);
        if (extraLifeClip == null) extraLifeClip = MakeSweepTone("ExtraLife", 520f, 1240f, 0.28f);
        if (maskClip == null) maskClip = MakeSweepTone("Mask", 440f, 880f, 0.22f);
        if (checkpointClip == null) checkpointClip = MakeSweepTone("Checkpoint", 480f, 960f, 0.2f);
        if (tickClip == null) tickClip = MakeSweepTone("TntTick", 900f, 820f, 0.06f);
        if (explosionClip == null) explosionClip = MakeNoiseBurst("Explosion", 0.35f, 110f);
        if (hitClip == null) hitClip = MakeSweepTone("Hit", 360f, 160f, 0.18f);
        if (deathClip == null) deathClip = MakeSweepTone("Death", 420f, 120f, 0.38f);
        if (enemyDefeatClip == null) enemyDefeatClip = MakeSweepTone("CrabDefeat", 300f, 700f, 0.12f);
        if (levelCompleteClip == null) levelCompleteClip = MakeSweepTone("Victory", 523f, 1046f, 0.45f);
        if (bgmClip == null) bgmClip = MakeIslandBgmLoop();
    }

    private void StartMusic()
    {
        if (musicSource != null && bgmClip != null)
        {
            musicSource.clip = bgmClip;
            if (!musicSource.isPlaying)
                musicSource.Play();
        }
    }

    private static AudioClip MakeSweepTone(string clipName, float startFreq, float endFreq, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float envelope = 1f - t;
            samples[i] = Mathf.Sin(phase) * envelope * 0.28f;
        }
        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip MakeNoiseBurst(string clipName, float duration, float baseToneHz)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float noiseSeed = 0.37f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            noiseSeed = Mathf.Repeat(noiseSeed * 73.13f + 0.19f, 2f) - 1f;
            float thump = Mathf.Sin(2f * Mathf.PI * baseToneHz * (1f - t * 0.5f) * i / sampleRate);
            float envelope = Mathf.Pow(1f - t, 1.4f);
            samples[i] = (noiseSeed * 0.55f + thump * 0.45f) * envelope * 0.32f;
        }
        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip MakeIslandBgmLoop()
    {
        const int sampleRate = 22050;
        float[] notes = { 261.63f, 329.63f, 392.00f, 329.63f, 293.66f, 349.23f, 440.00f, 392.00f };
        float noteDuration = 0.25f;
        int samplesPerNote = Mathf.CeilToInt(sampleRate * noteDuration);
        int totalSamples = samplesPerNote * notes.Length;
        float[] samples = new float[totalSamples];

        for (int n = 0; n < notes.Length; n++)
        {
            float freq = notes[n];
            for (int i = 0; i < samplesPerNote; i++)
            {
                float t = (float)i / samplesPerNote;
                float env = Mathf.Sin(t * Mathf.PI);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * i / sampleRate);
                float bass = Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * i / sampleRate) * 0.5f;
                samples[n * samplesPerNote + i] = (tone * 0.6f + bass * 0.4f) * env * 0.16f;
            }
        }

        AudioClip clip = AudioClip.Create("IslandThemeLoop", totalSamples, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
    }
}
