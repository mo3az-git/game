using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Integrates Astra's original V3 FBX animation clips directly with animation compression OFF
/// (no keyframe decimation/modification) wherever compatible, falling back to lossless 1:1
/// uncompressed path-remapping only if hierarchy prefix differs, and wires V3 Animators + SpinRibbon.
/// </summary>
public static class IntegrateV3Animations
{
    private const string CrashV3ArtDir = "Assets/Resources/Art/Crash/AnimationsV3";
    private const string CrabV3ArtDir = "Assets/Resources/Art/Crab/AnimationsV3";

    private static readonly (string fbxPath, string key, bool loop)[] CrashSources =
    {
        ($"{CrashV3ArtDir}/Crash_Idle.fbx",         "Crash_Idle",         true),
        ($"{CrashV3ArtDir}/Crash_Idle_Special.fbx", "Crash_Idle_Special", false),
        ($"{CrashV3ArtDir}/Crash_Run.fbx",          "Crash_Run",          true),
        ("Assets/V3Motion/Crash_Jump_Stand.fbx",    "Crash_Jump_Stand",   false),
        ("Assets/V3Motion/Crash_Jump_Run.fbx",      "Crash_Jump_Run",     false),
        ($"{CrashV3ArtDir}/Crash_Fall.fbx",         "Crash_Fall",         true),
        ($"{CrashV3ArtDir}/Crash_Land.fbx",         "Crash_Land",         false),
        ("Assets/V3Motion/Crash_Spin.fbx",          "Crash_Spin",         false),
        ("Assets/V3Motion/Crash_Spin_Run.fbx",      "Crash_Spin_Run",     false),
        ("Assets/V3Motion/Crash_Spin_Air.fbx",      "Crash_Spin_Air",     false),
        ($"{CrashV3ArtDir}/Crash_Death_Quick.fbx",  "Crash_Death_Quick",  false),
    };

    private static readonly (string fbxPath, string key, bool loop)[] CrabSources =
    {
        ($"{CrabV3ArtDir}/Crab_Idle.fbx",        "Crab_Idle",        true),
        ($"{CrabV3ArtDir}/Crab_Walk_26.fbx",     "Crab_Walk_26",     true),
        ($"{CrabV3ArtDir}/Crab_Walk_Patrol.fbx", "Crab_Walk_Patrol", true),
        ($"{CrabV3ArtDir}/Crab_Walk_Left.fbx",   "Crab_Walk_Left",   true),
    };

    [MenuItem("Crash/Integrate V3 Direct Uncompressed FBX Clips")]
    public static void Run()
    {
        GameObject playerPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        GameObject crabPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab");
        if (playerPf == null || crabPf == null) throw new InvalidOperationException("Missing Player or CrabEnemy prefab.");

        GameObject pInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPf);
        GameObject cInst = (GameObject)PrefabUtility.InstantiatePrefab(crabPf);

        var crashClips = new Dictionary<string, AnimationClip>();
        var crabClips = new Dictionary<string, AnimationClip>();

        try
        {
            Transform crashAnimRoot = pInst.transform.Find("Crash Model");
            Avatar crashAvatar = crashAnimRoot.GetComponent<Animator>().avatar;

            foreach (var entry in CrashSources)
            {
                ConfigureFbxUncompressed(entry.fbxPath, entry.loop, crashAvatar);
                AnimationClip fbxClip = LoadFbxClip(entry.fbxPath);
                int missing = CountMissingBindings(fbxClip, crashAnimRoot);
                if (missing == 0)
                {
                    crashClips[entry.key] = fbxClip;
                    Debug.Log($"[V3Direct] Crash '{entry.key}' -> DIRECT FBX ({entry.fbxPath}) missing=0 len={fbxClip.length:F3}s");
                }
                else
                {
                    string outPath = $"Assets/Animations/{entry.key}.anim";
                    crashClips[entry.key] = CopyClipLosslessRemapped(fbxClip, outPath, entry.loop, crashAnimRoot, isCrab: false);
                    Debug.Log($"[V3Direct] Crash '{entry.key}' -> Lossless uncomp .anim ({missing} remapped) len={crashClips[entry.key].length:F3}s");
                }
            }

            Transform crabVisual = cInst.transform.Find("VisualPivot/Visual");
            Transform crabPivot = cInst.transform.Find("VisualPivot");
            Avatar crabAvatar = crabPivot.GetComponent<Animator>().avatar;

            foreach (var entry in CrabSources)
            {
                ConfigureFbxUncompressed(entry.fbxPath, entry.loop, crabAvatar);
                AnimationClip fbxClip = LoadFbxClip(entry.fbxPath);
                int missingOnPivot = CountMissingBindings(fbxClip, crabPivot);
                int missingOnVisual = crabVisual != null ? CountMissingBindings(fbxClip, crabVisual) : 999;

                if (missingOnPivot == 0)
                {
                    crabClips[entry.key] = fbxClip;
                    Debug.Log($"[V3Direct] Crab '{entry.key}' -> DIRECT FBX on VisualPivot missing=0 len={fbxClip.length:F3}s");
                }
                else
                {
                    string outPath = $"Assets/Animations/{entry.key}.anim";
                    crabClips[entry.key] = CopyClipLosslessRemapped(fbxClip, outPath, entry.loop, crabPivot, isCrab: true);
                    int afterMiss = CountMissingBindings(crabClips[entry.key], crabPivot);
                    Debug.Log($"[V3Direct] Crab '{entry.key}' -> Lossless uncomp .anim (pivotMiss={missingOnPivot}, visMiss={missingOnVisual} -> remappedMiss={afterMiss}) len={crabClips[entry.key].length:F3}s");
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pInst);
            UnityEngine.Object.DestroyImmediate(cInst);
        }

        AnimatorController crashCtrl = RebuildCrashAnimatorControllerV3(crashClips);
        AnimatorController crabCtrl = RebuildCrabAnimatorControllerV3(crabClips);
        GameObject v3SwirlPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/V3Motion/SpinSwirlVFX.prefab");

        UpdatePlayerPrefabV3(crashCtrl, v3SwirlPrefab);
        UpdateCrabPrefabV3(crabCtrl);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifySamplePlaybackOnPrefabs(crashClips, crabClips);
        Debug.Log("[IntegrateV3] Direct uncompressed V3 integration + transition fixes complete.");
    }

    private static void ConfigureFbxUncompressed(string fbxPath, bool loop, Avatar sourceAvatar)
    {
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) throw new FileNotFoundException($"Missing ModelImporter for {fbxPath}");

        imp.animationType = ModelImporterAnimationType.Generic;
        if (sourceAvatar != null)
        {
            imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            imp.sourceAvatar = sourceAvatar;
        }
        imp.importAnimation = true;
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.useFileScale = true;
        imp.globalScale = 1f;
        imp.animationCompression = ModelImporterAnimationCompression.Off;

        ModelImporterClipAnimation[] clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = imp.defaultClipAnimations;

        for (int i = 0; i < clips.Length; i++)
        {
            clips[i].loopTime = loop;
            clips[i].loopPose = loop;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
    }

    private static AnimationClip LoadFbxClip(string fbxPath)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) throw new InvalidOperationException($"No AnimationClip found inside {fbxPath}");
        return clip;
    }

    private static int CountMissingBindings(AnimationClip clip, Transform root)
    {
        int missing = 0;
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
            if (!string.IsNullOrEmpty(b.path) && root.Find(b.path) == null) missing++;
        return missing;
    }

    private static AnimationClip CopyClipLosslessRemapped(AnimationClip src, string outPath, bool loop, Transform targetRoot, bool isCrab)
    {
        var dst = new AnimationClip { frameRate = src.frameRate };
        foreach (var b in AnimationUtility.GetCurveBindings(src))
        {
            string mapped = RemapPath(b.path, isCrab, targetRoot);
            if (mapped == null) continue;
            AnimationCurve curve = AnimationUtility.GetEditorCurve(src, b);
            AnimationCurve exact = new AnimationCurve(curve.keys);
            dst.SetCurve(mapped, b.type, b.propertyName, exact);
        }

        var settings = AnimationUtility.GetAnimationClipSettings(dst);
        settings.loopTime = loop;
        settings.loopBlend = loop;
        AnimationUtility.SetAnimationClipSettings(dst, settings);

        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath) != null)
            AssetDatabase.DeleteAsset(outPath);
        AssetDatabase.CreateAsset(dst, outPath);
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
    }

    private static string RemapPath(string rawPath, bool isCrab, Transform targetRoot)
    {
        if (string.IsNullOrEmpty(rawPath)) return null;
        if (targetRoot.Find(rawPath) != null) return rawPath;
        if (!isCrab)
        {
            if (rawPath.StartsWith("Armature/"))
            {
                string s = rawPath.Substring("Armature/".Length);
                if (targetRoot.Find(s) != null) return s;
            }
            return null;
        }
        string c1 = $"Visual/{rawPath}";
        if (targetRoot.Find(c1) != null) return c1;
        if (rawPath.StartsWith("SK_CE3631_Crab.ao/"))
        {
            string c2 = "Visual/" + rawPath.Substring("SK_CE3631_Crab.ao/".Length);
            if (targetRoot.Find(c2) != null) return c2;
        }
        return null;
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

        // Names match MotionV3.SpinRibbon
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
        idleToSpecial.duration = 0.20f;
        idleToSpecial.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");
        idleToSpecial.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var specialToIdle = idleSpecialState.AddTransition(idleState);
        specialToIdle.hasExitTime = true;
        specialToIdle.exitTime = 0.98f;
        specialToIdle.duration = 0.18f;

        var specialToRun = AddFastTransition(idleSpecialState, runState, 0.06f);
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var idleToRun = AddFastTransition(idleState, runState, 0.06f);
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var runToIdle = AddFastTransition(runState, idleState, 0.08f);
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        // Standing vs Running Jumps
        AddAirTransitionsV3(idleState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(idleSpecialState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(runState, jumpStandState, jumpRunState, fallState);
        AddAirTransitionsV3(landState, jumpStandState, jumpRunState, fallState);

        // Jump -> Fall (only when genuinely descending or when Jump clip finishes at apex) and Jump -> Land
        foreach (AnimatorState jSt in new[] { jumpStandState, jumpRunState })
        {
            var jToFallVelocity = AddFastTransition(jSt, fallState, 0.10f);
            jToFallVelocity.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            jToFallVelocity.AddCondition(AnimatorConditionMode.Less, -1.2f, "verticalVelocity");

            var jToFallClipEnd = jSt.AddTransition(fallState);
            jToFallClipEnd.hasExitTime = true;
            jToFallClipEnd.exitTime = 0.94f;
            jToFallClipEnd.duration = 0.08f;
            jToFallClipEnd.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");

            var jToLand = AddFastTransition(jSt, landState, 0.04f);
            jToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            jToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");
        }

        var fallToLand = AddFastTransition(fallState, landState, 0.04f);
        fallToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        fallToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var landToRun = AddFastTransition(landState, runState, 0.05f);
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var landToIdle = landState.AddTransition(idleState);
        landToIdle.hasExitTime = true;
        landToIdle.exitTime = 0.92f;
        landToIdle.duration = 0.08f;
        landToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        // Spin transitions attached ONLY to non-spin states so active 0.35s spins are never interrupted mid-swing
        foreach (AnimatorState src in new[] { idleState, idleSpecialState, runState, jumpStandState, jumpRunState, fallState, landState })
        {
            var tStand = AddFastTransition(src, spinStandState, 0.03f);
            tStand.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
            tStand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            tStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");
            tStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
            tStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

            var tRun = AddFastTransition(src, spinRunState, 0.03f);
            tRun.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
            tRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            tRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
            tRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
            tRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

            var tAir = AddFastTransition(src, spinAirState, 0.03f);
            tAir.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
            tAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            tAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
            tAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");
        }

        foreach (AnimatorState spSt in new[] { spinStandState, spinRunState, spinAirState })
        {
            var spToFall = AddFastTransition(spSt, fallState, 0.08f);
            spToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");

            var spToRun = AddFastTransition(spSt, runState, 0.08f);
            spToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
            spToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
            spToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

            var spToIdle = AddFastTransition(spSt, idleState, 0.08f);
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

        var deathToIdle = AddFastTransition(deathState, idleState, 0.04f);
        deathToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");

        var anyToPitFall = sm.AddAnyStateTransition(fallState);
        anyToPitFall.hasExitTime = false;
        anyToPitFall.duration = 0.06f;
        anyToPitFall.canTransitionToSelf = false;
        anyToPitFall.AddCondition(AnimatorConditionMode.If, 0f, "isPitDead");

        var pitFallToIdle = AddFastTransition(fallState, idleState, 0.04f);
        pitFallToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        pitFallToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void AddAirTransitionsV3(AnimatorState from, AnimatorState jumpStand, AnimatorState jumpRun, AnimatorState fallState)
    {
        var toJumpRun = AddFastTransition(from, jumpRun, 0.04f);
        toJumpRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJumpRun.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
        toJumpRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

        var toJumpStand = AddFastTransition(from, jumpStand, 0.04f);
        toJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJumpStand.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");
        toJumpStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        var toFall = AddFastTransition(from, fallState, 0.08f);
        toFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toFall.AddCondition(AnimatorConditionMode.Less, -1.2f, "verticalVelocity");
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

        var toWalk26 = AddFastTransition(idle, walk26, 0.06f);
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        toWalk26.AddCondition(AnimatorConditionMode.If, 0f, "isSpeed26");

        var toWalkPatrol = AddFastTransition(idle, walkPatrol, 0.06f);
        toWalkPatrol.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalkPatrol.AddCondition(AnimatorConditionMode.If, 0f, "moveRight");
        toWalkPatrol.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpeed26");

        var toWalkLeft = AddFastTransition(idle, walkLeft, 0.06f);
        toWalkLeft.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        toWalkLeft.AddCondition(AnimatorConditionMode.IfNot, 0f, "moveRight");

        foreach (AnimatorState wSt in new[] { walk26, walkPatrol, walkLeft })
        {
            var toIdle = AddFastTransition(wSt, idle, 0.06f);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isMoving");
        }

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static AnimatorStateTransition AddFastTransition(AnimatorState from, AnimatorState to, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = duration;
        return t;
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
        GameObject pInst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            Transform cm = pInst.transform.Find("Crash Model");
            Transform probeBone = cm.Find("Bone_Root/Bone_Pelvis/Bone_R_illium/Bone_R_Thigh") ?? cm;
            foreach (var kv in crashClips)
            {
                int miss = CountMissingBindings(kv.Value, cm);
                kv.Value.SampleAnimation(cm.gameObject, 0f);
                Quaternion q0 = probeBone.localRotation;
                kv.Value.SampleAnimation(cm.gameObject, kv.Value.length * 0.45f);
                float deg = Quaternion.Angle(q0, probeBone.localRotation);
                Debug.Log($"[V3DirectSample] Crash '{kv.Key}' len={kv.Value.length:F3}s missing={miss} boneDelta={deg:F1}deg");
                if (miss > 0) throw new InvalidOperationException($"Crash clip {kv.Key} missing={miss}");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(pInst); }

        GameObject cInst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab"));
        try
        {
            Transform vp = cInst.transform.Find("VisualPivot");
            Transform probeBone = vp.Find("Visual/SK_CE3631_Crab.ao/root/body") ?? vp;
            foreach (var kv in crabClips)
            {
                int miss = CountMissingBindings(kv.Value, vp);
                kv.Value.SampleAnimation(vp.gameObject, 0f);
                Quaternion q0 = probeBone.localRotation;
                kv.Value.SampleAnimation(vp.gameObject, kv.Value.length * 0.45f);
                float deg = Quaternion.Angle(q0, probeBone.localRotation);
                Debug.Log($"[V3DirectSample] Crab '{kv.Key}' len={kv.Value.length:F3}s missing={miss} boneDelta={deg:F1}deg");
                if (miss > 0) throw new InvalidOperationException($"Crab clip {kv.Key} missing={miss}");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(cInst); }
    }
}
