#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor-only video capture harness to record the unmodified current project at 1920x1080 30 FPS
/// using real gameplay camera, UI buttons, and player controls (zero teleportation, zero temp test objects,
/// zero counter edits, zero invincibility).
/// </summary>
[InitializeOnLoad]
public static class GameplayReviewRecorder
{
    private const string ActiveKey = "CrashReview_Active";
    private const string ModeKey = "CrashReview_Mode";      // 1=Batch1(1-3), 2=Batch2(4-6), 3=Batch3(7-9), or single 101..109
    private const string IndexKey = "CrashReview_Idx";
    private const string PhaseKey = "CrashReview_Phase";    // 0=PendingOpenPlay, 1=Running, 2=AdvanceNext

    private static bool assembliesLocked;
    private static int currentVideoId;
    private static float simTime;
    private static float stateTimer;
    private static int subStep;
    private static int frameCount;
    private static float lastTelemetryLog;
    private static float jumpHoldTimer;
    private static float lastZ;
    private static float stuckTime;
    private static bool waitOverlayShown;
    private static string frameDir;
    private static string telemetryPath;
    private static int groundMask;
    private static Camera inspectCam;

    private static readonly string[] VideoNames =
    {
        "",
        "01_Full_Gameplay_Walkthrough",
        "02_Movement_And_Camera",
        "03_Jump_And_Collisions",
        "04_Character_Animations",
        "05_Crates_And_Destruction",
        "06_Enemies_And_Combat",
        "07_Death_And_Respawn",
        "08_UI_And_Menus",
        "09_Map_Inspection"
    };

    static GameplayReviewRecorder()
    {
        EditorApplication.update += OnEditorUpdate;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Crash Runner/Review/Record Batch 1 (Videos 01-03)")]
    public static void RecordBatch1() => StartRun(1);

    [MenuItem("Crash Runner/Review/Record Batch 2 (Videos 04-06)")]
    public static void RecordBatch2() => StartRun(2);

    [MenuItem("Crash Runner/Review/Record Videos 05,06,08")]
    public static void RecordVideos568() => StartRun(6);

    [MenuItem("Crash Runner/Review/Record Videos 05-08")]
    public static void RecordVideos5678() => StartRun(5);

    [MenuItem("Crash Runner/Review/Record Batch 3 (Videos 07-09)")]
    public static void RecordBatch3() => StartRun(3);

    private static void StartRun(int batchMode)
    {
        EditorPrefs.DeleteKey("CrashV2_PendingLaunch");
        EditorPrefs.DeleteKey("CrashV2_RunPlayModeVerify");
        EditorPrefs.DeleteKey("CrashRunner_Walkthrough_Active");

        int firstVid = batchMode == 1 ? 1 : (batchMode == 2 ? 4 : (batchMode == 3 ? 7 : (batchMode == 5 ? 5 : (batchMode == 6 ? 5 : batchMode - 100))));
        PlayerPrefs.SetInt(RunnerGame.KeyLives, 3);
        PlayerPrefs.SetInt(RunnerGame.KeyHasSave, 0);
        PlayerPrefs.DeleteKey(RunnerGame.KeyGemPrefix + 1);
        PlayerPrefs.Save();

        EditorPrefs.SetBool(ActiveKey, true);
        EditorPrefs.SetInt(ModeKey, batchMode);
        EditorPrefs.SetInt(IndexKey, firstVid);
        EditorPrefs.SetInt(PhaseKey, 0);
    }

    private static int EndVideoForMode(int mode)
    {
        if (mode == 1) return 3;
        if (mode == 2) return 6;
        if (mode == 3) return 9;
        if (mode == 5 || mode == 6) return 8;
        return mode - 100;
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

            currentVideoId = EditorPrefs.GetInt(IndexKey, 1);
            EditorPrefs.SetInt(PhaseKey, 1);
            simTime = 0f;
            stateTimer = 0f;
            subStep = 0;
            frameCount = 0;
            lastTelemetryLog = -1f;
            jumpHoldTimer = 0f;
            stuckTime = 0f;
            lastZ = -999f;
            waitOverlayShown = false;
            inspectCam = null;
            groundMask = LayerMask.GetMask("Ground");
            if (groundMask == 0) groundMask = 1 << 6;

            string vName = VideoNames[currentVideoId];
            string outRoot = Path.Combine(Application.dataPath, "..", "scratch", "gameplay-review");
            frameDir = Path.Combine(outRoot, "frames", vName);
            telemetryPath = Path.Combine(outRoot, $"telemetry_{vName}.txt");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);
            File.WriteAllText(telemetryPath, $"# Telemetry {vName} ({SceneManager.GetActiveScene().name})\n");

            Application.runInBackground = true;
            Time.captureFramerate = 30;

            var host = new GameObject("ReviewPlaybackDriver");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<ReviewPlaybackDriver>();
            Debug.Log($"[ReviewRec] Started Video {currentVideoId}: {vName}");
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
                int vid = EditorPrefs.GetInt(IndexKey, 1);
                int mode = EditorPrefs.GetInt(ModeKey, 1);
                int maxVid = EndVideoForMode(mode);
                if (vid < maxVid)
                {
                    int nextVid = (mode == 6 && vid == 6) ? 8 : (vid + 1);
                    EditorPrefs.SetInt(IndexKey, nextVid);
                    EditorPrefs.SetInt(PhaseKey, 0);
                }
                else
                {
                    FinishAll();
                }
            }
        }
    }

    private static void OnEditorUpdate()
    {
        if (!EditorPrefs.GetBool(ActiveKey, false)) return;
        int phase = EditorPrefs.GetInt(PhaseKey, -1);

        if (phase == 0)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)
                return;

            int vid = EditorPrefs.GetInt(IndexKey, 1);
            PlayerPrefs.SetInt(RunnerGame.KeyLives, 3);
            if (vid == 1 || vid == 8)
            {
                PlayerPrefs.SetInt(RunnerGame.KeyHasSave, 0);
                PlayerPrefs.DeleteKey(RunnerGame.KeyGemPrefix + 1);
            }
            PlayerPrefs.Save();

            string startScene = (vid == 1 || vid == 8) ? "Assets/Scenes/MainMenu.unity" : "Assets/Scenes/ArcticAntics.unity";
            EditorSceneManager.OpenScene(startScene, OpenSceneMode.Single);
            ConfigureGameView1080p();
            EditorApplication.isPlaying = true;
            return;
        }
    }

    internal static void StepFrameFromDriver()
    {
        if (!EditorPrefs.GetBool(ActiveKey, false) || EditorPrefs.GetInt(PhaseKey, -1) != 1 || !EditorApplication.isPlaying)
            return;

        float dt = 1f / 30f;
        simTime += dt;
        stateTimer += dt;

        var player = UnityEngine.Object.FindAnyObjectByType<RunnerPlayerController>();
        var rb = player != null ? player.GetComponent<Rigidbody>() : null;
        if (simTime - lastTelemetryLog >= 0.5f)
        {
            lastTelemetryLog = simTime;
            string pInfo = player != null && rb != null
                ? $"pos=({player.PhysicsPosition.x:F2},{player.PhysicsPosition.y:F2},{player.PhysicsPosition.z:F2}) vel=({rb.linearVelocity.x:F2},{rb.linearVelocity.y:F2},{rb.linearVelocity.z:F2}) grd={player.IsCurrentlyGrounded} spin={player.IsSpinning} dead={player.IsDead}"
                : $"scene={SceneManager.GetActiveScene().name}";
            var g = RunnerGame.Instance;
            string gInfo = g != null ? $" state={g.State} lives={g.Lives} wumpa={g.WumpaFruit} masks={g.Masks} crates={g.CratesBroken}/{g.TotalCountedCrates}" : "";
            LogTel($"[{simTime:F2}s f={frameCount}] sub={subStep} {pInfo}{gInfo}");
        }

        bool done = DriveScenario(currentVideoId, player, rb, dt);
        if (done)
        {
            if (player != null) player.SetEditorInputOverride(false);
            LogTel($"[DONE {simTime:F2}s frames={frameCount}]");
            EditorPrefs.SetInt(PhaseKey, 2);
            EditorApplication.isPlaying = false;
        }
    }

    internal static void CaptureFrameFromDriver()
    {
        if (!EditorPrefs.GetBool(ActiveKey, false) || EditorPrefs.GetInt(PhaseKey, -1) != 1 || !EditorApplication.isPlaying)
            return;
        if (!string.IsNullOrEmpty(frameDir))
        {
            string fPath = Path.Combine(frameDir, $"f_{frameCount:D5}.png");
            ScreenCapture.CaptureScreenshot(fPath, 1);
            frameCount++;
        }
    }

    public sealed class ReviewPlaybackDriver : MonoBehaviour
    {
        private void Update() => StepFrameFromDriver();
        private void LateUpdate() => CaptureFrameFromDriver();
    }

    private static bool DriveScenario(int vid, RunnerPlayerController player, Rigidbody rb, float dt)
    {
        switch (vid)
        {
            case 1: return Drive01_FullWalkthrough(player, dt);
            case 2: return Drive02_MovementAndCamera(player, dt);
            case 3: return Drive03_JumpAndCollisions(player, dt);
            case 4: return Drive04_CharacterAnimations(player, dt);
            case 5: return Drive05_CratesAndDestruction(player, dt);
            case 6: return Drive06_EnemiesAndCombat(player, dt);
            case 7: return Drive07_DeathAndRespawn(player, dt);
            case 8: return Drive08_UIAndMenus(player, dt);
            case 9: return Drive09_MapInspection(player, dt);
            default: return true;
        }
    }

    // ---------- 01: MainMenu -> Arctic Antics continuous run ----------
    private static bool Drive01_FullWalkthrough(RunnerPlayerController player, float dt)
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            if (menu == null) return simTime > 10f;
            if (subStep == 0 && stateTimer >= 1.5f) { ClickButton("PressStartButton"); subStep = 1; stateTimer = 0f; }
            else if (subStep == 1 && stateTimer >= 1.2f) { ClickButton("NewGameButton"); subStep = 2; stateTimer = 0f; }
            else if (subStep == 2 && stateTimer >= 1.2f) { ClickButton("ArcticAnticsButton"); subStep = 3; stateTimer = 0f; }
            return false;
        }

        var g = RunnerGame.Instance;
        if (player == null || g == null) return simTime > 55f;

        if (g.State == RunnerGame.GameState.LevelComplete)
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (subStep != 99) { subStep = 99; stateTimer = 0f; }
            return stateTimer >= 2.0f;
        }
        if (g.State == RunnerGame.GameState.GameOver)
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (subStep != 98) { subStep = 98; stateTimer = 0f; }
            return stateTimer >= 2.0f;
        }

        // Play naturally with trail target & reaction (no retries/teleports/cheats)
        Vector3 pos = player.PhysicsPosition;
        float tx = TrailX(pos.z + 3.0f);
        DriveNaturalPlayToward(player, pos, tx, allowSpin: true, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
        return simTime >= 45f;
    }

    // ---------- 02: Movement in all dirs, turns, stops, slopes, camera clipping ----------
    private static bool Drive02_MovementAndCamera(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 25f;
        if (subStep == 0) { player.SetEditorInputOverride(true, 0f, 1f); if (stateTimer >= 1.4f) NextStep(1); } // Fwd
        else if (subStep == 1) { player.SetEditorInputOverride(true, 0f, 0f); if (stateTimer >= 0.7f) NextStep(2); } // Coasting stop
        else if (subStep == 2) { player.SetEditorInputOverride(true, 1f, 0f); if (stateTimer >= 0.8f) NextStep(3); } // Right
        else if (subStep == 3) { player.SetEditorInputOverride(true, -1f, 0f); if (stateTimer >= 0.8f) NextStep(4); } // Left
        else if (subStep == 4) { player.SetEditorInputOverride(true, 0f, -1f); if (stateTimer >= 0.9f) NextStep(5); } // Backward
        else if (subStep == 5) { player.SetEditorInputOverride(true, 0.7f, 0.7f); if (stateTimer >= 1.2f) NextStep(6); } // Diagonal up slope
        else if (subStep == 6)
        {
            // Follow snow canyon hugging right bank -> shows slope grounded flicker & lateral camera lag
            Vector3 p = player.PhysicsPosition;
            float tx = TrailX(p.z + 2.5f) + 2.2f;
            float h = Mathf.Clamp((tx - p.x) * 1.4f, -1f, 1f);
            player.SetEditorInputOverride(true, h, 1f);
            if (p.z >= 48f || stateTimer >= 6.5f) NextStep(7);
        }
        else if (subStep == 7)
        {
            // Narrow canyon archway & sharp Z=80..92 curve hugging left cliff wall -> camera wall clipping!
            Vector3 p = player.PhysicsPosition;
            float tx = TrailX(p.z + 2.5f) - 1.8f;
            float h = Mathf.Clamp((tx - p.x) * 1.4f, -1f, 1f);
            player.SetEditorInputOverride(true, h, 1f);
            if (p.z >= 91f || stateTimer >= 7.0f) NextStep(8);
        }
        else
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            return stateTimer >= 1.2f;
        }
        return simTime >= 25f;
    }

    // ---------- 03: Short/full jumps, slope jumps, walls, narrow archway & cliff edges ----------
    private static bool Drive03_JumpAndCollisions(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 24f;
        if (subStep == 0) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpDown: true, jumpHeld: true); NextStep(1); } // Short hop
        else if (subStep == 1) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpHeld: stateTimer < 0.05f); if (stateTimer >= 1.1f) NextStep(2); }
        else if (subStep == 2) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpDown: true, jumpHeld: true); NextStep(3); } // Full hold jump
        else if (subStep == 3) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpHeld: stateTimer < 0.55f); if (stateTimer >= 1.5f) NextStep(4); }
        else if (subStep == 4)
        {
            // Push against left steep snow chute/wall to inspect wall collision & climbing behavior
            player.SetEditorInputOverride(true, -0.85f, 0.6f, jumpDown: ((int)(stateTimer * 2f) % 2 == 0) && player.IsCurrentlyGrounded, jumpHeld: true);
            if (stateTimer >= 3.5f) NextStep(5);
        }
        else if (subStep == 5)
        {
            // Run along uphill canyon toward stone fortress archway & test jump while moving uphill
            Vector3 p = player.PhysicsPosition;
            float h = Mathf.Clamp((TrailX(p.z + 2f) - p.x) * 1.5f, -1f, 1f);
            bool j = stateTimer > 1.0f && stateTimer < 1.1f;
            player.SetEditorInputOverride(true, h, 1f, jumpDown: j, jumpHeld: stateTimer >= 1.0f && stateTimer < 1.6f);
            if (p.z >= 62f || stateTimer >= 7.5f) NextStep(6);
        }
        else if (subStep == 6)
        {
            // Run sideways off ledge / test steep upper wall collider
            player.SetEditorInputOverride(true, -0.7f, 0.6f, jumpDown: stateTimer < 0.06f, jumpHeld: true);
            if (stateTimer >= 3.0f) return true;
        }
        return simTime >= 24f;
    }

    // ---------- 04: All Character Animations in real gameplay camera ----------
    private static bool Drive04_CharacterAnimations(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 24f;
        if (subStep == 0) { player.SetEditorInputOverride(true, 0f, 0f); if (stateTimer >= 7.2f) NextStep(1); } // Idle + Idle_Special
        else if (subStep == 1)
        {
            // Gradual accel -> full run -> turn toward camera -> run back
            float f = Mathf.Clamp01(stateTimer / 1.0f);
            player.SetEditorInputOverride(true, 0.4f * f, 0.9f * f);
            if (stateTimer >= 2.2f) NextStep(2);
        }
        else if (subStep == 2) { player.SetEditorInputOverride(true, -0.4f, -0.9f); if (stateTimer >= 1.6f) NextStep(3); } // Turn towards camera
        else if (subStep == 3) { player.SetEditorInputOverride(true, 0f, 0f); if (stateTimer >= 0.8f) NextStep(4); } // Stop -> Idle
        else if (subStep == 4) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpDown: true, jumpHeld: true); NextStep(5); } // Jump -> Fall -> Land
        else if (subStep == 5) { player.SetEditorInputOverride(true, 0.45f, 0.85f, jumpHeld: stateTimer < 0.45f); if (stateTimer >= 1.7f) NextStep(6); }
        else if (subStep == 6) { player.SetEditorInputOverride(true, 0f, 0.3f, spinDown: true); NextStep(7); } // Spin ground
        else if (subStep == 7) { player.SetEditorInputOverride(true, 0f, 0.3f); if (stateTimer >= 1.1f) NextStep(8); }
        else if (subStep == 8)
        {
            // Walk directly into Crab 1 (no masks) for Death animation
            Vector3 p = player.PhysicsPosition;
            RunnerCrabPatrol crab = NearestCrab(p);
            if (player.IsDead) { player.SetEditorInputOverride(true, 0f, 0f); NextStep(9); return false; }
            Vector3 tgt = crab != null ? crab.transform.position : new Vector3(TrailX(20f), p.y, 20f);
            Vector2 dir = new Vector2(tgt.x - p.x, tgt.z - p.z).normalized;
            player.SetEditorInputOverride(true, dir.x, dir.y);
            if (stateTimer >= 5.5f) return true;
        }
        else if (subStep == 9) { player.SetEditorInputOverride(true, 0f, 0f); return stateTimer >= 1.8f; }
        return simTime >= 24f;
    }

    // ---------- 05: All 7 crate types, rewards, TNT countdown, Nitro ----------
    private static bool Drive05_CratesAndDestruction(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 38f;
        Vector3 p = player.PhysicsPosition;

        // Visit crates sequentially in real level order:
        // subStep 0: Z=10 crates (Wumpa, Basic, AkuAku)
        // subStep 1: Z=30 Nitro touch!
        // subStep 2: Z=56 crates (Checkpoint, Basic, Wumpa)
        // subStep 3: Z=71 TNT -> wait 3.5s at safe distance to film 3-2-1 blast + Basic chain!
        // subStep 4: Z=90 crates (Wumpa, Life)
        if (subStep == 0)
        {
            CrashCrate c10 = FindNextIntactCrate(p.z, 13f, excludeNitro: true);
            if (c10 == null) { NextStep(1); return false; }
            SteerToTargetAndBreak(player, p, c10.transform.position, spinDist: 2.0f, dt: dt);
            if (stateTimer >= 6.5f) NextStep(1);
        }
        else if (subStep == 1)
        {
            CrashCrate nitro = FindCrateByType(CrateType.Nitro, maxZ: 36f);
            if (nitro == null || nitro.IsBroken) { NextStep(2); return false; }
            float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(nitro.transform.position.x, nitro.transform.position.z));
            if (p.z < 24f)
            {
                DriveNaturalPlayToward(player, p, TrailX(p.z + 2f) - 2.0f, allowSpin: true, avoidNitro: false, avoidCrabUnlessSpin: true, dt: dt);
            }
            else if (dist < 4.8f && (RunnerGame.Instance != null && RunnerGame.Instance.IsProtected))
            {
                player.SetEditorInputOverride(true, 0f, 0f); // Wait for blink protection expiry before Nitro touch
            }
            else
            {
                Vector2 dir = new Vector2(nitro.transform.position.x - p.x, nitro.transform.position.z - p.z).normalized;
                player.SetEditorInputOverride(true, dir.x, dir.y);
            }
            if (stateTimer >= 8.0f) NextStep(2);
        }
        else if (subStep == 2)
        {
            CrashCrate c56 = FindNextIntactCrate(p.z, 60f, excludeNitro: true);
            if (c56 == null) { NextStep(3); return false; }
            DriveNaturalPlayToward(player, p, c56.transform.position.x, allowSpin: Vector3.Distance(p, c56.transform.position) < 2.2f, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
            if (stateTimer >= 9.0f) NextStep(3);
        }
        else if (subStep == 3)
        {
            CrashCrate tnt = FindCrateByType(CrateType.TNT, maxZ: 76f);
            if (tnt != null && !tnt.IsBroken)
            {
                // Run up & light TNT, then back up to show DangerCircle & 3-2-1 countdown
                float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(tnt.transform.position.x, tnt.transform.position.z));
                Vector2 dir = new Vector2(tnt.transform.position.x - p.x, tnt.transform.position.z - p.z).normalized;
                if (dist > 3.2f)
                    DriveNaturalPlayToward(player, p, tnt.transform.position.x, allowSpin: false, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
                else
                    player.SetEditorInputOverride(true, dir.x, dir.y, spinDown: dist < 2.2f);
                if (stateTimer >= 8.0f) NextStep(4);
            }
            else
            {
                // Back up gently outside blast circle & watch TNT explode
                if (p.z > 67.5f && stateTimer < 1.2f)
                    player.SetEditorInputOverride(true, -0.3f, -1f);
                else
                    player.SetEditorInputOverride(true, 0f, 0f);
                if (stateTimer >= 4.2f) NextStep(4);
            }
        }
        else if (subStep == 4)
        {
            CrashCrate c90 = FindNextIntactCrate(p.z, 93f, excludeNitro: true);
            if (c90 == null && stateTimer > 1.5f) return true;
            float tx = c90 != null ? c90.transform.position.x : TrailX(p.z + 2f);
            DriveNaturalPlayToward(player, p, tx, allowSpin: true, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
            if (stateTimer >= 9.0f) return true;
        }
        return simTime >= 42f;
    }

    // ---------- 06: Crab patrol, pause, hit without mask, hit with mask, spin & stomp ----------
    private static bool Drive06_EnemiesAndCombat(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 36f;
        Vector3 p = player.PhysicsPosition;
        var g = RunnerGame.Instance;

        if (subStep == 0)
        {
            // Spin left Wumpa crate at Z=10 (leaving AkuAku intact) to reach Crab 1 cleanly
            if (p.z < 15.8f)
            {
                float avoidAkuX = TrailX(p.z + 2f) - 1.8f;
                bool spinLeftCrate = p.z > 8.0f && p.z < 11.2f;
                player.SetEditorInputOverride(true, Mathf.Clamp((avoidAkuX - p.x) * 1.5f, -1f, 1f), 1f, spinDown: spinLeftCrate);
            }
            else
            {
                player.SetEditorInputOverride(true, 0f, 0f);
                if (stateTimer >= 6.5f) NextStep(1);
            }
        }
        else if (subStep == 1)
        {
            // Side touch Crab 1 with 0 masks -> hit & death -> respawn at start
            if (player.IsDead) { NextStep(2); return false; }
            RunnerCrabPatrol crab = NearestCrab(p);
            Vector3 tgt = crab != null ? crab.transform.position : new Vector3(TrailX(20f), p.y, 20f);
            Vector2 dir = new Vector2(tgt.x - p.x, tgt.z - p.z).normalized;
            player.SetEditorInputOverride(true, dir.x, dir.y);
            if (stateTimer >= 4.5f) NextStep(2);
        }
        else if (subStep == 2)
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (!player.IsDead && stateTimer >= 1.4f) NextStep(3);
        }
        else if (subStep == 3)
        {
            // Break AkuAku crate at Z=10 -> take mask hit on Crab 1 -> spin Crab 1 -> proceed to stomp Crab 2!
            CrashCrate aku = FindCrateByType(CrateType.AkuAku, maxZ: 15f);
            if (aku != null && !aku.IsBroken)
                SteerToTargetAndBreak(player, p, aku.transform.position, 2.1f, dt);
            else
                NextStep(4);
        }
        else if (subStep == 4)
        {
            // Side hit Crab 1 while holding AkuAku -> mask absorbs hit, then spin Crab 1!
            RunnerCrabPatrol crab1 = NearestCrab(p);
            if (crab1 == null || crab1.transform.position.z > 25f) { NextStep(5); return false; }
            Vector2 dir = new Vector2(crab1.transform.position.x - p.x, crab1.transform.position.z - p.z).normalized;
            bool doSpin = (g != null && g.Masks == 0 && stateTimer >= 0.9f) && Vector3.Distance(p, crab1.transform.position) < 2.2f;
            player.SetEditorInputOverride(true, dir.x, dir.y, spinDown: doSpin);
            if (stateTimer >= 5.0f) NextStep(5);
        }
        else if (subStep == 5)
        {
            // Move ahead to Crab 2 (Z=45) and jump onto its top (stomp defeat)
            RunnerCrabPatrol crab2 = NearestCrab(p);
            if (crab2 == null || p.z > 52f) { player.SetEditorInputOverride(true, 0f, 0f); return stateTimer >= 1.2f; }
            float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(crab2.transform.position.x, crab2.transform.position.z));
            if (dist < 4.2f)
            {
                Vector2 dir = new Vector2(crab2.transform.position.x - p.x, crab2.transform.position.z - p.z).normalized;
                bool jumpNow = dist < 3.1f && player.IsCurrentlyGrounded;
                player.SetEditorInputOverride(true, dir.x, dir.y, jumpDown: jumpNow, jumpHeld: dist < 3.3f);
            }
            else
            {
                DriveNaturalPlayToward(player, p, TrailX(p.z + 2.5f), allowSpin: false, avoidNitro: true, avoidCrabUnlessSpin: false, dt: dt);
            }
            if (stateTimer >= 9.0f) return true;
        }
        return simTime >= 36f;
    }

    // ---------- 07: Enemy death, Checkpoint crate, Pit death w/ mask, respawn protection ----------
    private static bool Drive07_DeathAndRespawn(RunnerPlayerController player, float dt)
    {
        if (player == null) return simTime > 36f;
        Vector3 p = player.PhysicsPosition;

        if (subStep == 0)
        {
            // Skip AkuAku at Z=10 (jump cleanly past left crate), walk into Crab 1 -> grounded death & start respawn
            if (player.IsDead) { NextStep(1); return false; }
            if (p.z < 16f)
            {
                bool jumpCrate = p.z > 7.5f && p.z < 10.5f && player.IsCurrentlyGrounded;
                player.SetEditorInputOverride(true, Mathf.Clamp((TrailX(p.z + 2f) - 1.6f - p.x) * 1.5f, -1f, 1f), 1f, jumpDown: jumpCrate, jumpHeld: p.z > 7.5f && p.z < 11.2f);
            }
            else
            {
                RunnerCrabPatrol c = NearestCrab(p);
                Vector3 t = c != null ? c.transform.position : new Vector3(TrailX(20f), p.y, 20f);
                Vector2 d = new Vector2(t.x - p.x, t.z - p.z).normalized;
                player.SetEditorInputOverride(true, d.x, d.y);
            }
            if (stateTimer >= 7.0f) NextStep(1);
        }
        else if (subStep == 1)
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (!player.IsDead && stateTimer >= 1.5f) NextStep(2);
        }
        else if (subStep == 2)
        {
            // Grab AkuAku at Z=10, spin/dodge past crabs safely to Z=56 and smash Checkpoint Crate!
            CrashCrate aku = FindCrateByType(CrateType.AkuAku, maxZ: 15f);
            if (aku != null && !aku.IsBroken && p.z < 13f)
            {
                SteerToTargetAndBreak(player, p, aku.transform.position, 2.0f, dt);
                return false;
            }
            CrashCrate cp = FindCrateByType(CrateType.Checkpoint, maxZ: 60f);
            if (cp == null || cp.IsBroken) { NextStep(3); return false; }
            DriveNaturalPlayToward(player, p, p.z > 50f ? cp.transform.position.x : TrailX(p.z + 2.5f), allowSpin: (Vector3.Distance(p, cp.transform.position) < 2.3f || NearestCrabDist(p) < 2.4f), avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
            if (stateTimer >= 14f) NextStep(3);
        }
        else if (subStep == 3)
        {
            // Walk back slightly to open canyon cliff edge at Z=50..52 and fall into pit WITH AkuAku mask active!
            if (player.IsDead) { NextStep(4); return false; }
            if (p.z > 52.8f)
                player.SetEditorInputOverride(true, Mathf.Clamp((7.0f - p.x), -1f, 1f), -1f);
            else
                player.SetEditorInputOverride(true, -1f, -0.2f);
            if (stateTimer >= 5.0f) NextStep(4);
        }
        else if (subStep == 4)
        {
            player.SetEditorInputOverride(true, 0f, 0f);
            if (!player.IsDead && stateTimer >= 2.2f) return true;
        }
        return simTime >= 32f;
    }

    // ---------- 08: Menus, New Game, HUD, Pause/Resume/Restart, GameOver/Retry, Complete/LoadGame ----------
    private static bool Drive08_UIAndMenus(RunnerPlayerController player, float dt)
    {
        string sName = SceneManager.GetActiveScene().name;
        var g = RunnerGame.Instance;

        if (sName == "MainMenu")
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            if (menu == null) return simTime > 48f;

            if (subStep == 0 && stateTimer >= 1.2f) { ClickButton("PressStartButton"); NextStep(1); }
            else if (subStep == 1 && stateTimer >= 1.0f) { ClickButton("LevelSelectButton"); NextStep(2); }
            else if (subStep == 2 && stateTimer >= 1.0f) { ClickButton("BackButton"); NextStep(3); }
            else if (subStep == 3 && stateTimer >= 1.0f) { ClickButton("NewGameButton"); NextStep(4); }
            else if (subStep == 4 && stateTimer >= 1.0f) { ClickButton("ArcticAnticsButton"); NextStep(5); }
            else if (subStep >= 11)
            {
                // Back from Level Complete -> inspect Load Game on MainMenu!
                if (subStep == 11 && stateTimer >= 1.2f) { ClickButton("BackButton"); NextStep(12); }
                else if (subStep == 12 && stateTimer >= 1.2f) { ClickButton("LoadGameButton"); NextStep(13); }
                else if (subStep == 13 && stateTimer >= 1.4f) return true;
            }
            return false;
        }

        if (player == null || g == null) return simTime > 65f;

        if (subStep == 5)
        {
            // Break 1 crate, then Pause -> Resume -> Pause -> Restart Level
            if (g.CratesBroken >= 1 || stateTimer >= 3.2f) { g.PauseGame(); NextStep(6); }
            else DriveNaturalPlayToward(player, player.PhysicsPosition, TrailX(player.PhysicsPosition.z + 2f), allowSpin: true, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
        }
        else if (subStep == 6 && stateTimer >= 1.2f) { g.ResumeGame(); NextStep(7); }
        else if (subStep == 7 && stateTimer >= 0.8f) { g.PauseGame(); NextStep(8); }
        else if (subStep == 8 && stateTimer >= 1.0f) { g.RestartLevel(); NextStep(9); }
        else if (subStep == 9)
        {
            // Trigger 3 real enemy deaths on Crab 1 (skipping AkuAku) until Game Over -> click Retry (3 Lives)
            if (g.State == RunnerGame.GameState.GameOver)
            {
                player.SetEditorInputOverride(true, 0f, 0f);
                if (!waitOverlayShown) { waitOverlayShown = true; stateTimer = 0f; }
                if (stateTimer >= 2.0f)
                {
                    waitOverlayShown = false;
                    NextStep(10);
                    ClickPanelButton("GameOverPanel", "RetryButton");
                }
                return false;
            }
            if (player.IsDead) { player.SetEditorInputOverride(true, 0f, 0f); return false; }
            Vector3 p = player.PhysicsPosition;
            if (p.z < 15.5f)
            {
                bool spinLeftCrate = p.z > 8.0f && p.z < 11.2f;
                float avoidAkuX = TrailX(p.z + 2f) - 1.8f;
                player.SetEditorInputOverride(true, Mathf.Clamp((avoidAkuX - p.x) * 1.5f, -1f, 1f), 1f, spinDown: spinLeftCrate);
            }
            else
            {
                RunnerCrabPatrol crab = NearestCrab(p);
                Vector3 tgt = crab != null ? crab.transform.position : new Vector3(TrailX(20f), p.y, 20f);
                Vector2 dir = new Vector2(tgt.x - p.x, tgt.z - p.z).normalized;
                player.SetEditorInputOverride(true, dir.x, dir.y);
            }
            if (stateTimer >= 26f) NextStep(10);
        }
        else if (subStep == 10)
        {
            // After Retry (3 Lives), reach FinishPad -> Level Complete -> Level Select
            if (g.State == RunnerGame.GameState.LevelComplete)
            {
                if (!waitOverlayShown) { waitOverlayShown = true; stateTimer = 0f; }
                if (stateTimer >= 2.0f)
                {
                    waitOverlayShown = false;
                    NextStep(11);
                    ClickPanelButton("LevelCompletePanel", "LevelSelectButton");
                }
                return false;
            }
            DriveNaturalPlayToward(player, player.PhysicsPosition, TrailX(player.PhysicsPosition.z + 2.5f), allowSpin: true, avoidNitro: true, avoidCrabUnlessSpin: true, dt: dt);
        }
        return simTime >= 75f;
    }

    // ---------- 09: Comprehensive Arctic Antics map inspection tour ----------
    private static bool Drive09_MapInspection(RunnerPlayerController player, float dt)
    {
        if (player != null) player.SetEditorInputOverride(true, 0f, 0f);
        if (inspectCam == null)
        {
            inspectCam = Camera.main;
            if (inspectCam != null)
            {
                var follow = inspectCam.GetComponent<RunnerCameraFollow>();
                if (follow != null) follow.enabled = false;
            }
        }
        if (inspectCam == null) return simTime > 20f;

        Vector3[] camPos =
        {
            new Vector3(0.5f, 3.8f, -6.5f),     // Start canyon & pine cutout trees
            new Vector3(11.5f, 4.6f, 22.0f),    // Mid log-chute corridor & Crab 1
            new Vector3(6.8f, 4.8f, 46.0f),     // Gorge S-bend & open drop-off
            new Vector3(6.4f, 3.5f, 56.5f),     // Fortress wall & archway
            new Vector3(-1.5f, 4.8f, 78.0f),    // Fade ice waterfall & cliff bend
            new Vector3(-8.5f, 5.0f, 92.0f),    // Finish overlook & end cutoff
            new Vector3(32.0f, 9.0f, 32.0f),    // Corridor B: dark river, ice floes & red-flag watchtower
            new Vector3(-26.0f, 42.0f, 25.0f),  // High overview exposing outer frustum void cuts
        };
        Vector3[] lookAt =
        {
            new Vector3(4.0f, 1.0f, 12.0f),
            new Vector3(12.2f, 1.0f, 36.0f),
            new Vector3(6.6f, 1.2f, 58.0f),
            new Vector3(4.5f, 1.8f, 70.0f),
            new Vector3(-5.0f, 2.0f, 92.0f),
            new Vector3(-6.0f, 2.5f, 104.0f),
            new Vector3(42.0f, 3.0f, 12.0f),
            new Vector3(12.0f, 1.5f, 48.0f),
        };

        float segDur = 3.0f;
        float totalDur = segDur * (camPos.Length - 1);
        float u = Mathf.Clamp(simTime / segDur, 0f, camPos.Length - 1.001f);
        int idx = Mathf.FloorToInt(u);
        float t = u - idx;
        inspectCam.transform.position = Vector3.Lerp(camPos[idx], camPos[idx + 1], t);
        Vector3 look = Vector3.Lerp(lookAt[idx], lookAt[idx + 1], t);
        inspectCam.transform.LookAt(look);
        return simTime >= totalDur + 1.0f;
    }

    // ---------- Natural Movement & Helper Utilities ----------
    private static void DriveNaturalPlayToward(RunnerPlayerController player, Vector3 pos, float targetX, bool allowSpin, bool avoidNitro, bool avoidCrabUnlessSpin, float dt)
    {
        if (pos.z > lastZ + 0.25f) { lastZ = pos.z; stuckTime = 0f; }
        else stuckTime += dt;

        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
        {
            if (cc == null || cc.IsBroken) continue;
            Vector3 d = cc.transform.position - pos;
            if (avoidNitro && cc.Type == CrateType.Nitro && d.z > -0.6f && d.z < 4.5f && Mathf.Abs(d.x) < 1.9f)
            {
                targetX = cc.transform.position.x > TrailX(cc.transform.position.z) ? cc.transform.position.x - 2.5f : cc.transform.position.x + 2.5f;
                break;
            }
            if (cc.Type == CrateType.TNT && d.z > -0.3f && d.z < 2.2f && Mathf.Abs(d.x) < 1.3f)
            {
                targetX = cc.transform.position.x >= TrailX(cc.transform.position.z) ? cc.transform.position.x - 1.7f : cc.transform.position.x + 1.7f;
                break;
            }
        }

        bool needJump = false;
        if (avoidCrabUnlessSpin)
        {
            foreach (RunnerCrabPatrol c in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
            {
                if (c == null) continue;
                Vector3 cd = c.transform.position - pos;
                if (cd.z > 0.4f && cd.z < 3.2f && Mathf.Abs(cd.x) < 1.3f) needJump = true;
            }
        }

        float horiz = Mathf.Clamp((targetX - pos.x) * 1.5f, -1f, 1f);
        Vector3 fwd = new Vector3(horiz * 0.4f, 0f, 1f).normalized;
        bool nearArchway = pos.z > 55.0f && pos.z < 62.5f;
        if (player.IsCurrentlyGrounded && !nearArchway)
        {
            bool roof = Physics.Raycast(pos + Vector3.up * 1.25f, Vector3.up, 2.8f, groundMask, QueryTriggerInteraction.Ignore);
            bool hole = !Physics.Raycast(pos + fwd * 0.9f + Vector3.up * 1.0f, Vector3.down, 2.2f, groundMask, QueryTriggerInteraction.Ignore);
            if (hole && !roof) needJump = true;
            if (stuckTime > 0.7f && !roof) { needJump = true; stuckTime = 0f; }
        }
        else if (nearArchway)
        {
            needJump = false;
            horiz = Mathf.Clamp((6.05f - pos.x) * 1.5f, -1f, 1f);
        }

        bool jDown = false;
        if (needJump && jumpHoldTimer <= 0f) { jDown = true; jumpHoldTimer = 0.40f; }
        bool jHeld = jumpHoldTimer > 0f;
        if (jumpHoldTimer > 0f) jumpHoldTimer -= dt;

        bool spinDown = false;
        if (allowSpin)
        {
            foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
                if (cc != null && !cc.IsBroken && cc.Type != CrateType.Nitro && Vector3.Distance(pos, cc.transform.position) < 2.15f) { spinDown = true; break; }
            if (!spinDown)
                foreach (RunnerCrabPatrol crab in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
                    if (crab != null && Vector3.Distance(pos, crab.transform.position) < 2.2f) { spinDown = true; break; }
        }

        player.SetEditorInputOverride(true, horiz, 1f, jDown, jHeld, spinDown);
    }

    private static void SteerToTargetAndBreak(RunnerPlayerController player, Vector3 p, Vector3 tgt, float spinDist, float dt)
    {
        Vector2 d = new Vector2(tgt.x - p.x, tgt.z - p.z);
        float dist = d.magnitude;
        Vector2 dir = dist > 0.05f ? d / dist : Vector2.up;
        player.SetEditorInputOverride(true, dir.x, dir.y, spinDown: dist < spinDist);
    }

    private static CrashCrate FindNextIntactCrate(float minZ, float maxZ, bool excludeNitro)
    {
        CrashCrate best = null;
        float bestDist = float.MaxValue;
        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
        {
            if (cc == null || cc.IsBroken) continue;
            if (excludeNitro && cc.Type == CrateType.Nitro) continue;
            float z = cc.transform.position.z;
            if (z < minZ - 3.5f || z > maxZ) continue;
            if (z < bestDist) { bestDist = z; best = cc; }
        }
        return best;
    }

    private static CrashCrate FindCrateByType(CrateType type, float maxZ)
    {
        foreach (CrashCrate cc in UnityEngine.Object.FindObjectsByType<CrashCrate>())
            if (cc != null && !cc.IsBroken && cc.Type == type && cc.transform.position.z <= maxZ)
                return cc;
        return null;
    }

    private static RunnerCrabPatrol NearestCrab(Vector3 pos)
    {
        RunnerCrabPatrol best = null;
        float bestD = float.MaxValue;
        foreach (var c in UnityEngine.Object.FindObjectsByType<RunnerCrabPatrol>())
        {
            if (c == null) continue;
            float d = Vector3.Distance(pos, c.transform.position);
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    private static float NearestCrabDist(Vector3 pos)
    {
        RunnerCrabPatrol c = NearestCrab(pos);
        return c != null ? Vector3.Distance(pos, c.transform.position) : 999f;
    }

    private static void ClickButton(string goName)
    {
        GameObject go = GameObject.Find(goName);
        if (go == null)
        {
            foreach (Button b in Resources.FindObjectsOfTypeAll<Button>())
                if (b != null && b.gameObject.scene.IsValid() && b.name == goName) { go = b.gameObject; break; }
        }
        if (go != null)
        {
            Button btn = go.GetComponent<Button>();
            if (btn != null)
            {
                LogTel($"[UI Click] {goName} at {simTime:F2}s");
                btn.onClick.Invoke();
            }
        }
    }

    private static void ClickPanelButton(string panelName, string btnName)
    {
        foreach (Button b in Resources.FindObjectsOfTypeAll<Button>())
        {
            if (b != null && b.gameObject.scene.IsValid() && b.name == btnName && b.transform.parent != null && b.transform.parent.name == panelName)
            {
                LogTel($"[UI Click] {panelName}/{btnName} at {simTime:F2}s");
                b.onClick.Invoke();
                return;
            }
        }
    }

    private static void NextStep(int next) { subStep = next; stateTimer = 0f; }

    private static float TrailX(float z)
    {
        (float z, float x)[] pts =
        {
            (0f, 1.03f), (4f, 3.17f), (8f, 5.77f), (12f, 8.15f), (16f, 10.30f), (20f, 11.33f),
            (24f, 12.35f), (28f, 12.70f), (32f, 12.45f), (36f, 12.20f), (40f, 11.87f), (44f, 10.20f),
            (48f, 9.36f), (52f, 6.78f), (56f, 6.61f), (60f, 7.18f), (64f, 5.51f), (68f, 4.96f),
            (72f, 3.73f), (76f, 2.16f), (80f, -0.27f), (84f, -0.90f), (88f, -4.37f), (92f, -7.62f), (96f, -9.55f)
        };
        if (z <= pts[0].z) return pts[0].x;
        for (int i = 1; i < pts.Length; i++)
            if (z <= pts[i].z)
                return Mathf.Lerp(pts[i - 1].x, pts[i].x, Mathf.InverseLerp(pts[i - 1].z, pts[i].z, z));
        return pts[pts.Length - 1].x;
    }

    private static void LogTel(string line)
    {
        try
        {
            if (!string.IsNullOrEmpty(telemetryPath))
                File.AppendAllText(telemetryPath, line + Environment.NewLine);
        }
        catch { }
    }

    private static void ConfigureGameView1080p()
    {
        Assembly edAsm = typeof(EditorWindow).Assembly;
        Type gvType = edAsm.GetType("UnityEditor.GameView");
        if (gvType == null) return;
        EditorWindow gv = EditorWindow.GetWindow(gvType, false, "Game", true);
        if (gv == null) return;

        gv.maximized = true;
        gv.Focus();

        // Try selecting 1920x1080 ("Full HD (1920x1080)") in current GameViewSizeGroup
        Type sizesType = edAsm.GetType("UnityEditor.GameViewSizes");
        Type groupType = edAsm.GetType("UnityEditor.GameViewSizeGroupType");
        if (sizesType != null && groupType != null)
        {
            PropertyInfo instProp = sizesType.BaseType?.GetProperty("instance", BindingFlags.Public | BindingFlags.Static);
            object inst = instProp?.GetValue(null);
            object currentGroup = inst != null ? sizesType.GetProperty("currentGroup")?.GetValue(inst) : null;
            if (currentGroup != null)
            {
                int total = (int)currentGroup.GetType().GetMethod("GetTotalCount").Invoke(currentGroup, null);
                MethodInfo getSize = currentGroup.GetType().GetMethod("GetGameViewSize");
                for (int i = 0; i < total; i++)
                {
                    object gvs = getSize.Invoke(currentGroup, new object[] { i });
                    int w = (int)gvs.GetType().GetProperty("width").GetValue(gvs);
                    int h = (int)gvs.GetType().GetProperty("height").GetValue(gvs);
                    if (w == 1920 && h == 1080)
                    {
                        PropertyInfo selIdx = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        selIdx?.SetValue(gv, i);
                        break;
                    }
                }
            }
        }
        gv.Repaint();
    }

    private static void FinishAll()
    {
        if (assembliesLocked)
        {
            EditorApplication.UnlockReloadAssemblies();
            assembliesLocked = false;
        }
        EditorPrefs.DeleteKey(ActiveKey);
        EditorPrefs.DeleteKey(ModeKey);
        EditorPrefs.DeleteKey(IndexKey);
        EditorPrefs.DeleteKey(PhaseKey);
        Time.captureFramerate = 0;
        Debug.Log("[ReviewRec] Batch complete!");
        EditorApplication.Exit(0);
    }
}
#endif
