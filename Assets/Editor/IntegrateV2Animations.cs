#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class IntegrateV2Animations
{
    private const int GroundLayer = 6;
    private const int DebrisLayer = 7;

    private static readonly (string fbxName, string outAnimName, bool loop)[] CrashClips =
    {
        ("Crash_Run_V2.fbx",          "Crash_Run",          true),
        ("Crash_Idle_V2.fbx",         "Crash_Idle",         true),
        ("Crash_Idle_Special_V2.fbx", "Crash_Idle_Special", false),
        ("Crash_Jump_V2.fbx",         "Crash_Jump",         false),
        ("Crash_Fall_V2.fbx",         "Crash_Fall",         true),
        ("Crash_Land_V2.fbx",         "Crash_Land",         false),
        ("Crash_Spin_V2.fbx",         "Crash_Spin",         false),
        ("Crash_Death_V2.fbx",        "Crash_Death",        false),
    };

    private static readonly (string fbxName, string outAnimName, bool loop)[] CrabClips =
    {
        ("Crab_Walk_V2.fbx", "Crab_Walk", true),
        ("Crab_Idle_V2.fbx", "Crab_Idle", true),
    };

    [MenuItem("Crash/Integrate V2 Animations and Assets")]
    public static void RunIntegration()
    {
        Debug.Log("[IntegrateV2] Starting V2 Animation & Asset Integration...");

        EnsureDebrisLayer();
        ConfigureFbxImporters();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameObject crashFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crash/CrashSkylanders.FBX");
        GameObject crabFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crab/Crab.fbx");
        if (crashFbx == null || crabFbx == null)
        {
            Debug.LogError("[IntegrateV2] Missing original CrashSkylanders.FBX or Crab.fbx!");
            return;
        }

        GameObject tempCrash = UnityEngine.Object.Instantiate(crashFbx);
        GameObject tempCrabPivot = new GameObject("VisualPivot");
        GameObject tempCrabVisual = UnityEngine.Object.Instantiate(crabFbx, tempCrabPivot.transform, false);
        tempCrabVisual.name = "Visual";

        LogHierarchySample("CrashSkylanders.FBX", tempCrash.transform);
        LogHierarchySample("Crab.fbx (under VisualPivot)", tempCrabPivot.transform);

        var crashAnimMap = new Dictionary<string, AnimationClip>();
        foreach (var (fbxName, outName, loop) in CrashClips)
        {
            string fbxPath = $"Assets/Resources/Art/Crash/AnimationsV2/{fbxName}";
            string outPath = $"Assets/Animations/{outName}.anim";
            AnimationClip clip = ExtractAndRemapClip(fbxPath, outPath, loop, tempCrash.transform, isCrab: false);
            if (clip != null) crashAnimMap[outName] = clip;
        }

        var crabAnimMap = new Dictionary<string, AnimationClip>();
        foreach (var (fbxName, outName, loop) in CrabClips)
        {
            string fbxPath = $"Assets/Resources/Art/Crab/AnimationsV2/{fbxName}";
            string outPath = $"Assets/Animations/{outName}.anim";
            AnimationClip clip = ExtractAndRemapClip(fbxPath, outPath, loop, tempCrabPivot.transform, isCrab: true);
            if (clip != null) crabAnimMap[outName] = clip;
        }

        UnityEngine.Object.DestroyImmediate(tempCrash);
        UnityEngine.Object.DestroyImmediate(tempCrabPivot);

        AnimatorController crashCtrl = RebuildCrashAnimatorController(crashAnimMap);
        AnimatorController crabCtrl = RebuildCrabAnimatorController(crabAnimMap);

        GameObject swirlVfxPrefab = ConfigureSpinSwirlAsset();
        UpdatePlayerPrefab(crashCtrl, swirlVfxPrefab);
        UpdateCrabPrefab(crabCtrl);

        GameObject debrisPrefab = BuildCrateDebrisPrefab();
        WireAllCratePrefabs(debrisPrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[IntegrateV2] Completed V2 Animation & Asset Integration successfully!");
    }

    private static void EnsureDebrisLayer()
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        if (layers != null && layers.arraySize > DebrisLayer)
        {
            SerializedProperty sp = layers.GetArrayElementAtIndex(DebrisLayer);
            if (string.IsNullOrEmpty(sp.stringValue))
                sp.stringValue = "Debris";
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }
        Physics.IgnoreLayerCollision(DebrisLayer, 0, true);
        Physics.IgnoreLayerCollision(DebrisLayer, DebrisLayer, true);
    }

    private static void ConfigureFbxImporters()
    {
        foreach (var (fbxName, _, _) in CrashClips)
            ConfigureAnimImporter($"Assets/Resources/Art/Crash/AnimationsV2/{fbxName}");
        foreach (var (fbxName, _, _) in CrabClips)
            ConfigureAnimImporter($"Assets/Resources/Art/Crab/AnimationsV2/{fbxName}");

        ModelImporter swirlImp = AssetImporter.GetAtPath("Assets/Resources/Art/Crash/VFX/Crash_Spin_Swirl_V2.fbx") as ModelImporter;
        if (swirlImp != null)
        {
            swirlImp.importAnimation = false;
            swirlImp.materialImportMode = ModelImporterMaterialImportMode.None;
            swirlImp.useFileScale = true;
            swirlImp.globalScale = 1f;
            swirlImp.SaveAndReimport();
        }

        ModelImporter debrisImp = AssetImporter.GetAtPath("Assets/Art/Crates/DebrisV2/Crate_Debris_V2.fbx") as ModelImporter;
        if (debrisImp != null)
        {
            debrisImp.importAnimation = false;
            debrisImp.useFileScale = true;
            debrisImp.globalScale = 1f;
            debrisImp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            debrisImp.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            debrisImp.SaveAndReimport();
        }
    }

    internal static void ConfigureAnimImporter(string assetPath)
    {
        ModelImporter imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (imp == null)
        {
            Debug.LogWarning($"[IntegrateV2] Importer missing for {assetPath}");
            return;
        }
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        imp.importAnimation = true;
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.useFileScale = true;
        imp.globalScale = 1f;
        imp.animationCompression = ModelImporterAnimationCompression.Optimal;
        imp.animationRotationError = 0.05f;
        imp.animationPositionError = 0.0005f;
        imp.animationScaleError = 0.001f;
        imp.SaveAndReimport();
    }

    private static void LogHierarchySample(string label, Transform root)
    {
        var names = new List<string>();
        CollectPaths(root, "", names, 10);
        Debug.Log($"[IntegrateV2] {label} hierarchy sample: {string.Join(" | ", names)}");
    }

    private static void CollectPaths(Transform tf, string prefix, List<string> outList, int maxCount)
    {
        if (outList.Count >= maxCount) return;
        for (int i = 0; i < tf.childCount; i++)
        {
            Transform ch = tf.GetChild(i);
            string p = string.IsNullOrEmpty(prefix) ? ch.name : $"{prefix}/{ch.name}";
            outList.Add(p);
            CollectPaths(ch, p, outList, maxCount);
        }
    }

    internal static AnimationClip ExtractAndRemapClip(string fbxPath, string outAnimPath, bool loop, Transform targetRoot, bool isCrab)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        AnimationClip srcClip = null;
        foreach (var obj in assets)
        {
            if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
            {
                srcClip = ac;
                break;
            }
        }
        if (srcClip == null)
        {
            Debug.LogError($"[IntegrateV2] No AnimationClip found in {fbxPath}");
            return null;
        }

        AnimationClip dstClip = new AnimationClip
        {
            name = Path.GetFileNameWithoutExtension(outAnimPath),
            frameRate = srcClip.frameRate > 0 ? srcClip.frameRate : 60f
        };

        EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(srcClip);
        int matched = 0;
        int total = bindings.Length;
        float minRootPosY = float.MaxValue;
        float maxRootPosY = float.MinValue;

        Transform boneRootTarget = isCrab
            ? targetRoot.Find("Visual/SK_CE3631_Crab.ao/root") ?? targetRoot.Find("Visual/root")
            : targetRoot.Find("Bone_Root");

        float posScale = 1f;
        if (!isCrab)
        {
            GameObject fbxRootObj = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Transform v2Arm = fbxRootObj != null ? fbxRootObj.transform.Find("Armature") : null;
            if (v2Arm != null && v2Arm.localScale.y > 1.01f)
                posScale = v2Arm.localScale.y; // exact 2.54f unit scale compensation when stripping Armature!
        }

        int keptCurves = 0;
        foreach (EditorCurveBinding b in bindings)
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(srcClip, b);
            if (curve == null || curve.length == 0) continue;

            string newPath = RemapCurvePath(b.path, isCrab, targetRoot);
            if (newPath == null) continue;

            Transform matchedTf = targetRoot.Find(newPath);
            if (matchedTf != null)
                matched++;

            if (!isCrab && Math.Abs(posScale - 1f) > 0.001f && b.propertyName.StartsWith("m_LocalPosition."))
            {
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value *= posScale;
                    keys[i].inTangent *= posScale;
                    keys[i].outTangent *= posScale;
                }
                curve = new AnimationCurve(keys);
            }

            if (!isCrab && newPath == "Bone_Root" && b.propertyName == "m_LocalPosition.y")
            {
                foreach (var kf in curve.keys)
                {
                    minRootPosY = Mathf.Min(minRootPosY, kf.value);
                    maxRootPosY = Mathf.Max(maxRootPosY, kf.value);
                }
            }

            AnimationCurve optimized = OptimizeCurve(curve, b.propertyName, newPath, matchedTf, isCrab);
            if (optimized == null)
                continue;

            keptCurves++;
            EditorCurveBinding nb = b;
            nb.path = newPath;
            AnimationUtility.SetEditorCurve(dstClip, nb, optimized);
        }

        dstClip.EnsureQuaternionContinuity();
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(dstClip);
        settings.loopTime = loop;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalOrientation = true;
        AnimationUtility.SetAnimationClipSettings(dstClip, settings);

        AssetDatabase.DeleteAsset(outAnimPath);
        AssetDatabase.CreateAsset(dstClip, outAnimPath);

        string rootInfo = (!isCrab && boneRootTarget != null && minRootPosY < float.MaxValue)
            ? $" | Bone_Root.localPos.y=[{minRootPosY:F3}..{maxRootPosY:F3}] (target rest={boneRootTarget.localPosition.y:F3})"
            : "";
        Debug.Log($"[IntegrateV2] Extracted {outAnimPath}: len={dstClip.length:F3}s fps={dstClip.frameRate} loop={loop} matched={matched}/{total} keptCurves={keptCurves}{rootInfo}");
        return dstClip;
    }

    private static AnimationCurve OptimizeCurve(AnimationCurve src, string propName, string path, Transform restTf, bool isCrab)
    {
        Keyframe[] keys = src.keys;
        if (keys == null || keys.Length == 0) return null;

        float minV = float.MaxValue, maxV = float.MinValue;
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i].value < minV) minV = keys[i].value;
            if (keys[i].value > maxV) maxV = keys[i].value;
        }
        float range = maxV - minV;

        bool isConstant = range < 1e-5f;
        if (isConstant)
        {
            float v = keys[0].value;
            // Drop identity scales and non-translating child bone rest positions.
            if (propName.StartsWith("m_LocalScale.") && restTf != null)
            {
                float restS = propName.EndsWith(".x") ? restTf.localScale.x : (propName.EndsWith(".y") ? restTf.localScale.y : restTf.localScale.z);
                if (Mathf.Abs(v - restS) < 5e-4f) return null;
            }
            if (propName.StartsWith("m_LocalPosition.") && restTf != null && path != "Bone_Root" && !isCrab)
            {
                float restP = propName.EndsWith(".x") ? restTf.localPosition.x : (propName.EndsWith(".y") ? restTf.localPosition.y : restTf.localPosition.z);
                if (Mathf.Abs(v - restP) < 5e-5f) return null;
            }
            return AnimationCurve.Constant(keys[0].time, keys[keys.Length - 1].time, v);
        }

        if (keys.Length <= 4)
            return src;

        // Error-bounded Ramer-Douglas-Peucker keyframe decimation preserving endpoints and tangents.
        float eps = propName.StartsWith("m_LocalRotation.") ? 0.00020f : 0.00025f;
        var keep = new bool[keys.Length];
        keep[0] = true;
        keep[keys.Length - 1] = true;
        DecimateRdp(keys, 0, keys.Length - 1, eps, keep);

        var reduced = new List<Keyframe>(keys.Length);
        for (int i = 0; i < keys.Length; i++)
        {
            if (keep[i]) reduced.Add(keys[i]);
        }

        var result = new AnimationCurve(reduced.ToArray());
        for (int i = 0; i < result.length; i++)
            result.SmoothTangents(i, 0f);
        return result;
    }

    private static void DecimateRdp(Keyframe[] keys, int start, int end, float eps, bool[] keep)
    {
        if (end <= start + 1) return;
        float t0 = keys[start].time, v0 = keys[start].value;
        float t1 = keys[end].time, v1 = keys[end].value;
        float dt = Mathf.Max(1e-6f, t1 - t0);

        float maxErr = -1f;
        int maxIdx = -1;
        for (int i = start + 1; i < end; i++)
        {
            float alpha = (keys[i].time - t0) / dt;
            float interp = Mathf.Lerp(v0, v1, alpha);
            float err = Mathf.Abs(keys[i].value - interp);
            if (err > maxErr)
            {
                maxErr = err;
                maxIdx = i;
            }
        }

        if (maxErr > eps && maxIdx > start)
        {
            keep[maxIdx] = true;
            DecimateRdp(keys, start, maxIdx, eps, keep);
            DecimateRdp(keys, maxIdx, end, eps, keep);
        }
    }

    private static string RemapCurvePath(string rawPath, bool isCrab, Transform targetRoot)
    {
        if (string.IsNullOrEmpty(rawPath)) return null;

        if (!isCrab)
        {
            if (rawPath == "Armature") return null;
            if (rawPath.StartsWith("Armature/"))
                return rawPath.Substring("Armature/".Length);
            return rawPath;
        }
        else
        {
            string candidate1 = $"Visual/{rawPath}";
            if (targetRoot.Find(candidate1) != null)
                return candidate1;

            if (rawPath == "SK_CE3631_Crab.ao")
                return targetRoot.Find("Visual/SK_CE3631_Crab.ao") != null ? "Visual/SK_CE3631_Crab.ao" : null;

            if (rawPath.StartsWith("SK_CE3631_Crab.ao/"))
            {
                string stripped = "Visual/" + rawPath.Substring("SK_CE3631_Crab.ao/".Length);
                if (targetRoot.Find(stripped) != null)
                    return stripped;
            }
            return candidate1;
        }
    }

    private static AnimatorController RebuildCrashAnimatorController(Dictionary<string, AnimationClip> clips)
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

        AnimatorState jumpState = sm.AddState("Jumping");
        jumpState.motion = clips["Crash_Jump"];

        AnimatorState fallState = sm.AddState("Falling");
        fallState.motion = clips["Crash_Fall"];

        AnimatorState landState = sm.AddState("Landing");
        landState.motion = clips["Crash_Land"];

        AnimatorState spinState = sm.AddState("Spinning");
        spinState.motion = clips["Crash_Spin"];

        AnimatorState deathState = sm.AddState("Death");
        deathState.motion = clips["Crash_Death"];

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

        var specialToRun = AddFastTransition(idleSpecialState, runState, 0.05f);
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        specialToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var idleToRun = AddFastTransition(idleState, runState, 0.06f);
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var runToIdle = AddFastTransition(runState, idleState, 0.08f);
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        AddAirTransitions(idleState, jumpState, fallState);
        AddAirTransitions(idleSpecialState, jumpState, fallState);
        AddAirTransitions(runState, jumpState, fallState);
        AddAirTransitions(landState, jumpState, fallState);

        var jumpToFall = AddFastTransition(jumpState, fallState, 0.08f);
        jumpToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        jumpToFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");

        var jumpToLand = AddFastTransition(jumpState, landState, 0.04f);
        jumpToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var fallToLand = AddFastTransition(fallState, landState, 0.04f);
        fallToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        fallToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var landToRun = AddFastTransition(landState, runState, 0.05f);
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        landToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var landToIdle = landState.AddTransition(idleState);
        landToIdle.hasExitTime = true;
        landToIdle.exitTime = 0.85f;
        landToIdle.duration = 0.10f;
        landToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        var anyToSpin = sm.AddAnyStateTransition(spinState);
        anyToSpin.hasExitTime = false;
        anyToSpin.duration = 0.03f;
        anyToSpin.canTransitionToSelf = false;
        anyToSpin.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
        anyToSpin.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
        anyToSpin.AddCondition(AnimatorConditionMode.IfNot, 0f, "isPitDead");

        var spinToFall = AddFastTransition(spinState, fallState, 0.06f);
        spinToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
        spinToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        spinToFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");

        var spinToJump = AddFastTransition(spinState, jumpState, 0.06f);
        spinToJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
        spinToJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        spinToJump.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");

        var spinToRun = AddFastTransition(spinState, runState, 0.06f);
        spinToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
        spinToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        spinToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

        var spinToIdle = AddFastTransition(spinState, idleState, 0.06f);
        spinToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");
        spinToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        spinToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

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

    private static void AddAirTransitions(AnimatorState from, AnimatorState jumpState, AnimatorState fallState)
    {
        var toJump = AddFastTransition(from, jumpState, 0.04f);
        toJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJump.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");

        var toFall = AddFastTransition(from, fallState, 0.08f);
        toFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");
    }

    internal static AnimatorStateTransition AddFastTransition(AnimatorState from, AnimatorState to, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = duration;
        return t;
    }

    private static AnimatorController RebuildCrabAnimatorController(Dictionary<string, AnimationClip> clips)
    {
        string path = "Assets/Animations/CrabAnimator.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("isMoving", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("CrabIdle");
        idle.motion = clips["Crab_Idle"];
        sm.defaultState = idle;

        AnimatorState walk = sm.AddState("CrabWalk");
        walk.motion = clips["Crab_Walk"];
        walk.speed = 1.0f;

        var toWalk = AddFastTransition(idle, walk, 0.08f);
        toWalk.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        var toIdle = AddFastTransition(walk, idle, 0.08f);
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isMoving");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static GameObject ConfigureSpinSwirlAsset()
    {
        GameObject swirlMeshFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crash/VFX/Crash_Spin_Swirl_V2.fbx");
        if (swirlMeshFbx == null) return null;

        Material matOuter = CreateTransparentSwirlMat("Assets/Materials/SpinSwirlOuter.mat", new Color(1.0f, 0.44f, 0.04f, 0.42f), new Color(1.0f, 0.40f, 0.02f) * 1.1f);
        Material matMid = CreateTransparentSwirlMat("Assets/Materials/SpinSwirlMid.mat", new Color(1.0f, 0.74f, 0.10f, 0.56f), new Color(1.0f, 0.68f, 0.08f) * 1.4f);
        Material matCore = CreateTransparentSwirlMat("Assets/Materials/SpinSwirlCore.mat", new Color(1.0f, 0.94f, 0.42f, 0.65f), new Color(1.0f, 0.90f, 0.35f) * 1.6f);

        GameObject root = new GameObject("SpinSwirlVFX");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(swirlMeshFbx);
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localScale = Vector3.one;

        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            r.sharedMaterial = n.Contains("Core") ? matCore : (n.Contains("Mid") ? matMid : matOuter);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Debug.Log($"[IntegrateV2] Swirl child '{n}' bounds.size={r.bounds.size} center={r.bounds.center}");
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/SpinSwirlVFX.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static Material CreateTransparentSwirlMat(string path, Color color, Color emission)
    {
        Shader sh = Shader.Find("Particles/Standard Unlit");
        if (sh == null) sh = Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = sh;
        mat.color = color;
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        mat.renderQueue = 3100;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void UpdatePlayerPrefab(AnimatorController crashCtrl, GameObject swirlVfxPrefab)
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

            Transform existingSwirl = crashModel.Find("SpinSwirlVFX");
            if (existingSwirl != null)
                UnityEngine.Object.DestroyImmediate(existingSwirl.gameObject);

            if (swirlVfxPrefab != null)
            {
                GameObject swirl = (GameObject)PrefabUtility.InstantiatePrefab(swirlVfxPrefab, crashModel);
                swirl.name = "SpinSwirlVFX";
                swirl.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                swirl.transform.localRotation = Quaternion.identity;
                swirl.transform.localScale = new Vector3(0.58f, 0.72f, 0.58f);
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

    private static void UpdateCrabPrefab(AnimatorController crabCtrl)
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

    private static GameObject BuildCrateDebrisPrefab()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Crates/DebrisV2/Crate_Debris_V2.fbx");
        if (fbx == null)
        {
            Debug.LogError("[IntegrateV2] Missing Crate_Debris_V2.fbx!");
            return null;
        }

        Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/t0023_0.png");
        Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CrateDebrisWood.mat");
        if (woodMat == null)
        {
            woodMat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(woodMat, "Assets/Materials/CrateDebrisWood.mat");
        }
        woodMat.mainTexture = woodTex;
        woodMat.color = Color.white;
        if (woodMat.HasProperty("_Glossiness")) woodMat.SetFloat("_Glossiness", 0.12f);
        EditorUtility.SetDirty(woodMat);

        GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        root.name = "CrateShatterDebris";
        root.layer = DebrisLayer;

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer mr in renderers)
        {
            GameObject shard = mr.gameObject;
            shard.layer = DebrisLayer;
            Material[] mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = woodMat;
            mr.sharedMaterials = mats;

            BoxCollider bc = shard.GetComponent<BoxCollider>();
            if (bc == null) bc = shard.AddComponent<BoxCollider>();
            bc.size *= 0.85f;

            Rigidbody rb = shard.GetComponent<Rigidbody>();
            if (rb == null) rb = shard.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.2f;
        }

        GameObject savedMain = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/CrateShatterDebris.prefab");
        GameObject savedRes = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/CrateShatterDebris.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[IntegrateV2] Built CrateShatterDebris prefab with {renderers.Length} wooden plank/splinter shards.");
        return savedMain != null ? savedMain : savedRes;
    }

    private static void WireAllCratePrefabs(GameObject debrisPrefab)
    {
        string[] cratePrefabs =
        {
            "Assets/Prefabs/CrateBasic.prefab",
            "Assets/Prefabs/CrateWumpa.prefab",
            "Assets/Prefabs/CrateLife.prefab",
            "Assets/Prefabs/CrateAkuAku.prefab",
            "Assets/Prefabs/CrateCheckpoint.prefab",
            "Assets/Prefabs/CrateTNT.prefab",
            "Assets/Prefabs/CrateNitro.prefab",
        };
        foreach (string p in cratePrefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(p);
            CrashCrate cc = root.GetComponent<CrashCrate>();
            if (cc != null)
            {
                SerializedObject so = new SerializedObject(cc);
                so.FindProperty("shatterDebrisPrefab").objectReferenceValue = debrisPrefab;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, p);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
#endif
