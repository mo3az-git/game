using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor-only end-to-end walkthrough driver for Phase 3 verification.
/// Plays Level1.unity and Level2.unity from Start to Finish using ONLY
/// RunnerPlayerController.SetEditorInputOverride (zero teleportation, zero temp test objects).
/// Uses EditorPrefs across Unity Domain Reloads and waits for idle AssetDatabase before entering Play Mode.
/// </summary>
[InitializeOnLoad]
public static class EndToEndWalkthroughVerifier
{
    private const string ActiveKey = "CrashRunner_Walkthrough_Active";
    private const string RecordKey = "CrashRunner_Walkthrough_Record";
    private const string LevelIdxKey = "CrashRunner_Walkthrough_LevelIdx";
    private const string PhaseKey = "CrashRunner_Walkthrough_Phase"; // 0=PendingOpenPlay, 1=Driving, 2=PendingNext
    private const string PassedListKey = "CrashRunner_Walkthrough_Summary";

    private static float simElapsed;
    private static float lastHeartbeat;
    private static float completeHold;
    private static float jumpHoldRemaining;
    private static float lastProgressZ;
    private static float stuckTimer;
    private static int framesCaptured;
    private static string captureFolder;
    private static int groundMask;
    private static bool assembliesLocked;

    private static readonly string[] LevelScenes =
    {
        "Assets/Scenes/ArcticAntics.unity"
    };

    private static readonly List<Vector3> GuidePoints = new List<Vector3>();

    static EndToEndWalkthroughVerifier()
    {
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Crash Runner/Phase 3/Run End-to-End Walkthrough (Logic)")]
    public static void RunLogicOnly() => StartWalkthrough(false);

    [MenuItem("Crash Runner/Phase 3/Run End-to-End Walkthrough (Record Videos)")]
    public static void RunWithVideoRecording() => StartWalkthrough(true);

    private static void StartWalkthrough(bool record)
    {
        EditorPrefs.DeleteKey("CrashV2_PendingLaunch");
        EditorPrefs.DeleteKey("CrashV2_RunPlayModeVerify");

        PlayerPrefs.SetInt(RunnerGame.KeyLives, 5);
        PlayerPrefs.Save();

        EditorPrefs.SetBool(ActiveKey, true);
        EditorPrefs.SetBool(RecordKey, record);
        EditorPrefs.SetInt(LevelIdxKey, 0);
        EditorPrefs.SetInt(PhaseKey, 0);
        EditorPrefs.SetString(PassedListKey, "");
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (!EditorPrefs.GetBool(ActiveKey, false)) return;

        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            if (!assembliesLocked)
            {
                EditorApplication.LockReloadAssemblies();
                assembliesLocked = true;
            }
            int idx = EditorPrefs.GetInt(LevelIdxKey, 0);
            bool record = EditorPrefs.GetBool(RecordKey, false);

            EditorPrefs.SetInt(PhaseKey, 1);
            simElapsed = 0f;
            lastHeartbeat = 0f;
            completeHold = 0f;
            jumpHoldRemaining = 0f;
            stuckTimer = 0f;
            lastProgressZ = -999f;
            framesCaptured = 0;
            groundMask = LayerMask.GetMask("Ground");
            if (groundMask == 0) groundMask = 1 << 6;

            if (record)
            {
                string lvlName = "arctic_antics_walkthrough";
                captureFolder = Path.Combine(Application.dataPath, "..", "scratch", "walkthrough_frames", lvlName);
                Directory.CreateDirectory(captureFolder);
                Time.captureFramerate = 15;
            }
            else
            {
                captureFolder = null;
                Time.captureFramerate = 0;
            }

            BuildReadOnlyGuidePoints();
            Debug.Log($"[Walkthrough] Entered PlayMode Level {idx + 1}, guides={GuidePoints.Count}, record={record}");
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            Time.captureFramerate = 0;
            if (assembliesLocked)
            {
                EditorApplication.UnlockReloadAssemblies();
                assembliesLocked = false;
            }
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            if (EditorPrefs.GetInt(PhaseKey, -1) == 2)
            {
                int nextIdx = EditorPrefs.GetInt(LevelIdxKey, 0) + 1;
                if (nextIdx < LevelScenes.Length)
                {
                    EditorPrefs.SetInt(LevelIdxKey, nextIdx);
                    EditorPrefs.SetInt(PhaseKey, 0); // Pending launch when Unity is idle
                }
                else
                {
                    FinishAllAndQuit(0);
                }
            }
        }
    }

    private static void BuildReadOnlyGuidePoints()
    {
        GuidePoints.Clear();
        var pts = new List<Vector3>();
        foreach (RunnerCoin wf in UnityEngine.Object.FindObjectsByType<RunnerCoin>())
            if (wf != null) pts.Add(wf.transform.position);
        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
            if (cc != null && cc.Type != CrateType.Nitro) pts.Add(cc.transform.position);
        foreach (RunnerCrabPatrol crab in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
            if (crab != null) pts.Add(crab.transform.position);
        GameObject finish = GameObject.FindWithTag("Finish");
        if (finish != null) pts.Add(finish.transform.position);

        pts.Sort((a, b) => a.z.CompareTo(b.z));

        foreach (Vector3 p in pts)
        {
            if (GuidePoints.Count == 0 || p.z - GuidePoints[GuidePoints.Count - 1].z >= 1.5f)
                GuidePoints.Add(p);
        }
    }

    private static void OnEditorUpdate()
    {
        if (!EditorPrefs.GetBool(ActiveKey, false)) return;

        int phase = EditorPrefs.GetInt(PhaseKey, -1);

        // Phase 0: wait until AssetDatabase/Compiler idle, then open target scene and enter PlayMode
        if (phase == 0)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (EditorApplication.isPlaying)
                return;

            int idx = EditorPrefs.GetInt(LevelIdxKey, 0);
            bool record = EditorPrefs.GetBool(RecordKey, false);
            EditorSceneManager.OpenScene(LevelScenes[idx], OpenSceneMode.Single);

            if (record)
            {
                ResizeMainGameView();
                string lvlName = "arctic_antics_walkthrough";
                string dir = Path.Combine(Application.dataPath, "..", "scratch", "walkthrough_frames", lvlName);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
            }

            EditorApplication.isPlaying = true;
            return;
        }

        if (phase == 1 && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Walkthrough] PlayMode interrupted by domain reload/compile; relaunching current level cleanly.");
            EditorPrefs.SetInt(PhaseKey, 0);
            return;
        }

        if (phase != 1 || !EditorApplication.isPlaying) return;

        RunnerGame anyGame = UnityEngine.Object.FindAnyObjectByType<RunnerGame>();
        if (RunnerGame.Instance == null && anyGame != null)
        {
            Debug.LogWarning("[Walkthrough] Detected mid-PlayMode domain reload; restarting current level cleanly.");
            EditorPrefs.SetInt(PhaseKey, 0);
            EditorApplication.isPlaying = false;
            return;
        }

        RunnerGame game = RunnerGame.Instance;
        RunnerPlayerController player = UnityEngine.Object.FindAnyObjectByType<RunnerPlayerController>();
        if (game == null || player == null) return;

        // Protect against Domain Reload race where EnteredPlayMode hasn't rebuilt guides yet
        if (GuidePoints.Count == 0)
            BuildReadOnlyGuidePoints();

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        simElapsed += dt;

        bool recordFrames = EditorPrefs.GetBool(RecordKey, false);
        if (recordFrames && !string.IsNullOrEmpty(captureFolder))
        {
            string framePath = Path.Combine(captureFolder, $"frame_{framesCaptured:D5}.png");
            ScreenCapture.CaptureScreenshot(framePath, 1);
            framesCaptured++;
        }

        if (simElapsed - lastHeartbeat >= 3.0f)
        {
            lastHeartbeat = simElapsed;
            int idx = EditorPrefs.GetInt(LevelIdxKey, 0);
            Debug.Log($"[Walkthrough] L{idx + 1} t={simElapsed:F1}s pos={player.transform.position:F2} grounded={player.IsCurrentlyGrounded} crates={game.CratesBroken}/{game.TotalCountedCrates} wumpa={game.WumpaFruit} lives={game.Lives}");
        }

        if (game.State == RunnerGame.GameState.LevelComplete)
        {
            player.SetEditorInputOverride(false);
            completeHold += dt;
            if (recordFrames && completeHold < 0.85f)
                return;

            int idx = EditorPrefs.GetInt(LevelIdxKey, 0);
            string report = $"Level{idx + 1}_PASS(time={simElapsed:F1}s,lives={game.Lives},wumpa={game.WumpaFruit},crates={game.CratesBroken}/{game.TotalCountedCrates},frames={framesCaptured})";
            Debug.Log($"[Walkthrough] {report}");
            AppendSummary(report);
            EditorPrefs.SetInt(PhaseKey, 2);
            EditorApplication.isPlaying = false;
            return;
        }

        if (game.State == RunnerGame.GameState.GameOver || simElapsed > 65f)
        {
            player.SetEditorInputOverride(false);
            int idx = EditorPrefs.GetInt(LevelIdxKey, 0);
            string failMsg = $"Level{idx + 1}_FAIL(pos={player.transform.position},time={simElapsed:F1}s,state={game.State},crates={game.CratesBroken}/{game.TotalCountedCrates})";
            Debug.LogError($"[Walkthrough] {failMsg}");
            AppendSummary(failMsg);
            EditorApplication.isPlaying = false;
            FinishAllAndQuit(1);
            return;
        }

        DrivePlayerNaturally(player, dt);
    }

    private static void DrivePlayerNaturally(RunnerPlayerController player, float dt)
    {
        Vector3 pos = player.transform.position;

        if (pos.z > lastProgressZ + 0.3f)
        {
            lastProgressZ = pos.z;
            stuckTimer = 0f;
        }
        else
        {
            stuckTimer += dt;
        }

        float targetX = 0f;
        GameObject finish = GameObject.FindWithTag("Finish");
        float finishZ = finish != null ? finish.transform.position.z : 200f;
        float finishX = finish != null ? finish.transform.position.x : 0f;

        if (pos.z > finishZ - 5f)
        {
            targetX = finishX;
        }
        else
        {
            for (int i = 0; i < GuidePoints.Count; i++)
            {
                if (GuidePoints[i].z >= pos.z + 1.5f)
                {
                    targetX = GuidePoints[i].x;
                    break;
                }
            }
        }

        // Route safely around Nitro crates and jump over ahead crabs if spin just ended
        bool crabAheadNeedJump = false;
        foreach (RunnerCrabPatrol crab in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
        {
            if (crab == null || !crab.gameObject.activeInHierarchy) continue;
            Vector3 cd = crab.transform.position - pos;
            if (cd.z > 0.3f && cd.z < 3.4f && Mathf.Abs(cd.x) < 1.35f)
            {
                crabAheadNeedJump = true;
                break;
            }
        }

        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
        {
            if (cc == null || cc.IsBroken) continue;
            Vector3 d = cc.transform.position - pos;
            if (cc.Type == CrateType.Nitro && d.z > -0.8f && d.z < 4.5f && Mathf.Abs(d.x) < 1.85f)
            {
                targetX = cc.transform.position.x > 0f ? cc.transform.position.x - 2.6f : cc.transform.position.x + 2.6f;
                break;
            }
            if (cc.Type == CrateType.TNT && d.z > -0.4f && d.z < 2.2f && Mathf.Abs(d.x) < 1.25f)
            {
                targetX = cc.transform.position.x >= 0f ? cc.transform.position.x - 1.65f : cc.transform.position.x + 1.65f;
                break;
            }
        }

        float horiz = Mathf.Clamp((targetX - pos.x) * 1.65f, -1f, 1f);
        float vert = 1.0f;

        Vector3 moveDir = new Vector3(horiz * 0.4f, 0f, 1f).normalized;
        bool needJump = false;
        if (player.IsCurrentlyGrounded)
        {
            bool roofOverhead = Physics.Raycast(pos + Vector3.up * 1.25f, Vector3.up, 3.0f, groundMask, QueryTriggerInteraction.Ignore);

            Vector3 probeFar = pos + moveDir * 0.85f + Vector3.up * 1.1f;
            bool groundAhead = Physics.Raycast(probeFar, Vector3.down, 2.35f, groundMask, QueryTriggerInteraction.Ignore);
            if (!groundAhead && !roofOverhead)
                needJump = true;

            Vector3 chestOrigin = pos + Vector3.up * 0.45f;
            if (!roofOverhead && Physics.Raycast(chestOrigin, moveDir, out RaycastHit frontHit, 1.35f, groundMask, QueryTriggerInteraction.Ignore))
            {
                if (frontHit.collider.GetComponentInParent<CrashCrate>() == null)
                    needJump = true;
            }

            if (crabAheadNeedJump && !roofOverhead)
                needJump = true;

            if (stuckTimer > 0.65f)
            {
                if (!roofOverhead) needJump = true;
                horiz = Mathf.Clamp((finishX - pos.x) * 0.9f, -1f, 1f);
                stuckTimer = 0f;
            }
        }

        bool jumpDown = false;
        if (needJump && jumpHoldRemaining <= 0f)
        {
            jumpDown = true;
            jumpHoldRemaining = 0.42f;
        }
        bool jumpHeld = jumpHoldRemaining > 0f;
        if (jumpHoldRemaining > 0f) jumpHoldRemaining -= dt;

        bool spinDown = false;
        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
        {
            if (cc == null || cc.IsBroken || cc.Type == CrateType.Nitro) continue;
            if (Vector3.Distance(pos, cc.transform.position) < 2.15f)
            {
                spinDown = true;
                break;
            }
        }
        if (!spinDown)
        {
            foreach (RunnerCrabPatrol crab in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
            {
                if (crab == null || !crab.gameObject.activeInHierarchy) continue;
                if (Vector3.Distance(pos, crab.transform.position) < 2.25f)
                {
                    spinDown = true;
                    break;
                }
            }
        }

        player.SetEditorInputOverride(true, horiz, vert, jumpDown, jumpHeld, spinDown);
    }

    private static void AppendSummary(string line)
    {
        string prev = EditorPrefs.GetString(PassedListKey, "");
        EditorPrefs.SetString(PassedListKey, string.IsNullOrEmpty(prev) ? line : prev + " | " + line);
    }

    private static void FinishAllAndQuit(int exitCode)
    {
        if (assembliesLocked)
        {
            EditorApplication.UnlockReloadAssemblies();
            assembliesLocked = false;
        }
        string summary = EditorPrefs.GetString(PassedListKey, "");
        EditorPrefs.DeleteKey(ActiveKey);
        EditorPrefs.DeleteKey(RecordKey);
        EditorPrefs.DeleteKey(LevelIdxKey);
        EditorPrefs.DeleteKey(PhaseKey);
        Time.captureFramerate = 0;

        if (exitCode == 0)
            Debug.Log($"[Walkthrough] ALL COMPLETE SUCCESS: {summary}");
        else
            Debug.LogError($"[Walkthrough] FAILED: {summary}");

        EditorApplication.Exit(exitCode);
    }

    private static void ResizeMainGameView()
    {
        System.Reflection.Assembly edAsm = typeof(EditorWindow).Assembly;
        Type gvType = edAsm.GetType("UnityEditor.GameView");
        if (gvType == null) return;
        EditorWindow gv = EditorWindow.GetWindow(gvType, false, "Game", true);
        if (gv != null)
        {
            gv.maximized = false;
            gv.position = new Rect(40, 40, 1280, 760);
            gv.Repaint();
        }
    }
}
