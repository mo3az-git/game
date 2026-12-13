using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Phase 2 & 3 integration pipeline for Astra's reviewed V3 animations, V3Motion SpinRibbon VFX,
/// and 07_Integration_Verification refined Crab & Death takes, while preserving V2 as backup.
/// </summary>
public static class IntegrateV3Animations
{
    private static readonly string V3SuiteDir =
        @"C:\Users\n8900\OneDrive\سطح المكتب\FCIS_2027\game\task\resources\Crash N-Sane Trilogy\Crash (Skylanders)\animations\V3";
    private static readonly string Integration07Dir =
        @"C:\Users\n8900\OneDrive\سطح المكتب\FCIS_2027\game\task\Crash_Bandicoot_V3_Review\07_Integration_Verification";
    private static readonly string V3MotionPkg =
        Path.Combine(V3SuiteDir, @"Spin_FX\V3Motion.unitypackage");

    private const string CrashV3ArtDir = "Assets/Resources/Art/Crash/AnimationsV3";
    private const string CrabV3ArtDir = "Assets/Resources/Art/Crab/AnimationsV3";
    private const string V2BackupDir = "Assets/Animations/V2_Backup";

    private static readonly (string srcFullPath, string destAssetPath, string outAnimPath, string clipKey, bool loop)[] CrashExtractions =
    {
        (Path.Combine(V3SuiteDir, @"Crash_Idle\Crash_Idle.fbx"),                   $"{CrashV3ArtDir}/Crash_Idle.fbx",           "Assets/Animations/Crash_Idle.anim",         "Crash_Idle",         true),
        (Path.Combine(V3SuiteDir, @"Crash_Idle_Special\Crash_Idle_Special.fbx"),   $"{CrashV3ArtDir}/Crash_Idle_Special.fbx",   "Assets/Animations/Crash_Idle_Special.anim", "Crash_Idle_Special", false),
        (Path.Combine(V3SuiteDir, @"Crash_Run\Crash_Run.fbx"),                     $"{CrashV3ArtDir}/Crash_Run.fbx",            "Assets/Animations/Crash_Run.anim",          "Crash_Run",          true),
        (null,                                                                     "Assets/V3Motion/Crash_Jump_Stand.fbx",       "Assets/Animations/Crash_Jump_Stand.anim",   "Crash_Jump_Stand",   false),
        (null,                                                                     "Assets/V3Motion/Crash_Jump_Run.fbx",         "Assets/Animations/Crash_Jump_Run.anim",     "Crash_Jump_Run",     false),
        (Path.Combine(V3SuiteDir, @"Crash_Fall\Crash_Fall.fbx"),                   $"{CrashV3ArtDir}/Crash_Fall.fbx",           "Assets/Animations/Crash_Fall.anim",         "Crash_Fall",         true),
        (Path.Combine(V3SuiteDir, @"Crash_Land\Crash_Land.fbx"),                   $"{CrashV3ArtDir}/Crash_Land.fbx",           "Assets/Animations/Crash_Land.anim",         "Crash_Land",         false),
        (null,                                                                     "Assets/V3Motion/Crash_Spin.fbx",             "Assets/Animations/Crash_Spin.anim",         "Crash_Spin",         false),
        (null,                                                                     "Assets/V3Motion/Crash_Spin_Run.fbx",         "Assets/Animations/Crash_Spin_Run.anim",     "Crash_Spin_Run",     false),
        (null,                                                                     "Assets/V3Motion/Crash_Spin_Air.fbx",         "Assets/Animations/Crash_Spin_Air.anim",     "Crash_Spin_Air",     false),
        (Path.Combine(Integration07Dir, "Crash_Death_Quick.fbx"),                  $"{CrashV3ArtDir}/Crash_Death_Quick.fbx",    "Assets/Animations/Crash_Death_Quick.anim",  "Crash_Death_Quick",  false),
        // Optional DoubleJump clips kept separate without enabling double jumping
        (null,                                                                     "Assets/V3Motion/Crash_DoubleJump.fbx",       "Assets/Animations/Optional/Crash_DoubleJump.anim",     "Crash_DoubleJump",     false),
        (null,                                                                     "Assets/V3Motion/Crash_DoubleJump_Run.fbx",   "Assets/Animations/Optional/Crash_DoubleJump_Run.anim", "Crash_DoubleJump_Run", false),
    };

    private static readonly (string srcFullPath, string destAssetPath, string outAnimPath, string clipKey, bool loop)[] CrabExtractions =
    {
        (Path.Combine(V3SuiteDir, @"Crab_Idle\Crab_Idle.fbx"),       $"{CrabV3ArtDir}/Crab_Idle.fbx",        "Assets/Animations/Crab_Idle.anim",        "Crab_Idle",        true),
        (Path.Combine(Integration07Dir, "Crab_Walk_26.fbx"),         $"{CrabV3ArtDir}/Crab_Walk_26.fbx",     "Assets/Animations/Crab_Walk_26.anim",     "Crab_Walk_26",     true),
        (Path.Combine(Integration07Dir, "Crab_Walk_Patrol.fbx"),     $"{CrabV3ArtDir}/Crab_Walk_Patrol.fbx", "Assets/Animations/Crab_Walk_Patrol.anim", "Crab_Walk_Patrol", true),
        (Path.Combine(Integration07Dir, "Crab_Walk_Left.fbx"),       $"{CrabV3ArtDir}/Crab_Walk_Left.fbx",   "Assets/Animations/Crab_Walk_Left.anim",   "Crab_Walk_Left",   true),
    };

    [MenuItem("Crash/Integrate V3 Animations and SpinRibbon VFX")]
    public static void Run()
    {
        BackupV2Baseline();
        EnsureAssetDir(CrashV3ArtDir);
        EnsureAssetDir(CrabV3ArtDir);
        EnsureAssetDir("Assets/Animations/Optional");

        if (!File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Assets/V3Motion/SpinSwirlVFX.prefab")))
            throw new FileNotFoundException("Missing unpacked Assets/V3Motion/SpinSwirlVFX.prefab!");

        CopyLocalV3FbxSources();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureAllV3FbxImporters();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        GameObject crashFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crash/CrashSkylanders.FBX");
        GameObject crabFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crab/Crab.fbx");
        if (crashFbx == null || crabFbx == null)
            throw new InvalidOperationException("Missing base CrashSkylanders.FBX or Crab.fbx!");

        var crashClips = new Dictionary<string, AnimationClip>();
        var crabClips = new Dictionary<string, AnimationClip>();

        GameObject crashInst = (GameObject)PrefabUtility.InstantiatePrefab(crashFbx);
        try
        {
            foreach (var item in CrashExtractions)
                crashClips[item.clipKey] = IntegrateV2Animations.ExtractAndRemapClip(item.destAssetPath, item.outAnimPath, item.loop, crashInst.transform, false);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(crashInst);
        }

        GameObject crabInst = (GameObject)PrefabUtility.InstantiatePrefab(crabFbx);
        try
        {
            GameObject crabVisualWrapper = new GameObject("Visual");
            crabInst.transform.SetParent(crabVisualWrapper.transform, false);
            foreach (var item in CrabExtractions)
                crabClips[item.clipKey] = IntegrateV2Animations.ExtractAndRemapClip(item.destAssetPath, item.outAnimPath, item.loop, crabVisualWrapper.transform, true);
            UnityEngine.Object.DestroyImmediate(crabVisualWrapper);
            crabInst = null;
        }
        finally
        {
            if (crabInst != null) UnityEngine.Object.DestroyImmediate(crabInst);
        }

        AnimatorController crashCtrl = RebuildCrashAnimatorControllerV3(crashClips);
        AnimatorController crabCtrl = RebuildCrabAnimatorControllerV3(crabClips);
        GameObject v3SwirlPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V3Motion/SpinSwirlVFX.prefab");

        UpdatePlayerPrefabV3(crashCtrl, v3SwirlPrefab);
        UpdateCrabPrefabV3(crabCtrl);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        VerifySamplePlaybackOnPrefabs(crashClips, crabClips);
        Debug.Log("[IntegrateV3] COMPLETE: V3 clips, Animators, SpinRibbon VFX, and Prefabs verified cleanly.");
    }

    private static void BackupV2Baseline()
    {
        if (AssetDatabase.IsValidFolder(V2BackupDir))
        {
            Debug.Log("[IntegrateV3] V2_Backup already exists; preserving existing backup.");
            return;
        }

        EnsureAssetDir(V2BackupDir);
        string[] v2Assets =
        {
            "CrashAnimator.controller", "CrabAnimator.controller",
            "Crash_Idle.anim", "Crash_Idle_Special.anim", "Crash_Run.anim",
            "Crash_Jump.anim", "Crash_Fall.anim", "Crash_Land.anim",
            "Crash_Spin.anim", "Crash_Death.anim", "Crab_Idle.anim", "Crab_Walk.anim"
        };
        foreach (string name in v2Assets)
        {
            string src = $"Assets/Animations/{name}";
            string dst = $"{V2BackupDir}/{name}";
            if (AssetDatabase.LoadMainAssetAtPath(src) != null)
                AssetDatabase.CopyAsset(src, dst);
        }
        Debug.Log("[IntegrateV3] Preserved V2 animation clips & controllers in Assets/Animations/V2_Backup.");
    }

    private static void CopyLocalV3FbxSources()
    {
        string projRoot = Directory.GetParent(Application.dataPath).FullName;
        foreach (var entry in CrashExtractions)
        {
            if (string.IsNullOrEmpty(entry.srcFullPath)) continue;
            if (!File.Exists(entry.srcFullPath)) throw new FileNotFoundException($"Missing V3 source: {entry.srcFullPath}");
            string destAbs = Path.Combine(projRoot, entry.destAssetPath);
            File.Copy(entry.srcFullPath, destAbs, true);
        }
        foreach (var entry in CrabExtractions)
        {
            if (string.IsNullOrEmpty(entry.srcFullPath)) continue;
            if (!File.Exists(entry.srcFullPath)) throw new FileNotFoundException($"Missing V3 crab source: {entry.srcFullPath}");
            string destAbs = Path.Combine(projRoot, entry.destAssetPath);
            File.Copy(entry.srcFullPath, destAbs, true);
        }
    }

    private static void ConfigureAllV3FbxImporters()
    {
        foreach (var entry in CrashExtractions)
            IntegrateV2Animations.ConfigureAnimImporter(entry.destAssetPath);
        foreach (var entry in CrabExtractions)
            IntegrateV2Animations.ConfigureAnimImporter(entry.destAssetPath);
    }

    private static AnimatorController RebuildCrashAnimatorControllerV3(Dictionary<string, AnimationClip> clips)
    {
        string path = "Assets/Animations/CrashAnimator.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        ctrl.AddParameter("isRunning", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isGrounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("verticalVelocity", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("isSpinning", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isDead", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isPitDead", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "runSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = clips["Crash_Idle"];
        sm.defaultState = idleState;

        AnimatorState idleSpecialState = sm.AddState("IdleSpecial");
        idleSpecialState.motion = clips["Crash_Idle_Special"];

        AnimatorState runState = sm.AddState("Running");
        runState.motion = clips["Crash_Run"];
        runState.speed = 1f;
        runState.speedParameterActive = true;
        runState.speedParameter = "runSpeed";

        AnimatorState jumpStandState = sm.AddState("Jumping");
        jumpStandState.motion = clips["Crash_Jump_Stand"];

        AnimatorState jumpRunState = sm.AddState("JumpRun");
        jumpRunState.motion = clips["Crash_Jump_Run"];

        AnimatorState fallState = sm.AddState("Falling");
        fallState.motion = clips["Crash_Fall"];

        AnimatorState landState = sm.AddState("Landing");
        landState.motion = clips["Crash_Land"];

        // State names match MotionV3.SpinRibbon automatic shader/material selector
        AnimatorState spinStandState = sm.AddState("Crash_Spin");
        spinStandState.motion = clips["Crash_Spin"];

        AnimatorState spinRunState = sm.AddState("Crash_Spin_Run");
        spinRunState.motion = clips["Crash_Spin_Run"];

        AnimatorState spinAirState = sm.AddState("Crash_Spin_Air");
        spinAirState.motion = clips["Crash_Spin_Air"];

        AnimatorState deathState = sm.AddState("Death");
        deathState.motion = clips["Crash_Death_Quick"];

        // Idle <-> IdleSpecial
        var idleToSpecial = idleState.AddTransition(idleSpecialState);
        idleToSpecial.hasExitTime = true;
        idleToSpecial.exitTime = 2.0f;
        idleToSpecial.duration = 0.2f;
        idleToSpecial.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");
        idleToSpecial.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var specialToIdle = idleSpecialState.AddTransition(idleState);
        specialToIdle.hasExitTime = true;
        specialToIdle.exitTime = 0.96f;
        specialToIdle.duration = 0.18f;

        var specialToRun = IntegrateV2Animations.AddFastTransition(idleSpecialState, runState, 0.06f);
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var idleToRun = IntegrateV2Animations.AddFastTransition(idleState, runState, 0.06f);
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var runToIdle = IntegrateV2Animations.AddFastTransition(runState, idleState, 0.08f);
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        // Standing vs Running Jumps from Idle/Special/Run/Land
        AddAirTransitionsV3(idleState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(idleSpecialState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(runState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(landState, jumpStandState, jumpRunState, fallState);

        // Jump -> Fall / Land
        foreach (AnimatorState jSt in new[] { jumpStandState, jumpRunState })
        {
            var jToFall = IntegrateV2Animations.AddFastTransition(jSt, fallState, 0.07f);
            jToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            jToFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");

            var jToLand = IntegrateV2Animations.AddFastTransition(jSt, landState, 0.04f);
            jToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            jToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");
        }

        // Fall -> Land
        var fallToLand = IntegrateV2Animations.AddFastTransition(fallState, landState, 0.04f);
        fallToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        fallToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        // Land -> Run / Idle
        var landToRun = IntegrateV2Animations.AddFastTransition(landState, runState, 0.05f);
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var landToIdle = landState.AddTransition(idleState);
        landToIdle.hasExitTime = true;
        landToIdle.exitTime = 0.85f;
        landToIdle.duration = 0.08f;
        landToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        // Standing / Running / Air Spin variants (0.35s)
        var anyToSpinStand = sm.AddAnyStateTransition(spinStandState);
        anyToSpinStand.hasExitTime = false;
        anyToSpinStand.duration = 0.03f;
        anyToSpinStand.canTransitionToSelf = false;
        anyToSpinStand.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
        anyToSpinStand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        anyToSpinStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");
        anyToSpinStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
        anyToSpinStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var anyToSpinRun = sm.AddAnyStateTransition(spinRunState);
        anyToSpinRun.hasExitTime = false;
        anyToSpinRun.duration = 0.03f;
        anyToSpinRun.canTransitionToSelf = false;
        anyToSpinRun.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
        anyToSpinRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        anyToSpinRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        anyToSpinRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
        anyToSpinRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var anyToSpinAir = sm.AddAnyStateTransition(spinAirState);
        anyToSpinAir.hasExitTime = false;
        anyToSpinAir.duration = 0.03f;
        anyToSpinAir.canTransitionToSelf = false;
        anyToSpinAir.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
        anyToSpinAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        anyToSpinAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
        anyToSpinAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        foreach (AnimatorState spSt in new[] { spinStandState, spinRunState, spinAirState })
        {
            var spToFall = IntegrateV2Animations.AddFastTransition(spSt, fallState, 0.06f);
            spToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            spToFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");

            var spToJumpRun = IntegrateV2Animations.AddFastTransition(spSt, jumpRunState, 0.06f);
            spToJumpRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToJumpRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            spToJumpRun.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
            spToJumpRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

            var spToJumpStand = IntegrateV2Animations.AddFastTransition(spSt, jumpStandState, 0.06f);
            spToJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            spToJumpStand.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
            spToJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

            var spToRun = IntegrateV2Animations.AddFastTransition(spSt, runState, 0.06f);
            spToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            spToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

            var spToIdle = IntegrateV2Animations.AddFastTransition(spSt, idleState, 0.06f);
            spToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            spToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");
        }

        // Death & Pit Fall
        var anyToDeath = sm.AddAnyStateTransition(deathState);
        anyToDeath.hasExitTime = false;
        anyToDeath.duration = 0.04f;
        anyToDeath.canTransitionToSelf = false;
        anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "isDead");
        anyToDeath.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var deathToIdle = IntegrateV2Animations.AddFastTransition(deathState, idleState, 0.04f);
        deathToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");

        var anyToPitFall = sm.AddAnyStateTransition(fallState);
        anyToPitFall.hasExitTime = false;
        anyToPitFall.duration = 0.06f;
        anyToPitFall.canTransitionToSelf = false;
        anyToPitFall.AddCondition(AnimatorConditionMode.If, 0f, "isPitDead");

        var pitFallToIdle = IntegrateV2Animations.AddFastTransition(fallState, idleState, 0.04f);
        pitFallToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        pitFallToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void AddAirTransitionsV3(AnimatorState from, AnimatorState jumpStand, AnimatorState jumpRun, AnimatorState fallState)
    {
        var toJumpRun = IntegrateV2Animations.AddFastTransition(from, jumpRun, 0.04f);
        toJumpRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJumpRun.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
        toJumpRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

        var toJumpStand = IntegrateV2Animations.AddFastTransition(from, jumpStand, 0.04f);
        toJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJumpStand.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
        toJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        var toFall = IntegrateV2Animations.AddFastTransition(from, fallState, 0.07f);
        toFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");
    }

    private static AnimatorController RebuildCrabAnimatorControllerV3(Dictionary<string, AnimationClip> clips)
    {
        string path = "Assets/Animations/CrabAnimator.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);

        ctrl.AddParameter("isMoving", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("moveRight", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isSpeed26", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "walkSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("CrabIdle");
        idle.motion = clips["Crab_Idle"];
        sm.defaultState = idle;

        AnimatorState walk26 = sm.AddState("CrabWalk26");
        walk26.motion = clips["Crab_Walk_26"];
        walk26.speed = 1f;

        AnimatorState walkPatrol = sm.AddState("CrabWalkPatrol");
        walkPatrol.motion = clips["Crab_Walk_Patrol"];
        walkPatrol.speed = 1f;
        walkPatrol.speedParameterActive = true;
        walkPatrol.speedParameter = "walkSpeed";

        AnimatorState walkLeft = sm.AddState("CrabWalkLeft");
        walkLeft.motion = clips["Crab_Walk_Left"];
        walkLeft.speed = 1f;
        walkLeft.speedParameterActive = true;
        walkLeft.speedParameter = "walkSpeed";

        var toWalk26 = IntegrateV2Animations.AddFastTransition(idle, walk26, 0.06f);
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "isSpeed26");

        var toWalkPatrol = IntegrateV2Animations.AddFastTransition(idle, walkPatrol, 0.06f);
        toWalkPatrol.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalkPatrol.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        toWalkPatrol.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpeed26");

        var toWalkLeft = IntegrateV2Animations.AddFastTransition(idle, walkLeft, 0.06f);
        toWalkLeft.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalkLeft.AddCondition(AnimatorConditionMode.IfNot, 0f, "moveRight");

        foreach (AnimatorState wSt in new[] { walk26, walkPatrol, walkLeft })
        {
            var toIdle = IntegrateV2Animations.AddFastTransition(wSt, idle, 0.06f);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isMoving");
        }

        // Direction swap safety if pauseDuration == 0
        var lToP = IntegrateV2Animations.AddFastTransition(walkLeft, walkPatrol, 0.05f);
        lToP.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        lToP.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        lToP.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpeed26");

        var lTo26 = IntegrateV2Animations.AddFastTransition(walkLeft, walk26, 0.05f);
        lTo26.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        lTo26.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        lTo26.AddCondition(AnimatorConditionMode.If, 0f, "isSpeed26");

        var pToL = IntegrateV2Animations.AddFastTransition(walkPatrol, walkLeft, 0.05f);
        pToL.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        pToL.AddCondition(AnimatorConditionMode.IfNot, 0f, "moveRight");

        var w26ToL = IntegrateV2Animations.AddFastTransition(walk26, walkLeft, 0.05f);
        w26ToL.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        w26ToL.AddCondition(AnimatorConditionMode.IfNot, 0f, "moveRight");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void UpdatePlayerPrefabV3(AnimatorController crashCtrl, GameObject v3SwirlPrefab)
    {
        string prefabPath = "Assets/Prefabs/Player.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);

        Transform crashModel = root.transform.Find("Crash Model");
        if (crashModel != null)
        {
            Animator anim = crashModel.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.runtimeAnimatorController = crashCtrl;
                anim.applyRootMotion = false;
            }

            Transform oldSwirl = crashModel.Find("SpinSwirlVFX");
            if (oldSwirl != null)
                UnityEngine.Object.DestroyImmediate(oldSwirl.gameObject);

            if (v3SwirlPrefab != null)
            {
                GameObject swirl = (GameObject)PrefabUtility.InstantiatePrefab(v3SwirlPrefab, crashModel);
                swirl.name = "SpinSwirlVFX";
                swirl.transform.localPosition = Vector3.zero;
                swirl.transform.localRotation = Quaternion.identity;
                swirl.transform.localScale = Vector3.one;
                swirl.SetActive(false);

                RunnerPlayerController ctrl = root.GetComponent<RunnerPlayerController>();
                if (ctrl != null)
                {
                    SerializedObject so = new SerializedObject(ctrl);
                    so.FindProperty("spinSwirlVfx").objectReferenceValue = swirl;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void UpdateCrabPrefabV3(AnimatorController crabCtrl)
    {
        string prefabPath = "Assets/Prefabs/CrabEnemy.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        Animator anim = root.GetComponentInChildren<Animator>(true);
        if (anim != null)
        {
            anim.runtimeAnimatorController = crabCtrl;
            anim.applyRootMotion = false;
        }
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void VerifySamplePlaybackOnPrefabs(Dictionary<string, AnimationClip> crashClips, Dictionary<string, AnimationClip> crabClips)
    {
        long totalAnimBytes = 0;

        GameObject playerPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        GameObject pInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPf);
        try
        {
            Transform cm = pInst.transform.Find("Crash Model");
            Transform probeBone = cm.Find("Bone_Root/Bone_Pelvis/Bone_R_illium/Bone_R_Thigh") ?? cm;
            foreach (var kv in crashClips)
            {
                AnimationClip c = kv.Value;
                string assetPath = AssetDatabase.GetAssetPath(c);
                long sz = File.Exists(assetPath) ? new FileInfo(assetPath).Length : 0;
                totalAnimBytes += sz;

                int missing = 0;
                foreach (var b in AnimationUtility.GetCurveBindings(c))
                    if (cm.Find(b.path) == null) missing++;

                c.SampleAnimation(cm.gameObject, 0f);
                Quaternion q0 = probeBone.localRotation;
                c.SampleAnimation(cm.gameObject, c.length * 0.45f);
                float deg = Quaternion.Angle(q0, probeBone.localRotation);
                Debug.Log($"[V3Sample] Crash '{kv.Key}' len={c.length:F3}s size={sz / 1024f:F1}KB missing={missing} boneDelta={deg:F1}deg");
                if (missing > 0) throw new InvalidOperationException($"Clip {kv.Key} had {missing} unresolved paths!");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pInst);
        }

        GameObject crabPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab");
        GameObject cInst = (GameObject)PrefabUtility.InstantiatePrefab(crabPf);
        try
        {
            Transform vp = cInst.transform.Find("VisualPivot");
            Transform probeBone = vp.Find("Visual/SK_CE3631_Crab.ao/root/body") ?? vp;
            foreach (var kv in crabClips)
            {
                AnimationClip c = kv.Value;
                string assetPath = AssetDatabase.GetAssetPath(c);
                long sz = File.Exists(assetPath) ? new FileInfo(assetPath).Length : 0;
                totalAnimBytes += sz;

                int missing = 0;
                foreach (var b in AnimationUtility.GetCurveBindings(c))
                    if (vp.Find(b.path) == null) missing++;

                c.SampleAnimation(vp.gameObject, 0f);
                Quaternion q0 = probeBone.localRotation;
                c.SampleAnimation(vp.gameObject, c.length * 0.45f);
                float deg = Quaternion.Angle(q0, probeBone.localRotation);
                Debug.Log($"[V3Sample] Crab '{kv.Key}' len={c.length:F3}s size={sz / 1024f:F1}KB missing={missing} boneDelta={deg:F1}deg");
                if (missing > 0) throw new InvalidOperationException($"Crab clip {kv.Key} had {missing} unresolved paths!");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cInst);
        }

        Debug.Log($"[V3Sample] ALL CLIPS VERIFIED: Total extracted .anim size = {totalAnimBytes / (1024f * 1024f):F2} MiB");
    }

    private static void EnsureAssetDir(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
        string[] parts = assetFolderPath.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{cur}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
