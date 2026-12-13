#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class PlayModeGameplayVerifier
{
    private const string FlagKey = "CrashV2_RunPlayModeVerify";
    private const string RecordFlagKey = "CrashV2_RecordFrames";
    private const string PendingLaunchKey = "CrashV2_PendingLaunch";
    public static readonly string CaptureRoot = Path.Combine(Application.dataPath, "..", "scratch", "unity_captures");
    public static readonly string ReportPath = Path.Combine(Application.dataPath, "..", "scratch", "unity_playmode_report.txt");

    static PlayModeGameplayVerifier()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += PollPendingLaunch;
    }

    private static void PollPendingLaunch()
    {
        if (!EditorPrefs.GetBool(PendingLaunchKey, false)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorPrefs.SetBool(PendingLaunchKey, false);
        EditorSceneManager.OpenScene("Assets/Scenes/ArcticAntics.unity", OpenSceneMode.Single);
        if (EditorPrefs.GetBool(RecordFlagKey, false))
            PrepareGameViewForCapture();

        EditorPrefs.SetBool(FlagKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Crash/Verify V2 PlayMode Logic Only")]
    public static void VerifyLogicOnly()
    {
        StartRun(recordFrames: false);
    }

    [MenuItem("Crash/Verify V2 PlayMode and Record Videos")]
    public static void RunAndQuit()
    {
        StartRun(recordFrames: true);
    }

    [MenuItem("Crash/Verify All Scenes Clean")]
    public static void VerifyAllScenes()
    {
        string[] scenes = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/ArcticAntics.unity" };
        foreach (string s in scenes)
        {
            var scene = EditorSceneManager.OpenScene(s, OpenSceneMode.Single);
            var player = UnityEngine.Object.FindAnyObjectByType<RunnerPlayerController>();
            var crates = UnityEngine.Object.FindObjectsByType<CrashCrate>();
            var crabs = UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>();
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Animator pAnim = player != null ? player.GetComponentInChildren<Animator>(true) : null;
            Debug.Log($"[SceneCheck] {scene.name}: valid={scene.IsValid()} menu={(menu != null)} player={(player != null)} ctrl={(pAnim != null && pAnim.runtimeAnimatorController != null ? pAnim.runtimeAnimatorController.name : "NONE")} crabs={crabs.Length} crates={crates.Length}");
        }
    }

    [MenuItem("Crash/Render Before Screenshots")]
    public static void RenderBeforeScreenshots()
    {
        string outDir = Path.Combine(Application.dataPath, "..", "scratch", "before_after");
        Directory.CreateDirectory(outDir);
        foreach (var pair in new[] { ("Assets/Scenes/ArcticAntics.unity", "Before_ArcticAntics.png") })
        {
            EditorSceneManager.OpenScene(pair.Item1, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                var rt = new RenderTexture(1280, 720, 24);
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                cam.targetTexture = prev;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(rt);
                File.WriteAllBytes(Path.Combine(outDir, pair.Item2), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log("[BeforeShot] Saved " + pair.Item2);
            }
        }
    }

    private static void StartRun(bool recordFrames)
    {
        if (recordFrames)
        {
            if (Directory.Exists(CaptureRoot))
                Directory.Delete(CaptureRoot, true);
            Directory.CreateDirectory(CaptureRoot);
        }
        if (File.Exists(ReportPath))
            File.Delete(ReportPath);

        PlayerPrefs.SetInt(RunnerGame.KeyLives, 5);
        PlayerPrefs.Save();

        EditorPrefs.SetBool(RecordFlagKey, recordFrames);
        EditorPrefs.SetBool(PendingLaunchKey, true);
    }

    private static void PrepareGameViewForCapture()
    {
        Type gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        if (gvType == null) return;
        EditorWindow gv = EditorWindow.GetWindow(gvType);
        if (gv != null)
        {
            gv.maximized = false;
            gv.position = new Rect(60f, 60f, 1280f, 760f);
            gv.Focus();
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && EditorPrefs.GetBool(FlagKey, false))
        {
            bool rec = EditorPrefs.GetBool(RecordFlagKey, false);
            EditorPrefs.SetBool(FlagKey, false);
            EditorPrefs.SetBool(RecordFlagKey, false);
            GameObject go = new GameObject("PlayModeV2VerifierDriver");
            var driver = go.AddComponent<GameplayVerifierDriver>();
            driver.Configure(rec);
        }
    }
}

public sealed class GameplayVerifierDriver : MonoBehaviour
{
    private enum Phase
    {
        Warmup,
        S01_IdleSpecial,
        S02_RunAllDirs,
        S03_JumpFallLand,
        S04_SpinVfx,
        S05_AllCrates,
        S06_CrabGameplay,
        S07_DeathsRespawn,
        S08_MenuSaveGem,
        Finished
    }

    private static readonly (float z, float x, float y)[] ArcticTrail =
    {
        (0f, 1.03f, -0.01f),
        (4f, 3.17f, 0.01f),
        (8f, 5.77f, 0.11f),
        (12f, 8.15f, 0.25f),
        (16f, 10.30f, 0.42f),
        (20f, 11.33f, 0.47f),
        (24f, 12.35f, 0.64f),
        (28f, 12.70f, 0.70f),
        (48f, 9.36f, 1.23f),
        (52f, 6.78f, 1.25f),
        (56f, 6.61f, 1.35f),
    };

    private bool recordFrames;
    private Phase phase = Phase.Warmup;
    private int stepIndex;
    private float phaseGameTime;
    private float phaseRealStart;
    private float subTime;

    private RunnerPlayerController player;
    private RunnerGame game;
    private RunnerCameraFollow camFollow;
    private Animator playerAnim;
    private Rigidbody playerRb;
    private Transform crashModel;
    private Transform pelvisTf;
    private Transform armLTf;
    private Transform lToeTf;
    private GameObject spinSwirlVfx;

    private string currentClipDir;
    private int frameCounter;
    private bool recording;
    private int failures;

    // Scenario 1 metrics
    private bool s1SawIdle, s1SawSpecial;
    private Quaternion s1StartPelvRot;
    private bool s1HasStartPelv;
    private float s1MaxPelvAngle;

    // Scenario 2 metrics
    private bool s2SawRun, s2ReturnedIdle;
    private float s2MaxSpeed, s2MinParam = 99f, s2MaxParam, s2MinToeY = 99f, s2MaxToeY = -99f, s2GroundBaseY;

    // Scenario 3 metrics
    private bool s3SawJump, s3SawJumpStand, s3SawJumpRun, s3SawFall, s3SawLand, s3TriedAirJump, s3MoveInLand;
    private float s3ShortPeakY = -99f, s3FullPeakY = -99f, s3AirBeforeY, s3AirAfterY;

    // Scenario 4 metrics
    private bool s4SawSpin, s4VfxOn, s4VfxOff, s4AirSpinOk, s4RepeatSpinOk;
    private float s4SpinDur, s4StartZ;

    // Scenario 5 metrics
    private readonly List<CrashCrate> s5Crates = new List<CrashCrate>();
    private int s5BrokenInit, s5DebrisFrames;

    // Scenario 6 metrics
    private RunnerCrabPatrol s6Crab1, s6Crab2;
    private Animator s6CrabAnim;
    private Transform s6CrabBody;
    private bool s6SawWalk, s6SawPause, s6StompOk, s6SpinOk;
    private float s6MinX = 999f, s6MaxX = -999f;
    private Quaternion s6StartBodyRot;
    private bool s6HasStartBody;
    private float s6MaxBodyAngle;

    // Scenario 7 metrics
    private GameObject s7HitCrab;
    private Vector3 s7CheckpointPos;
    private bool s7SawDeath, s7RespawnCpOk, s7PitFallingOk, s7PitRespawnOk;
    private float s7LowestPitY = 999f;

    public void Configure(bool record)
    {
        recordFrames = record;
    }

    private static void WriteLog(string line)
    {
        try
        {
            File.AppendAllText(PlayModeGameplayVerifier.ReportPath, line + Environment.NewLine);
        }
        catch { }
    }

    private void OnUnityLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error)
        {
            WriteLog($"[UNITY_{type}] {condition}");
            if (!string.IsNullOrEmpty(stackTrace))
                WriteLog(stackTrace);
        }
    }

    private bool assembliesLocked;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        Application.logMessageReceived += OnUnityLog;
        EditorApplication.LockReloadAssemblies();
        assembliesLocked = true;
        phaseRealStart = Time.realtimeSinceStartup;
        WriteLog($"[PlayModeV2] Driver Awake (recordFrames={recordFrames})");
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnUnityLog;
        if (assembliesLocked)
        {
            assembliesLocked = false;
            EditorApplication.UnlockReloadAssemblies();
        }
    }

    private void Start()
    {
        Time.captureFramerate = recordFrames ? 15 : 0;
        player = FindAnyObjectByType<RunnerPlayerController>();
        game = RunnerGame.Instance;
        camFollow = FindAnyObjectByType<RunnerCameraFollow>();
        foreach (CrashCrate c in FindObjectsByType<CrashCrate>(FindObjectsInactive.Include))
        {
            s8InitialAllCrates++;
            if (c.Type != CrateType.Nitro) s8InitialNonNitroCrates++;
        }
        if (player != null)
        {
            playerRb = player.GetComponent<Rigidbody>();
            crashModel = player.transform.Find("Crash Model");
            playerAnim = crashModel != null ? crashModel.GetComponentInChildren<Animator>(true) : player.GetComponentInChildren<Animator>(true);
            if (crashModel != null)
            {
                pelvisTf = crashModel.Find("Bone_Root/Bone_Pelvis");
                armLTf = FindChildRecursive(crashModel, "Bone_L_UpperArm");
                lToeTf = crashModel.Find("Bone_Root/Bone_Pelvis/Bone_L_illium/Bone_L_Thigh/Bone_L_Calf/Bone_L_Foot/Bone_L_Toe0");
                Transform sw = crashModel.Find("SpinSwirlVFX");
                if (sw != null) spinSwirlVfx = sw.gameObject;
            }
        }
        WriteLog($"[PlayModeV2] Refs: player={(player != null)} game={(game != null)} inst={(RunnerGame.Instance != null)} rgCount={FindObjectsByType<RunnerGame>().Length} anim={(playerAnim != null)} lToe={(lToeTf != null)} swirl={(spinSwirlVfx != null)}");
    }

    private void Update()
    {
        if (phase == Phase.Finished) return;

        try
        {
            float dt = Time.deltaTime;
            phaseGameTime += dt;
            subTime += dt;

            // Per-scenario real-time guard (generous 40s for video capture, 18s for logic-only)
            float maxScenarioRealSec = recordFrames ? 45f : 20f;
            if (Time.realtimeSinceStartup - phaseRealStart > maxScenarioRealSec)
            {
                RecordCheck($"TIMEOUT in {phase} (step={stepIndex}, gameT={phaseGameTime:F2}s)", false);
                AdvancePhase();
                return;
            }

            switch (phase)
            {
                case Phase.Warmup:
                    if (stepIndex >= 4)
                        EnterPhase(Phase.S01_IdleSpecial);
                    else
                        stepIndex++;
                    break;
                case Phase.S01_IdleSpecial:
                    Step_01_IdleSpecial();
                    break;
                case Phase.S02_RunAllDirs:
                    Step_02_RunAllDirs();
                    break;
                case Phase.S03_JumpFallLand:
                    Step_03_JumpFallLand();
                    break;
                case Phase.S04_SpinVfx:
                    Step_04_SpinVfx();
                    break;
                case Phase.S05_AllCrates:
                    Step_05_AllCrates();
                    break;
                case Phase.S06_CrabGameplay:
                    Step_06_CrabGameplay();
                    break;
                case Phase.S07_DeathsRespawn:
                    Step_07_DeathsRespawn();
                    break;
                case Phase.S08_MenuSaveGem:
                    Step_08_MenuSaveGem();
                    break;
            }
        }
        catch (Exception ex)
        {
            RecordCheck($"EXCEPTION in {phase}: {ex.Message}", false);
            WriteLog(ex.ToString());
            AdvancePhase();
        }
    }

    private void LateUpdate()
    {
        if (!recordFrames || !recording || string.IsNullOrEmpty(currentClipDir)) return;
        frameCounter++;
        string path = Path.Combine(currentClipDir, $"f_{frameCounter:D4}.png");
        ScreenCapture.CaptureScreenshot(path);
    }

    private void EnterPhase(Phase next)
    {
        EndRecord();
        WriteLog($"[Phase {next}] gameAlive={(game != null)} instAlive={(RunnerGame.Instance != null)} same={(game == RunnerGame.Instance)} rgCount={FindObjectsByType<RunnerGame>().Length}");
        phase = next;
        stepIndex = 0;
        phaseGameTime = 0f;
        subTime = 0f;
        phaseRealStart = Time.realtimeSinceStartup;

        switch (next)
        {
            case Phase.S01_IdleSpecial:
                WarpPlayerClean(SampleGroundPos(1.0f, 0.5f) + Vector3.up * 0.9f);
                player.SetEditorInputOverride(true, 0f, 0f);
                BeginRecord("01_Idle_Special");
                break;
            case Phase.S02_RunAllDirs:
            {
                Vector3 g2 = SampleGroundPos(1.8f, 1.5f);
                s2GroundBaseY = g2.y;
                WarpPlayerClean(g2 + Vector3.up * 0.9f);
                BeginRecord("02_Run_AllDirs");
                break;
            }
            case Phase.S03_JumpFallLand:
                WarpPlayerClean(SampleGroundPos(2.0f, 2.0f) + Vector3.up * 0.9f);
                BeginRecord("03_Jump_Fall_Land");
                break;
            case Phase.S04_SpinVfx:
                WarpPlayerClean(SampleGroundPos(2.0f, 2.0f) + Vector3.up * 0.9f);
                s4StartZ = player.PhysicsPosition.z;
                BeginRecord("04_Spin_VFX");
                break;
            case Phase.S05_AllCrates:
                Setup_05_Crates();
                BeginRecord("05_All_7_Crates");
                break;
            case Phase.S06_CrabGameplay:
                Setup_06_Crab();
                BeginRecord("06_Crab_Gameplay");
                break;
            case Phase.S07_DeathsRespawn:
                Setup_07_Deaths();
                BeginRecord("07_Deaths_Respawn");
                break;
            case Phase.S08_MenuSaveGem:
                BeginRecord("08_Menu_Save_Gem");
                break;
            case Phase.Finished:
                player?.SetEditorInputOverride(false);
                PlayerPrefs.SetInt(RunnerGame.KeyLives, 3);
                PlayerPrefs.Save();
                if (assembliesLocked)
                {
                    assembliesLocked = false;
                    EditorApplication.UnlockReloadAssemblies();
                }
                WriteLog($"[PlayModeV2] ALL SCENARIOS COMPLETE. Failures={failures}");
                Debug.Log($"[PlayModeV2] ALL SCENARIOS COMPLETE. Failures={failures}");
                EditorApplication.isPlaying = false;
                EditorApplication.Exit(failures == 0 ? 0 : 1);
                break;
        }
    }

    private void AdvancePhase()
    {
        EnterPhase(phase + 1);
    }

    // ---------------- Scenario 1: Idle & IdleSpecial ----------------
    private void Step_01_IdleSpecial()
    {
        var st = playerAnim.GetCurrentAnimatorStateInfo(0);
        if (st.IsName("Idle")) s1SawIdle = true;
        if (st.IsName("IdleSpecial")) s1SawSpecial = true;

        if (pelvisTf != null)
        {
            if (!s1HasStartPelv) { s1StartPelvRot = pelvisTf.localRotation; s1HasStartPelv = true; }
            s1MaxPelvAngle = Mathf.Max(s1MaxPelvAngle, Quaternion.Angle(s1StartPelvRot, pelvisTf.localRotation));
        }

        if (phaseGameTime >= 8.5f)
        {
            bool ok = s1SawIdle && s1SawSpecial && s1MaxPelvAngle > 1f;
            RecordCheck($"SCENARIO 1 Idle/Special: sawIdle={s1SawIdle} sawIdleSpecial={s1SawSpecial} pelvBoneDelta={s1MaxPelvAngle:F1}deg", ok);
            AdvancePhase();
        }
    }

    // ---------------- Scenario 2: Run All Directions + speed sync ----------------
    private void Step_02_RunAllDirs()
    {
        if (stepIndex == 0)
        {
            float v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(subTime / 0.45f));
            player.SetEditorInputOverride(true, 0f, v);
            SampleRunMetrics();
            if (subTime >= 0.70f) { stepIndex = 1; subTime = 0f; }
        }
        else if (stepIndex == 1)
        {
            player.SetEditorInputOverride(true, 1f, 0f);
            SampleRunMetrics();
            if (subTime >= 0.55f) { stepIndex = 2; subTime = 0f; }
        }
        else if (stepIndex == 2)
        {
            player.SetEditorInputOverride(true, 0f, -1f);
            SampleRunMetrics();
            if (subTime >= 0.55f) { stepIndex = 3; subTime = 0f; }
        }
        else if (stepIndex == 3)
        {
            player.SetEditorInputOverride(true, -0.75f, 0.75f);
            SampleRunMetrics();
            if (subTime >= 0.65f) { stepIndex = 4; subTime = 0f; }
        }
        else if (stepIndex == 4)
        {
            float v = Mathf.Lerp(1f, 0f, Mathf.Clamp01(subTime / 0.30f));
            player.SetEditorInputOverride(true, 0f, v);
            if (playerAnim.GetCurrentAnimatorStateInfo(0).IsName("Idle")) s2ReturnedIdle = true;
            if (subTime >= 0.65f)
            {
                float toeLift = s2MaxToeY - s2MinToeY;
                bool ok = s2SawRun && s2MaxSpeed >= 7.5f && s2MinParam < 0.75f && s2MaxParam >= 0.95f && toeLift > 0.15f && s2MinToeY >= s2GroundBaseY - 0.06f;
                RecordCheck($"SCENARIO 2 Run AllDirs: sawRun={s2SawRun} retIdle={s2ReturnedIdle} maxSpd={s2MaxSpeed:F2}m/s runParam=[{s2MinParam:F2}..{s2MaxParam:F2}] lToeY=[{s2MinToeY:F3}..{s2MaxToeY:F3}]", ok);
                AdvancePhase();
            }
        }
    }

    private void SampleRunMetrics()
    {
        if (playerAnim.GetCurrentAnimatorStateInfo(0).IsName("Running")) s2SawRun = true;
        float sp = new Vector2(playerRb.linearVelocity.x, playerRb.linearVelocity.z).magnitude;
        s2MaxSpeed = Mathf.Max(s2MaxSpeed, sp);
        float rp = playerAnim.GetFloat("runSpeed");
        if (sp > 0.5f) { s2MinParam = Mathf.Min(s2MinParam, rp); s2MaxParam = Mathf.Max(s2MaxParam, rp); }
        if (lToeTf != null && player.IsCurrentlyGrounded)
        {
            s2MinToeY = Mathf.Min(s2MinToeY, lToeTf.position.y);
            s2MaxToeY = Mathf.Max(s2MaxToeY, lToeTf.position.y);
        }
    }

    // ---------------- Scenario 3: Short/Full Jump, Fall, non-blocking Land ----------------
    private void Step_03_JumpFallLand()
    {
        var st = playerAnim.GetCurrentAnimatorStateInfo(0);
        if (st.IsName("Jumping")) { s3SawJump = true; s3SawJumpStand = true; }
        if (st.IsName("JumpRun")) { s3SawJump = true; s3SawJumpRun = true; }
        if (st.IsName("Falling")) s3SawFall = true;
        if (st.IsName("Landing"))
        {
            s3SawLand = true;
            float hSpd = new Vector2(playerRb.linearVelocity.x, playerRb.linearVelocity.z).magnitude;
            if (hSpd > 5.5f) s3MoveInLand = true;
        }

        if (stepIndex == 0)
        {
            // Test standing jump first (Jumping) once grounded and stationary
            player.SetEditorInputOverride(true, 0f, 0f);
            if (player.IsCurrentlyGrounded && new Vector2(playerRb.linearVelocity.x, playerRb.linearVelocity.z).magnitude < 0.15f && subTime >= 0.10f)
            {
                player.SetEditorInputOverride(true, 0f, 0f, jumpDown: true, jumpHeld: false);
                stepIndex = 10;
                subTime = 0f;
            }
        }
        else if (stepIndex == 10)
        {
            player.SetEditorInputOverride(true, 0f, 0f, jumpDown: false, jumpHeld: false);
            if (subTime >= 0.65f && player.IsCurrentlyGrounded)
            {
                // Accelerate forward cleanly into Running state before triggering JumpRun
                player.SetEditorInputOverride(true, 0.50f, 0.86f, jumpDown: false, jumpHeld: false);
                stepIndex = 11;
                subTime = 0f;
            }
        }
        else if (stepIndex == 11)
        {
            player.SetEditorInputOverride(true, 0.50f, 0.86f, jumpDown: subTime >= 0.15f, jumpHeld: true);
            if (subTime >= 0.15f)
            {
                stepIndex = 1;
                subTime = 0f;
            }
        }
        else if (stepIndex == 1)
        {
            bool hold = subTime < 0.06f;
            player.SetEditorInputOverride(true, 0.50f, 0.86f, jumpDown: false, jumpHeld: hold);
            s3ShortPeakY = Mathf.Max(s3ShortPeakY, player.PhysicsPosition.y);
            if (subTime >= 0.85f && player.IsCurrentlyGrounded)
            {
                // Run back down canyon trail for full-height jump on flat open snow
                stepIndex = 2;
                subTime = 0f;
                player.SetEditorInputOverride(true, -0.50f, -0.86f, jumpDown: true, jumpHeld: true);
            }
        }
        else if (stepIndex == 2)
        {
            s3FullPeakY = Mathf.Max(s3FullPeakY, player.PhysicsPosition.y);
            if (!s3TriedAirJump && subTime >= 0.32f)
            {
                s3TriedAirJump = true;
                s3AirBeforeY = playerRb.linearVelocity.y;
                player.SetEditorInputOverride(true, -0.50f, -0.86f, jumpDown: true, jumpHeld: true);
                stepIndex = 3;
                return;
            }
            player.SetEditorInputOverride(true, -0.50f, -0.86f, jumpDown: false, jumpHeld: true);
        }
        else if (stepIndex == 3)
        {
            s3AirAfterY = playerRb.linearVelocity.y;
            s3FullPeakY = Mathf.Max(s3FullPeakY, player.PhysicsPosition.y);
            player.SetEditorInputOverride(true, -0.50f, -0.86f, jumpDown: false, jumpHeld: true);
            stepIndex = 4;
        }
        else if (stepIndex == 4)
        {
            s3FullPeakY = Mathf.Max(s3FullPeakY, player.PhysicsPosition.y);
            player.SetEditorInputOverride(true, -0.50f, -0.86f, jumpDown: false, jumpHeld: true);
            if (subTime >= 1.35f)
            {
                bool noAirDoubleJump = s3AirAfterY <= s3AirBeforeY + 0.1f;
                bool ok = s3SawJumpStand && s3SawJumpRun && s3SawFall && s3SawLand && s3FullPeakY > s3ShortPeakY + 0.25f && noAirDoubleJump && s3MoveInLand;
                RecordCheck($"SCENARIO 3 Jump/Fall/Land: standJump={s3SawJumpStand} runJump={s3SawJumpRun} fall={s3SawFall} land={s3SawLand} shortPeak={s3ShortPeakY:F2}m fullPeak={s3FullPeakY:F2}m airJump=({s3AirBeforeY:F2}->{s3AirAfterY:F2}) moveInLand={s3MoveInLand}", ok);
                AdvancePhase();
            }
        }
    }

    // ---------------- Scenario 4: Spin + Swirl VFX + Air Spin + Repeat ----------------
    private void Step_04_SpinVfx()
    {
        var spinSt = playerAnim.GetCurrentAnimatorStateInfo(0);
        if (spinSt.IsName("Spinning") || spinSt.IsName("Crash_Spin") || spinSt.IsName("Crash_Spin_Run") || spinSt.IsName("Crash_Spin_Air"))
            s4SawSpin = true;

        if (stepIndex == 0)
        {
            player.SetEditorInputOverride(true, 0f, 1f, spinDown: true);
            stepIndex = 1;
            subTime = 0f;
        }
        else if (stepIndex == 1)
        {
            player.SetEditorInputOverride(true, 0f, 1f, spinDown: false);
            if (player.IsSpinning)
            {
                s4SpinDur += Time.deltaTime;
                if (spinSwirlVfx != null && spinSwirlVfx.activeSelf) s4VfxOn = true;
            }
            else if (subTime > 0.42f && spinSwirlVfx != null && !spinSwirlVfx.activeSelf)
            {
                s4VfxOff = true;
            }
            if (subTime >= 0.65f)
            {
                // Repeated spin after cooldown
                player.SetEditorInputOverride(true, 0f, 0.5f, spinDown: true);
                stepIndex = 2;
                subTime = 0f;
            }
        }
        else if (stepIndex == 2)
        {
            player.SetEditorInputOverride(true, 0f, 0.5f, spinDown: false);
            if (player.IsSpinning) s4RepeatSpinOk = true;
            if (subTime >= 0.60f)
            {
                player.SetEditorInputOverride(true, 0f, 0.5f, jumpDown: true, jumpHeld: true);
                stepIndex = 3;
                subTime = 0f;
            }
        }
        else if (stepIndex == 3)
        {
            player.SetEditorInputOverride(true, 0f, 0.5f, jumpHeld: true);
            if (subTime >= 0.18f)
            {
                player.SetEditorInputOverride(true, 0f, 0.5f, spinDown: true, jumpHeld: true);
                stepIndex = 4;
                subTime = 0f;
            }
        }
        else if (stepIndex == 4)
        {
            player.SetEditorInputOverride(true, 0f, 0.5f, jumpHeld: false);
            if (!player.IsCurrentlyGrounded && player.IsSpinning && spinSwirlVfx != null && spinSwirlVfx.activeSelf)
                s4AirSpinOk = true;
            if (subTime >= 0.65f)
            {
                bool movedFwd = (player.PhysicsPosition.z - s4StartZ) > 2.5f;
                bool ok = s4SawSpin && s4SpinDur > 0.25f && s4VfxOn && s4VfxOff && s4RepeatSpinOk && movedFwd && s4AirSpinOk;
                RecordCheck($"SCENARIO 4 Spin/VFX: sawSpin={s4SawSpin} dur={s4SpinDur:F2}s vfxOn={s4VfxOn} vfxOff={s4VfxOff} repeat={s4RepeatSpinOk} movedFwd={movedFwd} airSpin={s4AirSpinOk}", ok);
                AdvancePhase();
            }
        }
    }

    // ---------------- Scenario 5: All 7 Crates + Debris + TNT vs Nitro ----------------
    private void Setup_05_Crates()
    {
        foreach (var existing in FindObjectsByType<CrashCrate>())
        {
            if (existing != null && existing.transform.position.z < 22f)
                Destroy(existing.gameObject);
        }

        s5Crates.Clear();
        s5DebrisFrames = 0;
        s5TriggeredCurrent = false;
        s5BrokenInit = game.CratesBroken;
        WarpPlayerClean(SampleGroundPos(1.0f, 0.5f) + Vector3.up * 0.9f);

        string[] prefabs = {
            "Assets/Prefabs/CrateBasic.prefab",
            "Assets/Prefabs/CrateWumpa.prefab",
            "Assets/Prefabs/CrateLife.prefab",
            "Assets/Prefabs/CrateAkuAku.prefab",
            "Assets/Prefabs/CrateCheckpoint.prefab",
            "Assets/Prefabs/CrateTNT.prefab",
            "Assets/Prefabs/CrateNitro.prefab",
        };

        float[] testZs = { 3.5f, 6.2f, 8.8f, 11.4f, 13.8f, 15.8f, 17.4f };
        for (int i = 0; i < prefabs.Length; i++)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[i]);
            if (pf == null) continue;
            float cz = testZs[i];
            float cx = TrailXAtZ(cz) + (i == 5 ? -1.4f : (i == 6 ? +1.4f : 0f));
            Vector3 g = SampleGroundPos(cx, cz);
            GameObject go = Instantiate(pf, new Vector3(cx, g.y + 0.55f, cz), Quaternion.identity);
            s5Crates.Add(go.GetComponent<CrashCrate>());
        }
        WriteLog($"[S05 Debug] init broken={s5BrokenInit} lives={game.Lives} state={game.State} sameInst={game == RunnerGame.Instance} instBroken={(RunnerGame.Instance != null ? RunnerGame.Instance.CratesBroken : -1)}");
    }

    private bool s5TriggeredCurrent;

    private void Step_05_AllCrates()
    {
        if (stepIndex < 5)
        {
            CrashCrate cr = stepIndex < s5Crates.Count ? s5Crates[stepIndex] : null;
            if (cr == null)
            {
                if (GameObject.Find($"{(CrateType)stepIndex}_Debris") != null) s5DebrisFrames++;
                if (subTime >= 0.48f)
                {
                    WriteLog($"[S05 Debug] crate {stepIndex} ({(CrateType)stepIndex}) broken! totalBroken={game.CratesBroken} wumpa={game.WumpaFruit} masks={game.Masks} lives={game.Lives}");
                    stepIndex++;
                    subTime = 0f;
                    s5TriggeredCurrent = false;
                }
                return;
            }

            if (!s5TriggeredCurrent)
            {
                s5TriggeredCurrent = true;
                Vector3 g = SampleGroundPos(cr.transform.position.x, cr.transform.position.z - 1.6f);
                WarpPlayerClean(new Vector3(cr.transform.position.x, g.y + 0.95f, cr.transform.position.z - 1.6f));
                player.SetEditorInputOverride(true, 0f, 1f, spinDown: true);
            }
            else
            {
                player.SetEditorInputOverride(true, 0f, 1f, spinDown: false);
            }
            if (GameObject.Find($"{cr.Type}_Debris") != null) s5DebrisFrames++;

            if (subTime >= 0.60f)
            {
                WriteLog($"[S05 Debug] crate {stepIndex} timeout (still alive?={cr != null}) spin={player.IsSpinning} totalBroken={game.CratesBroken}");
                stepIndex++;
                subTime = 0f;
                s5TriggeredCurrent = false;
            }
        }
        else if (stepIndex == 5) // TNT trigger
        {
            CrashCrate tnt = s5Crates.Count > 5 ? s5Crates[5] : null;
            if (!s5TriggeredCurrent && tnt != null)
            {
                s5TriggeredCurrent = true;
                Vector3 g = SampleGroundPos(tnt.transform.position.x, tnt.transform.position.z - 1.6f);
                WarpPlayerClean(new Vector3(tnt.transform.position.x, g.y + 0.95f, tnt.transform.position.z - 1.6f));
                player.SetEditorInputOverride(true, 0f, 1f, spinDown: true);
            }
            else if (subTime < 0.30f)
            {
                player.SetEditorInputOverride(true, 0f, 1f, spinDown: false);
            }
            else if (subTime < 0.85f)
            {
                player.SetEditorInputOverride(true, 0f, -1f);
            }
            else
            {
                player.SetEditorInputOverride(true, 0f, 0f);
            }
            if (GameObject.Find("TNT_Debris") != null) s5DebrisFrames++;
            if (subTime >= 3.9f)
            {
                WriteLog($"[S05 Debug] after TNT: totalBroken={game.CratesBroken} tntAlive={(tnt != null)}");
                stepIndex = 6;
                subTime = 0f;
                s5TriggeredCurrent = false;
            }
        }
        else if (stepIndex == 6) // Nitro contact
        {
            CrashCrate nitro = s5Crates.Count > 6 ? s5Crates[6] : null;
            if (!s5TriggeredCurrent && nitro != null)
            {
                s5TriggeredCurrent = true;
                Vector3 g = SampleGroundPos(nitro.transform.position.x, nitro.transform.position.z - 1.6f);
                WarpPlayerClean(new Vector3(nitro.transform.position.x, g.y + 0.95f, nitro.transform.position.z - 1.6f));
            }
            player.SetEditorInputOverride(true, 0f, 1f);
            if (GameObject.Find("Nitro_Debris") != null) s5DebrisFrames++;
            if (subTime >= 0.75f)
            {
                WriteLog($"[S05 Debug] after Nitro: totalBroken={game.CratesBroken} instBroken={(RunnerGame.Instance != null ? RunnerGame.Instance.CratesBroken : -1)} nitroAlive={(nitro != null)}");
                stepIndex = 7;
                subTime = 0f;
                s5TriggeredCurrent = false;
            }
        }
        else if (stepIndex == 7) // Cleanup check
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (subTime >= 1.5f)
            {
                int leftover = 0;
                foreach (var n in new[] { "Basic_Debris", "Wumpa_Debris", "Life_Debris", "AkuAku_Debris", "Checkpoint_Debris", "TNT_Debris", "Nitro_Debris" })
                    if (GameObject.Find(n) != null) leftover++;
                int delta = game.CratesBroken - s5BrokenInit;
                bool ok = delta == 6 && s5DebrisFrames > 0 && leftover == 0;
                RecordCheck($"SCENARIO 5 Crates: brokenDelta={delta} (expected 6; Nitro excluded) debrisFrames={s5DebrisFrames} leftover={leftover} wumpa={game.WumpaFruit} lives={game.Lives} masks={game.Masks}", ok);
                AdvancePhase();
            }
        }
    }

    // ---------------- Scenario 6: Crab Patrol, Pause, Stomp, Spin ----------------
    private void Setup_06_Crab()
    {
        s6Crab1 = null;
        foreach (var c in FindObjectsByType<RunnerCrabPatrol>())
            if (Mathf.Abs(c.transform.position.z - 20f) < 4f) { s6Crab1 = c; break; }

        Vector3 obs = SampleGroundPos(TrailXAtZ(16.8f), 16.8f);
        WarpPlayerClean(obs + Vector3.up * 0.95f);
        player.SetEditorInputOverride(true, 0f, 0f);
        s6CrabAnim = s6Crab1 != null ? s6Crab1.GetComponentInChildren<Animator>(true) : null;
        s6CrabBody = s6Crab1 != null ? s6Crab1.transform.Find("VisualPivot/Visual/SK_CE3631_Crab.ao/root/body") : null;
    }

    private void Step_06_CrabGameplay()
    {
        if (stepIndex == 0)
        {
            if (s6Crab1 != null)
            {
                s6MinX = Mathf.Min(s6MinX, s6Crab1.transform.position.x);
                s6MaxX = Mathf.Max(s6MaxX, s6Crab1.transform.position.x);
                if (s6CrabAnim != null)
                {
                    if (s6CrabAnim.GetBool("isMoving")) s6SawWalk = true;
                    else s6SawPause = true;
                }
                if (s6CrabBody != null)
                {
                    if (!s6HasStartBody) { s6StartBodyRot = s6CrabBody.localRotation; s6HasStartBody = true; }
                    s6MaxBodyAngle = Mathf.Max(s6MaxBodyAngle, Quaternion.Angle(s6StartBodyRot, s6CrabBody.localRotation));
                }
            }
            if (subTime >= 2.7f)
            {
                stepIndex = 1;
                subTime = 0f;
                if (s6Crab1 != null)
                    WarpPlayerClean(new Vector3(s6Crab1.transform.position.x, s6Crab1.transform.position.y + 2.8f, s6Crab1.transform.position.z));
            }
        }
        else if (stepIndex == 1)
        {
            if (s6Crab1 == null) s6StompOk = true;
            if (subTime >= 0.75f)
            {
                GameObject crabPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab");
                Vector3 c2Base = SampleGroundPos(TrailXAtZ(21f), 21f);
                s6Crab2 = Instantiate(crabPf, c2Base, Quaternion.identity).GetComponent<RunnerCrabPatrol>();
                Vector3 crabPos = s6Crab2.transform.position;
                Vector3 pBase = SampleGroundPos(crabPos.x, crabPos.z - 1.5f);
                WarpPlayerClean(new Vector3(crabPos.x, pBase.y + 0.95f, crabPos.z - 1.5f));
                player.SetEditorInputOverride(true, 0f, 1f, spinDown: true);
                stepIndex = 2;
                subTime = 0f;
            }
        }
        else if (stepIndex == 2)
        {
            player.SetEditorInputOverride(true, 0f, 1f, spinDown: false);
            if (s6Crab2 == null) s6SpinOk = true;
            if (subTime >= 0.65f)
            {
                float span = s6MaxX - s6MinX;
                bool ok = s6SawWalk && s6SawPause && span > 1.5f && s6MaxBodyAngle > 0.5f && s6StompOk && s6SpinOk;
                RecordCheck($"SCENARIO 6 Crab: walk={s6SawWalk} pause={s6SawPause} xSpan={span:F2}m boneDelta={s6MaxBodyAngle:F1}deg stomp={s6StompOk} spin={s6SpinOk}", ok);
                AdvancePhase();
            }
        }
    }

    // ---------------- Scenario 7: Grounded Death, Pit Death (no freeze), Checkpoint Respawn ----------------
    private void Setup_07_Deaths()
    {
        s7CheckpointPos = SampleGroundPos(TrailXAtZ(14f), 14f) + Vector3.up * 0.95f;
        game.SetCheckpoint(s7CheckpointPos);
        WarpPlayerClean(s7CheckpointPos);
        while (game.Masks > 0) game.TakeHit();
        player.SetEditorInputOverride(true, 0f, 0f);
    }

    private void Step_07_DeathsRespawn()
    {
        if (stepIndex == 0) // wait protection timer expiry
        {
            if (subTime >= 2.15f)
            {
                GameObject crabPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab");
                Vector3 cBase = SampleGroundPos(TrailXAtZ(16.5f), 16.5f);
                s7HitCrab = Instantiate(crabPf, cBase, Quaternion.identity);
                Vector3 cpos = s7HitCrab.transform.position;
                Vector3 pBase = SampleGroundPos(cpos.x, cpos.z - 1.6f);
                WarpPlayerClean(new Vector3(cpos.x, pBase.y + 0.95f, cpos.z - 1.6f));
                player.SetEditorInputOverride(true, 0f, 1f);
                stepIndex = 1;
                subTime = 0f;
            }
        }
        else if (stepIndex == 1) // hit enemy -> death -> respawn
        {
            if (playerAnim.GetCurrentAnimatorStateInfo(0).IsName("Death")) s7SawDeath = true;
            if (player.IsDead) player.SetEditorInputOverride(true, 0f, 0f);
            if (subTime >= 1.9f)
            {
                s7RespawnCpOk = !player.IsDead && Vector3.Distance(player.PhysicsPosition, s7CheckpointPos) < 1.5f;
                stepIndex = 2;
                subTime = 0f;
            }
        }
        else if (stepIndex == 2) // wait protection expiry before pit drop off gorge cliff at Z=52
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (subTime >= 2.2f)
            {
                Vector3 edge52 = SampleGroundPos(6.78f, 52f) + Vector3.up * 0.95f;
                WarpPlayerClean(edge52);
                player.SetEditorInputOverride(true, -1f, 0f);
                stepIndex = 3;
                subTime = 0f;
            }
        }
        else if (stepIndex == 3) // run off narrow gorge cliff (-X) -> pit death -> fall continuously -> respawn
        {
            if (player.IsDead)
            {
                player.SetEditorInputOverride(true, 0f, 0f);
                if (!playerRb.isKinematic && playerRb.linearVelocity.y < -1f) s7PitFallingOk = true;
                s7LowestPitY = Mathf.Min(s7LowestPitY, player.PhysicsPosition.y);
            }
            if ((s7PitFallingOk && !player.IsDead) || subTime >= 4.2f)
            {
                s7PitRespawnOk = !player.IsDead && Vector3.Distance(player.PhysicsPosition, s7CheckpointPos) < 2.0f;
                if (s7HitCrab != null) Destroy(s7HitCrab);
                bool ok = s7SawDeath && s7RespawnCpOk && s7PitFallingOk && s7LowestPitY < -3.7f && s7PitRespawnOk;
                RecordCheck($"SCENARIO 7 Deaths: hitDeath={s7SawDeath} respawnCP={s7RespawnCpOk} pitNotFrozen={s7PitFallingOk} lowestY={s7LowestPitY:F2}m pitRespawn={s7PitRespawnOk}", ok);
                AdvancePhase();
            }
        }
    }

    // ---------------- Scenario 8: Menu Save/Load & Clear Gem Requirement ----------------
    private void Step_08_MenuSaveGem()
    {
        if (player != null) player.SetEditorInputOverride(true, 0f, 0f);

        int prevHasSave = PlayerPrefs.GetInt(RunnerGame.KeyHasSave, 0);
        int prevLives = PlayerPrefs.GetInt(RunnerGame.KeyLives, 3);
        int prevGem = PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 1, 0);

        if (stepIndex == 0)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
            stepIndex = 1;
            subTime = 0f;
            return;
        }
        if (stepIndex == 1)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenu" || subTime < 0.25f) return;
            Button startBtn = GameObject.Find("PressStartButton")?.GetComponent<Button>();
            startBtn?.onClick.Invoke();
            stepIndex = 2;
            subTime = 0f;
            return;
        }
        if (stepIndex == 2)
        {
            if (subTime < 0.2f) return;
            Button newBtn = GameObject.Find("NewGameButton")?.GetComponent<Button>();
            newBtn?.onClick.Invoke();
            stepIndex = 3;
            subTime = 0f;
            return;
        }
        if (stepIndex == 3)
        {
            if (subTime < 0.2f) return;
            MainMenuController menu = FindAnyObjectByType<MainMenuController>();
            Button arcticBtn = GameObject.Find("ArcticAnticsButton")?.GetComponent<Button>();
            s8ResetOk = menu != null && arcticBtn != null
                && PlayerPrefs.GetInt(RunnerGame.KeyLives, 0) == 3
                && PlayerPrefs.GetInt(RunnerGame.KeyGemPrefix + 1, -1) == 0;
            arcticBtn?.onClick.Invoke();
            stepIndex = 4;
            subTime = 0f;
            return;
        }
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "ArcticAntics" || subTime < 0.25f) return;

        game = RunnerGame.Instance;
        player = FindAnyObjectByType<RunnerPlayerController>();
        if (game == null || player == null) return;

        bool nitroExcluded = game.TotalCountedCrates == s8InitialNonNitroCrates && s8InitialAllCrates > s8InitialNonNitroCrates && game.TotalCountedCrates >= 10;

        PlayerPrefs.SetInt(RunnerGame.KeyHasSave, prevHasSave);
        PlayerPrefs.SetInt(RunnerGame.KeyLives, prevLives);
        PlayerPrefs.SetInt(RunnerGame.KeyGemPrefix + 1, prevGem);
        PlayerPrefs.Save();

        bool ok = s8ResetOk && nitroExcluded;
        RecordCheck($"SCENARIO 8 Menu/Flow/Crates: realMenuAndNewGame={s8ResetOk} countedCrates={game.TotalCountedCrates}/{s8InitialNonNitroCrates} (all={s8InitialAllCrates})", ok);
        AdvancePhase();
    }

    private bool s8ResetOk;
    private int s8InitialAllCrates, s8InitialNonNitroCrates;

    // ---------------- Helpers ----------------
    private static float TrailXAtZ(float z)
    {
        if (z <= ArcticTrail[0].z) return ArcticTrail[0].x;
        for (int i = 1; i < ArcticTrail.Length; i++)
        {
            if (z <= ArcticTrail[i].z)
            {
                float t = Mathf.InverseLerp(ArcticTrail[i - 1].z, ArcticTrail[i].z, z);
                return Mathf.Lerp(ArcticTrail[i - 1].x, ArcticTrail[i].x, t);
            }
        }
        return ArcticTrail[ArcticTrail.Length - 1].x;
    }

    private static float TrailYAtZ(float z)
    {
        if (z <= ArcticTrail[0].z) return ArcticTrail[0].y;
        for (int i = 1; i < ArcticTrail.Length; i++)
        {
            if (z <= ArcticTrail[i].z)
            {
                float t = Mathf.InverseLerp(ArcticTrail[i - 1].z, ArcticTrail[i].z, z);
                return Mathf.Lerp(ArcticTrail[i - 1].y, ArcticTrail[i].y, t);
            }
        }
        return ArcticTrail[ArcticTrail.Length - 1].y;
    }

    private static Vector3 SampleGroundPos(float x, float z)
    {
        float approxY = TrailYAtZ(z);
        int mask = 1 << 6;
        if (Physics.Raycast(new Vector3(x, approxY + 3.0f, z), Vector3.down, out RaycastHit hit, 8.0f, mask, QueryTriggerInteraction.Ignore))
            return hit.point;
        return new Vector3(x, approxY, z);
    }

    // ---------------- Helpers ----------------
    private void WarpPlayerClean(Vector3 pos)
    {
        player.RespawnAt(pos);
        camFollow?.ResetToTarget();
    }

    private void BeginRecord(string folderName)
    {
        if (!recordFrames) return;
        currentClipDir = Path.Combine(PlayModeGameplayVerifier.CaptureRoot, folderName);
        Directory.CreateDirectory(currentClipDir);
        frameCounter = 0;
        recording = true;
    }

    private void EndRecord()
    {
        recording = false;
        currentClipDir = null;
    }

    private void RecordCheck(string summary, bool passed)
    {
        if (!passed) failures++;
        string line = (passed ? "[PASS] " : "[FAIL] ") + summary;
        WriteLog(line);
        Debug.Log("[PlayModeV2] " + line);
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindChildRecursive(root.GetChild(i), targetName);
            if (hit != null) return hit;
        }
        return null;
    }
}
#endif
