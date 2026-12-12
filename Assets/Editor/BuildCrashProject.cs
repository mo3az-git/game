#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds all Crash Bandicoot project assets (Materials, Animations, AnimatorControllers,
/// Prefabs using uploaded Crash models, MainMenu, Level1 N. Sanity Beach, Level2 Arctic Antics).
/// </summary>
public static class BuildCrashProject
{
    private const int GroundLayer = 6;
    private const float CrateSize = 1.1f;

    [MenuItem("Crash/Rebuild All Project Scenes and Assets")]
    public static void BuildAll()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Crash_Idle_Special.anim") != null)
        {
            Debug.LogWarning("[BuildCrashProject] Guarded: V2 animations and Phase 3 environments are active. Aborting legacy primitive rebuild to prevent overwriting CrashAnimator, V2 clips, or upgraded scenes. Use 'Crash/Integrate V2 Animations and Assets' or 'Crash/Build Phase 3 Environments' instead.");
            return;
        }
        EnsureFolders();

        PhysicsMaterial noFrictionMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/FloorFriction.physicMaterial");

        // 1. Materials
        Material beachFloorMat = CreateOrUpdateMaterial("Assets/Materials/BeachSandFloor.mat",
            new Color(1.0f, 0.92f, 0.72f),
            Resources.Load<Texture2D>("Art/Environment/JungleTempleStone"),
            new Vector2(2f, 4f), 0.08f);

        Texture2D arcticSnowTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/ArcticAntics/552adc41.png");
        Material arcticFloorMat = CreateOrUpdateMaterial("Assets/Materials/ArcticIceFloor.mat",
            new Color(0.88f, 0.95f, 1.0f),
            arcticSnowTex != null ? arcticSnowTex : Resources.Load<Texture2D>("Art/Environment/JungleTempleStone"),
            new Vector2(2f, 4f), 0.35f);

        Material waterMat = CreateOrUpdateMaterial("Assets/Materials/TropicalWater.mat",
            new Color(0.08f, 0.56f, 0.78f), null, Vector2.one, 0.65f);
        Material arcticWaterMat = CreateOrUpdateMaterial("Assets/Materials/ArcticWater.mat",
            new Color(0.10f, 0.32f, 0.56f), null, Vector2.one, 0.75f);
        Material grassMat = CreateOrUpdateMaterial("Assets/Materials/JungleGrass.mat",
            new Color(0.18f, 0.55f, 0.22f), null, Vector2.one, 0.1f);
        Material barkMat = CreateOrUpdateMaterial("Assets/Materials/WoodBark.mat",
            new Color(0.45f, 0.27f, 0.14f), null, Vector2.one, 0.05f);
        Material finishMat = CreateOrUpdateMaterial("Assets/Materials/FinishPad.mat",
            new Color(0.18f, 0.75f, 1.0f), null, Vector2.one, 0.75f);
        Material crateBasicFallbackMat = CreateOrUpdateMaterial("Assets/Materials/CrateBasic.mat",
            new Color(0.72f, 0.48f, 0.24f), null, Vector2.one, 0.1f);
        Material clearGemMat = CreateOrUpdateMaterial("Assets/Materials/ClearGemCrystal.mat",
            new Color(0.85f, 0.96f, 1.0f), null, Vector2.one, 0.92f);

        // 2. Animator Controllers & Clips (Lab 6)
        AnimatorController crashController = BuildCrashAnimatorController();
        AnimatorController crabController = BuildCrabAnimatorController();

        // 3. Prefabs
        GameObject playerPrefab = BuildPlayerPrefab(noFrictionMat, crateBasicFallbackMat, crashController);
        GameObject wumpaPrefab = BuildWumpaPrefab();
        GameObject crabPrefab = BuildCrabPrefab(crabController);
        GameObject finishPrefab = BuildFinishPadPrefab(finishMat, clearGemMat);
        GameObject palmPrefab = BuildPalmTreePrefab(barkMat, grassMat, beachFloorMat);

        GameObject crateBasicPrefab = BuildCratePrefab("CrateBasic", CrateType.Basic, "Assets/Art/Crates/qmark.obj");
        GameObject crateWumpaPrefab = BuildCratePrefab("CrateWumpa", CrateType.Wumpa, "Assets/Art/Crates/bounce_crate.obj");
        GameObject crateLifePrefab = BuildCratePrefab("CrateLife", CrateType.Life, "Assets/Art/Crates/1up.obj");
        GameObject crateAkuPrefab = BuildCratePrefab("CrateAkuAku", CrateType.AkuAku, "Assets/Art/Crates/akuaku.obj");
        GameObject crateCheckPrefab = BuildCratePrefab("CrateCheckpoint", CrateType.Checkpoint, "Assets/Art/Crates/checkpoint.obj");
        GameObject crateTntPrefab = BuildCratePrefab("CrateTNT", CrateType.TNT, "Assets/Art/Crates/tnt.obj");
        GameObject crateNitroPrefab = BuildCratePrefab("CrateNitro", CrateType.Nitro, "Assets/Art/Crates/nitro.obj");

        // 4. Scenes
        BuildMainMenuScene();
        BuildLevel1Scene(noFrictionMat, beachFloorMat, waterMat,
            playerPrefab, wumpaPrefab, crabPrefab, finishPrefab, palmPrefab,
            crateBasicPrefab, crateWumpaPrefab, crateLifePrefab, crateAkuPrefab,
            crateCheckPrefab, crateTntPrefab, crateNitroPrefab);
        BuildLevel2Scene(noFrictionMat, arcticFloorMat, arcticWaterMat,
            playerPrefab, wumpaPrefab, crabPrefab, finishPrefab,
            crateBasicPrefab, crateWumpaPrefab, crateLifePrefab, crateAkuPrefab,
            crateCheckPrefab, crateTntPrefab, crateNitroPrefab);

        // 5. Build Settings (0 = MainMenu, 1 = Level1, 2 = Level2; keep InfiniteRunner.unity as backup)
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Level1.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Level2.unity", true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity", OpenSceneMode.Single);
        Debug.Log("[BuildCrashProject] Rebuilt all assets with Crates, AkuAku, Gems, Logo, ArcticAntics, improved jump & camera, and fixed Crab animation.");
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets", "Animations");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets", "Scenes");
    }

    private static void EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static Material CreateOrUpdateMaterial(string path, Color color, Texture2D mainTex, Vector2 tiling, float smoothness)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.color = color;
        mat.mainTexture = mainTex;
        mat.mainTextureScale = tiling;
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ==================== ANIMATIONS (LAB 6) ====================

    private static AnimatorController BuildCrashAnimatorController()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crash/CrashSkylanders.FBX");
        GameObject temp = fbx != null ? Object.Instantiate(fbx) : null;

        string lThighPath = "Bone_Root/Bone_Pelvis/Bone_L_illium/Bone_L_Thigh";
        string rThighPath = "Bone_Root/Bone_Pelvis/Bone_R_illium/Bone_R_Thigh";
        string lArmPath = "Bone_Root/Bone_Spine1/Bone_Spine2/Bone_Spine3/Bone_Spine4/Bone_L_Clavicle/Bone_L_UpperArm";
        string rArmPath = "Bone_Root/Bone_Spine1/Bone_Spine2/Bone_Spine3/Bone_Spine4/Bone_R_Clavicle/Bone_R_UpperArm";

        AnimationClip idleClip = CreateCrashClip("Assets/Animations/Crash_Idle.anim", true, temp, 1.0f,
            rootY0: 1.25f, rootYMid: 1.30f, rootScaleEnd: Vector3.one,
            lThighSwing: 0f, rThighSwing: 0f, lArmSwing: 0f, rArmSwing: 0f, armsOut: 0f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        AnimationClip runClip = CreateCrashClip("Assets/Animations/Crash_Run.anim", true, temp, 0.44f,
            rootY0: 1.24f, rootYMid: 1.40f, rootScaleEnd: Vector3.one,
            lThighSwing: 36f, rThighSwing: -36f, lArmSwing: -32f, rArmSwing: 32f, armsOut: 0f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        AnimationClip jumpClip = CreateCrashClip("Assets/Animations/Crash_Jump.anim", false, temp, 0.35f,
            rootY0: 1.36f, rootYMid: 1.42f, rootScaleEnd: Vector3.one,
            lThighSwing: -28f, rThighSwing: 16f, lArmSwing: -40f, rArmSwing: -40f, armsOut: 15f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        AnimationClip fallClip = CreateCrashClip("Assets/Animations/Crash_Fall.anim", true, temp, 0.4f,
            rootY0: 1.28f, rootYMid: 1.32f, rootScaleEnd: Vector3.one,
            lThighSwing: -18f, rThighSwing: -18f, lArmSwing: -55f, rArmSwing: -55f, armsOut: 32f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        AnimationClip spinClip = CreateCrashClip("Assets/Animations/Crash_Spin.anim", true, temp, 0.25f,
            rootY0: 1.28f, rootYMid: 1.32f, rootScaleEnd: Vector3.one,
            lThighSwing: -10f, rThighSwing: 10f, lArmSwing: 0f, rArmSwing: 0f, armsOut: 55f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        AnimationClip deathClip = CreateCrashClip("Assets/Animations/Crash_Death.anim", false, temp, 0.4f,
            rootY0: 1.25f, rootYMid: 0.35f, rootScaleEnd: new Vector3(1.25f, 0.3f, 1.25f),
            lThighSwing: 20f, rThighSwing: 20f, lArmSwing: 40f, rArmSwing: 40f, armsOut: 20f,
            lThighPath, rThighPath, lArmPath, rArmPath);

        if (temp != null) Object.DestroyImmediate(temp);

        string controllerPath = "Assets/Animations/CrashAnimator.controller";
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        ctrl.AddParameter("isRunning", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isGrounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("verticalVelocity", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("isSpinning", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("isDead", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Running");
        runState.motion = runClip;

        AnimatorState jumpState = sm.AddState("Jumping");
        jumpState.motion = jumpClip;

        AnimatorState fallState = sm.AddState("Falling");
        fallState.motion = fallClip;

        AnimatorState spinState = sm.AddState("Spinning");
        spinState.motion = spinClip;

        AnimatorState deathState = sm.AddState("Death");
        deathState.motion = deathClip;

        var idleToRun = AddTransition(idleState, runState, 0.08f);
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var runToIdle = AddTransition(runState, idleState, 0.1f);
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        AddAirTransitions(idleState, jumpState, fallState);
        AddAirTransitions(runState, jumpState, fallState);

        var jumpToFall = AddTransition(jumpState, fallState, 0.08f);
        jumpToFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");

        var jumpToIdle = AddTransition(jumpState, idleState, 0.08f);
        jumpToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        var fallToIdle = AddTransition(fallState, idleState, 0.08f);
        fallToIdle.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        fallToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isRunning");

        var fallToRun = AddTransition(fallState, runState, 0.08f);
        fallToRun.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");
        fallToRun.AddCondition(AnimatorConditionMode.If, 0f, "isRunning");

        var anyToSpin = sm.AddAnyStateTransition(spinState);
        anyToSpin.hasExitTime = false;
        anyToSpin.duration = 0.04f;
        anyToSpin.canTransitionToSelf = false;
        anyToSpin.AddCondition(AnimatorConditionMode.If, 0f, "isSpinning");
        anyToSpin.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");

        var spinToIdle = AddTransition(spinState, idleState, 0.06f);
        spinToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isSpinning");

        var anyToDeath = sm.AddAnyStateTransition(deathState);
        anyToDeath.hasExitTime = false;
        anyToDeath.duration = 0.05f;
        anyToDeath.canTransitionToSelf = false;
        anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "isDead");

        var deathToIdle = AddTransition(deathState, idleState, 0.05f);
        deathToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void AddAirTransitions(AnimatorState from, AnimatorState jumpState, AnimatorState fallState)
    {
        var toJump = AddTransition(from, jumpState, 0.06f);
        toJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toJump.AddCondition(AnimatorConditionMode.Greater, -0.1f, "verticalVelocity");

        var toFall = AddTransition(from, fallState, 0.08f);
        toFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
        toFall.AddCondition(AnimatorConditionMode.Less, -0.1f, "verticalVelocity");
    }

    private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = duration;
        return t;
    }

    private static AnimationClip CreateCrashClip(
        string assetPath, bool loop, GameObject fbxInst, float duration,
        float rootY0, float rootYMid, Vector3 rootScaleEnd,
        float lThighSwing, float rThighSwing, float lArmSwing, float rArmSwing, float armsOut,
        string lThighPath, string rThighPath, string lArmPath, string rArmPath)
    {
        AnimationClip clip = new AnimationClip { frameRate = 30f };
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        float mid = duration * 0.5f;
        float end = duration;

        clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0f, end, 0f));
        clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0f, end, -0.11f));

        AnimationCurve yCurve = loop
            ? new AnimationCurve(new Keyframe(0f, rootY0), new Keyframe(mid, rootYMid), new Keyframe(end, rootY0))
            : new AnimationCurve(new Keyframe(0f, rootY0), new Keyframe(end, rootYMid));
        clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalPosition.y", yCurve);

        if (rootScaleEnd != Vector3.one)
        {
            clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalScale.x", AnimationCurve.Linear(0f, 1f, end, rootScaleEnd.x));
            clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalScale.y", AnimationCurve.Linear(0f, 1f, end, rootScaleEnd.y));
            clip.SetCurve("Bone_Root", typeof(Transform), "m_LocalScale.z", AnimationCurve.Linear(0f, 1f, end, rootScaleEnd.z));
        }

        if (fbxInst != null)
        {
            AddBoneRotationCurve(clip, fbxInst.transform, lThighPath, new Vector3(lThighSwing, 0f, 0f), loop, duration);
            AddBoneRotationCurve(clip, fbxInst.transform, rThighPath, new Vector3(rThighSwing, 0f, 0f), loop, duration);
            AddBoneRotationCurve(clip, fbxInst.transform, lArmPath, new Vector3(lArmSwing, 0f, -armsOut), loop, duration);
            AddBoneRotationCurve(clip, fbxInst.transform, rArmPath, new Vector3(rArmSwing, 0f, armsOut), loop, duration);
        }

        AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(clip, assetPath);
        return clip;
    }

    private static void AddBoneRotationCurve(AnimationClip clip, Transform root, string bonePath, Vector3 offsetEuler, bool pingPong, float duration)
    {
        Transform bone = root.Find(bonePath);
        if (bone == null) return;

        Quaternion rest = bone.localRotation;
        Quaternion peak = rest * Quaternion.Euler(offsetEuler);
        Quaternion opposite = rest * Quaternion.Euler(-offsetEuler);

        if (pingPong && offsetEuler.sqrMagnitude > 0.01f)
            SetQuatKeyframes(clip, bonePath, duration, rest, peak, opposite);
        else
            SetQuatHold(clip, bonePath, duration, rest, peak);
    }

    private static void SetQuatKeyframes(AnimationClip clip, string path, float dur, Quaternion q0, Quaternion q1, Quaternion q2)
    {
        float q25 = dur * 0.25f;
        float q50 = dur * 0.5f;
        float q75 = dur * 0.75f;
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.x", new AnimationCurve(new Keyframe(0f, q0.x), new Keyframe(q25, q1.x), new Keyframe(q50, q0.x), new Keyframe(q75, q2.x), new Keyframe(dur, q0.x)));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.y", new AnimationCurve(new Keyframe(0f, q0.y), new Keyframe(q25, q1.y), new Keyframe(q50, q0.y), new Keyframe(q75, q2.y), new Keyframe(dur, q0.y)));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.z", new AnimationCurve(new Keyframe(0f, q0.z), new Keyframe(q25, q1.z), new Keyframe(q50, q0.z), new Keyframe(q75, q2.z), new Keyframe(dur, q0.z)));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.w", new AnimationCurve(new Keyframe(0f, q0.w), new Keyframe(q25, q1.w), new Keyframe(q50, q0.w), new Keyframe(q75, q2.w), new Keyframe(dur, q0.w)));
    }

    private static void SetQuatHold(AnimationClip clip, string path, float dur, Quaternion start, Quaternion target)
    {
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.x", AnimationCurve.Linear(0f, start.x, dur, target.x));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.y", AnimationCurve.Linear(0f, start.y, dur, target.y));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.z", AnimationCurve.Linear(0f, start.z, dur, target.z));
        clip.SetCurve(path, typeof(Transform), "m_LocalRotation.w", AnimationCurve.Linear(0f, start.w, dur, target.w));
    }

    private static AnimatorController BuildCrabAnimatorController()
    {
        // Animate the 1x-scaled "Visual" child rather than SK_CE3631_Crab.ao (which is 100x scaled in FBX).
        string targetPath = "Visual";

        AnimationClip crabIdle = new AnimationClip { frameRate = 30f };
        AnimationClipSettings idleSettings = AnimationUtility.GetAnimationClipSettings(crabIdle);
        idleSettings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(crabIdle, idleSettings);
        crabIdle.SetCurve(targetPath, typeof(Transform), "m_LocalPosition.y",
            new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 0.03f), new Keyframe(1f, 0f)));
        AssetDatabase.DeleteAsset("Assets/Animations/Crab_Idle.anim");
        AssetDatabase.CreateAsset(crabIdle, "Assets/Animations/Crab_Idle.anim");

        AnimationClip crabWalk = new AnimationClip { frameRate = 30f };
        AnimationClipSettings walkSettings = AnimationUtility.GetAnimationClipSettings(crabWalk);
        walkSettings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(crabWalk, walkSettings);
        crabWalk.SetCurve(targetPath, typeof(Transform), "m_LocalPosition.y",
            new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0.07f), new Keyframe(0.3f, 0f)));
        Quaternion qLeft = Quaternion.Euler(0f, 180f, 5f);
        Quaternion qRight = Quaternion.Euler(0f, 180f, -5f);
        Quaternion qMid = Quaternion.Euler(0f, 180f, 0f);
        SetQuatKeyframes(crabWalk, targetPath, 0.3f, qMid, qLeft, qRight);
        AssetDatabase.DeleteAsset("Assets/Animations/Crab_Walk.anim");
        AssetDatabase.CreateAsset(crabWalk, "Assets/Animations/Crab_Walk.anim");

        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath("Assets/Animations/CrabAnimator.controller");
        ctrl.AddParameter("isMoving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idle = sm.AddState("CrabIdle");
        idle.motion = crabIdle;
        sm.defaultState = idle;

        AnimatorState walk = sm.AddState("CrabWalk");
        walk.motion = crabWalk;

        var toWalk = AddTransition(idle, walk, 0.08f);
        toWalk.AddCondition(AnimatorConditionMode.If, 0f, "isMoving");
        var toIdle = AddTransition(walk, idle, 0.08f);
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isMoving");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    // ==================== PREFABS ====================

    private static GameObject BuildPlayerPrefab(PhysicsMaterial noFrictionMat, Material capsuleMat, AnimatorController crashController)
    {
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        player.tag = "Player";
        MeshRenderer mr = player.GetComponent<MeshRenderer>();
        mr.sharedMaterial = capsuleMat;
        mr.enabled = false;

        CapsuleCollider cap = player.GetComponent<CapsuleCollider>();
        cap.height = 2f;
        cap.radius = 0.5f;
        cap.material = noFrictionMat;

        Rigidbody rb = player.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crash/CrashSkylanders.FBX");
        Transform crashModelTf = null;
        if (fbx != null)
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Crash Model";
            model.transform.SetParent(player.transform, false);
            model.transform.localPosition = new Vector3(0f, -1f, 0f);
            model.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            Animator anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = crashController;
            anim.applyRootMotion = false;
            crashModelTf = model.transform;
        }

        // Orbiting 3D Aku Aku follower mask (from uploaded Aku_Aku.zip)
        Transform akuTf = null;
        GameObject akuAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/AkuAku/AkuAku.dae");
        if (akuAsset != null)
        {
            GameObject aku = (GameObject)PrefabUtility.InstantiatePrefab(akuAsset);
            aku.name = "AkuAkuFollower";
            aku.transform.SetParent(player.transform, false);
            aku.transform.localPosition = new Vector3(-0.78f, 0.55f, -0.35f);
            aku.transform.localEulerAngles = new Vector3(-90f, 180f, 0f);
            aku.transform.localScale = Vector3.one * 1.75f;
            aku.SetActive(false);
            akuTf = aku.transform;
        }

        GameObject gc = new GameObject("GroundCheck");
        gc.transform.SetParent(player.transform, false);
        gc.transform.localPosition = new Vector3(0f, -1f, 0f);

        RunnerPlayerController ctrl = player.AddComponent<RunnerPlayerController>();
        SerializedObject so = new SerializedObject(ctrl);
        so.FindProperty("moveSpeed").floatValue = 8f;
        so.FindProperty("jumpForce").floatValue = 9.5f;
        so.FindProperty("bounceForce").floatValue = 9.0f;
        so.FindProperty("riseGravityMultiplier").floatValue = 1.45f;
        so.FindProperty("fallGravityMultiplier").floatValue = 2.0f;
        so.FindProperty("coyoteTime").floatValue = 0.1f;
        so.FindProperty("jumpCutMultiplier").floatValue = 0.6f;
        so.FindProperty("crashModel").objectReferenceValue = crashModelTf;
        so.FindProperty("akuAkuVisual").objectReferenceValue = akuTf;
        so.FindProperty("groundCheck").objectReferenceValue = gc.transform;
        so.FindProperty("ground").intValue = 1 << GroundLayer;
        so.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab("Assets/Prefabs/Player.prefab", player);
    }

    private static GameObject BuildWumpaPrefab()
    {
        GameObject root = new GameObject("WumpaFruit");
        root.tag = "Wumpa";
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.radius = 0.55f;
        col.isTrigger = true;
        root.AddComponent<RunnerCoin>();

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Wumpa/WumpaFruitGameplay.FBX");
        if (fbx != null)
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * 0.65f;
        }
        return SavePrefab("Assets/Prefabs/WumpaFruit.prefab", root);
    }

    private static GameObject BuildCrabPrefab(AnimatorController crabController)
    {
        GameObject root = new GameObject("CrabEnemy");
        root.tag = "Enemy Body";
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(1.9f, 0.9f, 1.1f);
        col.center = new Vector3(0f, 0.45f, 0f);
        col.isTrigger = true;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Place Animator on VisualPivot (scale 1) so Crab_Walk animates Visual reliably without 100x FBX scale distortion.
        GameObject pivot = new GameObject("VisualPivot");
        pivot.transform.SetParent(root.transform, false);
        Animator anim = pivot.AddComponent<Animator>();
        anim.runtimeAnimatorController = crabController;
        anim.applyRootMotion = false;

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Crab/Crab.fbx");
        if (fbx != null)
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            visual.name = "Visual";
            visual.transform.SetParent(pivot.transform, false);
            visual.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            visual.transform.localScale = Vector3.one * 1.4f;
        }

        RunnerCrabPatrol patrol = root.AddComponent<RunnerCrabPatrol>();
        SerializedObject so = new SerializedObject(patrol);
        so.FindProperty("visual").objectReferenceValue = pivot.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab("Assets/Prefabs/CrabEnemy.prefab", root);
    }

    private static GameObject BuildFinishPadPrefab(Material finishMat, Material clearGemMat)
    {
        GameObject root = new GameObject("FinishPad");
        root.tag = "Finish";
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(3.4f, 3.2f, 3.4f);
        col.center = new Vector3(0f, 1.6f, 0f);
        col.isTrigger = true;

        GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pad.name = "WarpPad";
        pad.transform.SetParent(root.transform, false);
        pad.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        pad.transform.localScale = new Vector3(3.2f, 0.15f, 3.2f);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
        pad.GetComponent<Renderer>().sharedMaterial = finishMat;

        // Place the real 3D Clear Gem hovering above the Finish Warp Pad (from Gems.zip)
        GameObject gemAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Gems/Clear Gem.obj");
        if (gemAsset != null)
        {
            GameObject gem = (GameObject)PrefabUtility.InstantiatePrefab(gemAsset);
            gem.name = "ClearGemVisual";
            gem.transform.SetParent(root.transform, false);
            gem.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            gem.transform.localScale = Vector3.one * 0.25f;
            foreach (Renderer r in gem.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = clearGemMat;
        }

        GameObject labelGo = new GameObject("FinishLabel");
        labelGo.transform.SetParent(root.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        TextMesh tm = labelGo.AddComponent<TextMesh>();
        tm.text = "GOAL";
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontSize = 48;
        tm.characterSize = 0.14f;
        tm.fontStyle = FontStyle.Bold;
        tm.color = Color.cyan;

        return SavePrefab("Assets/Prefabs/FinishPad.prefab", root);
    }

    private static GameObject BuildPalmTreePrefab(Material barkMat, Material grassMat, Material sandMat)
    {
        GameObject root = new GameObject("PalmTree");
        GameObject islet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        islet.name = "SandIslet";
        islet.transform.SetParent(root.transform, false);
        islet.transform.localPosition = new Vector3(0f, -1.2f, 0f);
        islet.transform.localScale = new Vector3(2.8f, 1.2f, 2.8f);
        Object.DestroyImmediate(islet.GetComponent<Collider>());
        islet.GetComponent<Renderer>().sharedMaterial = sandMat;

        GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.transform.SetParent(root.transform, false);
        trunk.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        trunk.transform.localScale = new Vector3(0.45f, 2.4f, 0.45f);
        Object.DestroyImmediate(trunk.GetComponent<Collider>());
        trunk.GetComponent<Renderer>().sharedMaterial = barkMat;

        for (int i = 0; i < 6; i++)
        {
            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.transform.SetParent(root.transform, false);
            float angle = i * 60f;
            Quaternion rot = Quaternion.Euler(22f, angle, 0f);
            leaf.transform.localRotation = rot;
            leaf.transform.localPosition = new Vector3(0f, 4.2f, 0f) + rot * new Vector3(0f, 0f, 1.05f);
            leaf.transform.localScale = new Vector3(0.7f, 0.12f, 2.1f);
            Object.DestroyImmediate(leaf.GetComponent<Collider>());
            leaf.GetComponent<Renderer>().sharedMaterial = grassMat;
        }
        return SavePrefab("Assets/Prefabs/PalmTree.prefab", root);
    }

    private static GameObject BuildCratePrefab(string name, CrateType type, string modelAssetPath)
    {
        GameObject root = new GameObject(name);
        root.tag = "Crate";
        root.layer = GroundLayer;
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(CrateSize, CrateSize, CrateSize);

        Renderer visualRenderer = null;
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelAssetPath);
        if (modelAsset != null)
        {
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            float s = CrateSize / 5f;
            model.transform.localScale = new Vector3(s, s, s);
            model.transform.localPosition = new Vector3(0f, -2.46f * s, 0.05f * s);
            visualRenderer = model.GetComponentInChildren<Renderer>(true);
        }

        CrashCrate crate = root.AddComponent<CrashCrate>();
        SerializedObject so = new SerializedObject(crate);
        so.FindProperty("crateType").enumValueIndex = (int)type;
        so.FindProperty("explosionRadius").floatValue = 1.45f;
        if (type == CrateType.TNT && visualRenderer != null)
        {
            so.FindProperty("tntLabelRenderer").objectReferenceValue = visualRenderer;
            SerializedProperty arr = so.FindProperty("tntCountdownTextures");
            arr.arraySize = 3;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/tnt_countdown_1.png");
            arr.GetArrayElementAtIndex(1).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/tnt_countdown_2.png");
            arr.GetArrayElementAtIndex(2).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/tnt_countdown_3.png");
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab($"Assets/Prefabs/{name}.prefab", root);
    }

    private static GameObject SavePrefab(string path, GameObject instance)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
        Object.DestroyImmediate(instance);
        return saved;
    }

    // ==================== MAIN MENU SCENE (LAB 5 + 3D LOGO) ====================

    private static void BuildMainMenuScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 0.2f, -6.5f);
        camGo.transform.LookAt(new Vector3(0f, 0.2f, 0f));
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.16f, 0.30f);
        camGo.AddComponent<AudioListener>();

        GameObject sunGo = new GameObject("MenuLight");
        Light sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sunGo.transform.rotation = Quaternion.Euler(25f, -20f, 0f);

        // 3D Crash Bandicoot Logo (from uploaded Logo.zip) centered cleanly above Press Start
        Transform logoTf = null;
        GameObject logoAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Logo/Logo.obj");
        if (logoAsset != null)
        {
            GameObject logoPivot = new GameObject("CrashLogo3D");
            logoPivot.transform.position = new Vector3(0f, 0.8f, 0f);
            logoPivot.transform.eulerAngles = new Vector3(0f, 180f, 0f);
            GameObject logo = (GameObject)PrefabUtility.InstantiatePrefab(logoAsset);
            logo.transform.SetParent(logoPivot.transform, false);
            logo.transform.localScale = Vector3.one * 0.062f;
            logo.transform.localPosition = new Vector3(0f, -1.45f, 0f);
            logoTf = logoPivot.transform;
        }

        EnsureEventSystem();

        Canvas canvas = CreateCanvas("MenuCanvas");
        GameObject mgrGo = new GameObject("MainMenuController");
        MainMenuController menu = mgrGo.AddComponent<MainMenuController>();

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // 1. Title Screen (transparent background so 3D Crash Logo shines above Press Start!)
        GameObject titlePanel = CreatePanel(canvas.transform, "TitlePanel", new Color(0f, 0f, 0f, 0f));
        Button startBtn = CreateButton(titlePanel.transform, "PressStartButton", "PRESS START", font, new Color(0.92f, 0.42f, 0.08f),
            new Vector2(0f, -185f), new Vector2(320f, 68f));
        UnityEventTools.AddPersistentListener(startBtn.onClick, menu.ShowMainMenu);

        // 2. Main Menu
        GameObject mainPanel = CreatePanel(canvas.transform, "MainMenuPanel", new Color(0.05f, 0.14f, 0.26f, 0.94f));
        CreateText(mainPanel.transform, "MainTitle", "MAIN MENU", font, 44, new Color(1f, 0.72f, 0.15f),
            new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(600f, 70f), TextAnchor.MiddleCenter);
        Button newGameBtn = CreateButton(mainPanel.transform, "NewGameButton", "NEW GAME", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 75f), new Vector2(300f, 56f));
        Button loadGameBtn = CreateButton(mainPanel.transform, "LoadGameButton", "LOAD GAME", font, new Color(0.16f, 0.46f, 0.72f), new Vector2(0f, 5f), new Vector2(300f, 56f));
        Button selectBtn = CreateButton(mainPanel.transform, "LevelSelectButton", "LEVEL SELECT", font, new Color(0.82f, 0.50f, 0.12f), new Vector2(0f, -65f), new Vector2(300f, 56f));
        Button quitBtn = CreateButton(mainPanel.transform, "QuitButton", "QUIT", font, new Color(0.55f, 0.18f, 0.18f), new Vector2(0f, -135f), new Vector2(300f, 56f));
        UnityEventTools.AddPersistentListener(newGameBtn.onClick, menu.NewGame);
        UnityEventTools.AddPersistentListener(loadGameBtn.onClick, menu.LoadGame);
        UnityEventTools.AddPersistentListener(selectBtn.onClick, menu.ShowLevelSelect);
        UnityEventTools.AddPersistentListener(quitBtn.onClick, menu.QuitGame);

        // 3. Level Select
        GameObject selectPanel = CreatePanel(canvas.transform, "LevelSelectPanel", new Color(0.05f, 0.14f, 0.26f, 0.94f));
        CreateText(selectPanel.transform, "SelectTitle", "SELECT LEVEL", font, 42, new Color(1f, 0.72f, 0.15f),
            new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(600f, 70f), TextAnchor.MiddleCenter);
        Button lvl1Btn = CreateButton(selectPanel.transform, "Level1Button", "1. N. Sanity Beach", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 65f), new Vector2(420f, 78f));
        Button lvl2Btn = CreateButton(selectPanel.transform, "Level2Button", "2. Arctic Antics", font, new Color(0.18f, 0.48f, 0.68f), new Vector2(0f, -35f), new Vector2(420f, 78f));
        Button backBtn = CreateButton(selectPanel.transform, "BackButton", "BACK TO MENU", font, new Color(0.4f, 0.4f, 0.45f), new Vector2(0f, -140f), new Vector2(280f, 52f));
        UnityEventTools.AddPersistentListener(lvl1Btn.onClick, menu.StartLevel1);
        UnityEventTools.AddPersistentListener(lvl2Btn.onClick, menu.StartLevel2);
        UnityEventTools.AddPersistentListener(backBtn.onClick, menu.ShowMainMenu);

        Text saveSummary = CreateText(canvas.transform, "SaveSummaryText", "", font, 22, new Color(1f, 0.92f, 0.55f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(700f, 44f), TextAnchor.MiddleCenter);

        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("titlePanel").objectReferenceValue = titlePanel;
        so.FindProperty("mainMenuPanel").objectReferenceValue = mainPanel;
        so.FindProperty("levelSelectPanel").objectReferenceValue = selectPanel;
        so.FindProperty("titleLogo3D").objectReferenceValue = logoTf;
        so.FindProperty("loadGameButton").objectReferenceValue = loadGameBtn;
        so.FindProperty("level1Button").objectReferenceValue = lvl1Btn;
        so.FindProperty("level2Button").objectReferenceValue = lvl2Btn;
        so.FindProperty("level1StatusText").objectReferenceValue = lvl1Btn.GetComponentInChildren<Text>();
        so.FindProperty("level2StatusText").objectReferenceValue = lvl2Btn.GetComponentInChildren<Text>();
        so.FindProperty("saveSummaryText").objectReferenceValue = saveSummary;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
    }

    // ==================== LEVEL 1: N. SANITY BEACH ====================

    private static void BuildLevel1Scene(
        PhysicsMaterial noFriction, Material floorMat, Material waterMat,
        GameObject playerPrefab, GameObject wumpaPrefab, GameObject crabPrefab, GameObject finishPrefab, GameObject palmPrefab,
        GameObject crateBasic, GameObject crateWumpa, GameObject crateLife, GameObject crateAku,
        GameObject crateCheck, GameObject crateTnt, GameObject crateNitro)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupLightingAndAtmosphere(new Color(1f, 0.96f, 0.88f), 1.15f);

        GameObject levelRoot = new GameObject("LevelGeometry");
        GameObject hazardsRoot = new GameObject("HazardsAndPits");
        GameObject cratesRoot = new GameObject("Crates");
        GameObject fruitRoot = new GameObject("WumpaFruits");
        GameObject enemiesRoot = new GameObject("Enemies");
        GameObject promptsRoot = new GameObject("Prompts");
        GameObject sceneryRoot = new GameObject("Scenery");

        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "OceanWater (visual)";
        water.transform.SetParent(sceneryRoot.transform, false);
        water.transform.position = new Vector3(0f, -2.2f, 90f);
        water.transform.localScale = new Vector3(25f, 1f, 25f);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.GetComponent<Renderer>().sharedMaterial = waterMat;

        CreatePitTrigger(hazardsRoot.transform, new Vector3(0f, -2.6f, 90f), new Vector3(60f, 1f, 240f));

        // Platforms (top surfaces: y=0 for 1..4, y=0.6 for 5..7)
        CreatePlatform(levelRoot.transform, "BeachStart", new Vector3(0f, -0.5f, 14f), new Vector3(10f, 1f, 36f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island1", new Vector3(0f, -0.5f, 40.6f), new Vector3(8f, 1f, 10.8f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island2", new Vector3(0f, -0.5f, 59.25f), new Vector3(8f, 1f, 17.5f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island3_TNT_Checkpoint", new Vector3(0f, -0.5f, 87.75f), new Vector3(9f, 1f, 32.5f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island4_Elevated", new Vector3(0f, 0.1f, 122.1f), new Vector3(9f, 1f, 23.8f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island5_Gauntlet", new Vector3(0f, 0.1f, 151.25f), new Vector3(10f, 1f, 25.5f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "Island6_Finish", new Vector3(0f, 0.1f, 175f), new Vector3(9f, 1f, 14f), floorMat, noFriction);

        for (float z = 0f; z <= 175f; z += 18f)
        {
            Spawn(palmPrefab, sceneryRoot.transform, new Vector3(-7.5f, -0.3f, z), Vector3.zero);
            Spawn(palmPrefab, sceneryRoot.transform, new Vector3(7.5f, -0.3f, z + 8f), Vector3.zero);
        }

        GameObject player = Spawn(playerPrefab, null, new Vector3(0f, 1f, 0f), Vector3.zero);
        Camera mainCam = CreateFollowCamera(player.transform, new Vector3(0f, 4.2f, -7.2f), new Color(0.32f, 0.72f, 0.96f));

        float c0 = CrateSize * 0.5f;       // crate center on y=0 surface
        float c6 = 0.6f + CrateSize * 0.5f; // crate center on y=0.6 surface

        // 1. Start: 3 Basic crates + line of 9 Wumpa (stops cleanly BEFORE Crab 1!)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 2.5f), new Vector3(8f, 3f, 2f),
            "WASD/Arrows: Move  |  Hold Space: Higher Jump (No double jump!)  |  X: Spin", 5f);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-2f, c0, 7f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(0f, c0, 7f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(2f, c0, 7f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 9.5f), new Vector3(0f, 0f, 1.3f), 9);

        // 2. First Crab patrolling cleanly across x=[-2.2..2.2] at z=25 + 2 Wumpa crates (+10)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 19f), new Vector3(8f, 3f, 2f),
            "Crab ahead! Press X to Spin into it or jump onto its top!", 4f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0f, 25f), new Vector3(4.4f, 0f, 0f), 2.4f);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-3f, c0, 29f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(3f, c0, 29f), Vector3.zero);

        // 3. Short Gap + Island 1
        SpawnWumpaArc(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.5f, 32.5f), new Vector3(0f, 0f, 1.1f), 4, 1.4f);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-1.5f, c0, 40f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(0f, c0, 40f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(1.5f, c0, 40f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 42f), new Vector3(0f, 0f, 1.3f), 4);
        SpawnWumpaArc(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.6f, 46.5f), new Vector3(0f, 0f, 1.15f), 4, 1.5f);

        // 4. Aku Aku & Wumpa Crates (Island 2)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 52.5f), new Vector3(8f, 3f, 2f),
            "Aku Aku Mask protects from hits (NOT from pits!)", 4f);
        Spawn(crateAku, cratesRoot.transform, new Vector3(0f, c0, 56f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-2.2f, c0, 60f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(2.2f, c0, 60f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 62f), new Vector3(0f, 0f, 1.2f), 6);

        // 5. TNT Crate + adjacent crates (Island 3)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 73.5f), new Vector3(8f, 3f, 2f),
            "TNT! Spin or stomp to light fuse, then step OUTSIDE the red circle!", 4.5f);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-1.2f, c0, 79f), Vector3.zero);
        Spawn(crateTnt, cratesRoot.transform, new Vector3(0f, c0, 79f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(1.2f, c0, 79f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 82f), new Vector3(0f, 0f, 1.3f), 6);

        // 6. Checkpoint Crate (Island 3)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 90.5f), new Vector3(8f, 3f, 2f),
            "Checkpoint Crate (C): Smash to save your respawn position!", 4f);
        Spawn(crateCheck, cratesRoot.transform, new Vector3(0f, c0, 94.5f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-2.4f, c0, 97f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(2.4f, c0, 97f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 99f), new Vector3(0f, 0f, 1.3f), 4);

        // 7. Wider Gap (6.2m) + Two Crabs on Elevated Platform (y=0.6)
        SpawnWumpaArc(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.7f, 105f), new Vector3(0f, 0f, 1.25f), 5, 1.7f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0.6f, 117f), new Vector3(4.6f, 0f, 0f), 2.7f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0.6f, 126f), new Vector3(4.6f, 0f, 0f), 3.0f);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-2.6f, c6, 121.5f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(2.6f, c6, 121.5f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.5f, 129f), new Vector3(0f, 0f, 1.2f), 5);

        // 8. Life Crate + Aku Aku + TNT + optional side Nitro (115+ total Wumpa reachable!)
        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1.6f, 140.5f), new Vector3(8f, 3f, 2f),
            "Green NITRO explodes on any touch! Route around it (not needed for Gem).", 4.5f);
        Spawn(crateLife, cratesRoot.transform, new Vector3(-2.5f, c6, 144f), Vector3.zero);
        Spawn(crateAku, cratesRoot.transform, new Vector3(2.5f, c6, 144f), Vector3.zero);
        Spawn(crateNitro, cratesRoot.transform, new Vector3(3.4f, c6, 151f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-2.2f, c6, 151f), Vector3.zero);
        Spawn(crateTnt, cratesRoot.transform, new Vector3(0f, c6, 156f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-1.2f, c6, 156f), Vector3.zero);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.5f, 146f), new Vector3(0f, 0f, 1.1f), 10);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.5f, 160f), new Vector3(0f, 0f, 1.2f), 4);
        SpawnWumpaArc(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.8f, 164.5f), new Vector3(0f, 0f, 1.2f), 4, 1.3f);

        // 9. Finish Beach
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-1.8f, c6, 170f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(1.8f, c6, 170f), Vector3.zero);
        Spawn(finishPrefab, null, new Vector3(0f, 0.6f, 176f), Vector3.zero);

        CreateLevelGameManagerAndCanvas(1, "N. Sanity Beach", "Level2", -4f, player, mainCam.GetComponent<RunnerCameraFollow>());

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Level1.unity");
    }

    // ==================== LEVEL 2: ARCTIC ANTICS (NO LOGS!) ====================

    private static void BuildLevel2Scene(
        PhysicsMaterial noFriction, Material floorMat, Material arcticWaterMat,
        GameObject playerPrefab, GameObject wumpaPrefab, GameObject crabPrefab, GameObject finishPrefab,
        GameObject crateBasic, GameObject crateWumpa, GameObject crateLife, GameObject crateAku,
        GameObject crateCheck, GameObject crateTnt, GameObject crateNitro)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupLightingAndAtmosphere(new Color(0.86f, 0.94f, 1.0f), 1.15f);

        GameObject levelRoot = new GameObject("LevelGeometry");
        GameObject hazardsRoot = new GameObject("HazardsAndPits");
        GameObject cratesRoot = new GameObject("Crates");
        GameObject fruitRoot = new GameObject("WumpaFruits");
        GameObject enemiesRoot = new GameObject("Enemies");
        GameObject promptsRoot = new GameObject("Prompts");
        GameObject sceneryRoot = new GameObject("Scenery");

        // Icy water surface beneath arctic platforms
        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "ArcticOcean (visual)";
        water.transform.SetParent(sceneryRoot.transform, false);
        water.transform.position = new Vector3(0f, -2.5f, 60f);
        water.transform.localScale = new Vector3(26f, 1f, 26f);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.GetComponent<Renderer>().sharedMaterial = arcticWaterMat;

        // Place uploaded Arctic Antics environment mesh flanking BOTH sides well outside the playable [-12, +12] corridor
        GameObject arcticAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/ArcticAntics/arctic.obj");
        if (arcticAsset != null)
        {
            PlaceBackdropCopy(arcticAsset, sceneryRoot.transform, "ArcticAntics_BackdropLeft", new Vector3(-96f, -5f, 65f), new Vector3(0f, 15f, 0f), 0.9f);
            PlaceBackdropCopy(arcticAsset, sceneryRoot.transform, "ArcticAntics_BackdropRight", new Vector3(106f, -5f, 65f), new Vector3(0f, 195f, 0f), 0.9f);
        }

        CreatePitTrigger(hazardsRoot.transform, new Vector3(0f, -2.9f, 60f), new Vector3(60f, 1f, 200f));

        // Clean icy platforms (no rolling logs!)
        CreatePlatform(levelRoot.transform, "ArcticStart", new Vector3(0f, -0.5f, 14f), new Vector3(8.5f, 1f, 36f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "ArcticBridge", new Vector3(0f, -0.5f, 47f), new Vector3(7.5f, 1f, 21f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "ArcticGlacier", new Vector3(0f, 0f, 78f), new Vector3(8.5f, 1f, 32f), floorMat, noFriction);
        CreatePlatform(levelRoot.transform, "ArcticFinish", new Vector3(0f, 0f, 106f), new Vector3(8.5f, 1f, 14f), floorMat, noFriction);

        GameObject player = Spawn(playerPrefab, null, new Vector3(0f, 1f, 0f), Vector3.zero);
        Camera mainCam = CreateFollowCamera(player.transform, new Vector3(0f, 4.2f, -7.2f), new Color(0.55f, 0.78f, 0.96f));

        float c0 = CrateSize * 0.5f;
        float c5 = 0.5f + CrateSize * 0.5f;

        CreatePrompt(promptsRoot.transform, new Vector3(0f, 1f, 3.5f), new Vector3(7.5f, 3f, 2f),
            "Arctic Antics: Watch icy gaps, Nitro crates, and patrolling Crabs!", 4.5f);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(-2f, c0, 7f), Vector3.zero);
        Spawn(crateAku, cratesRoot.transform, new Vector3(2f, c0, 7f), Vector3.zero);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0f, 16f), new Vector3(4.2f, 0f, 0f), 2.8f);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 0.9f, 21f), new Vector3(0f, 0f, 1.4f), 6);

        // Bridge with Crab + Checkpoint
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0f, 42f), new Vector3(4.0f, 0f, 0f), 2.9f);
        Spawn(crateCheck, cratesRoot.transform, new Vector3(0f, c0, 52f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(-1.8f, c0, 52f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(1.8f, c0, 52f), Vector3.zero);

        // Glacier section with Nitro, TNT, Crab
        Spawn(crateNitro, cratesRoot.transform, new Vector3(-2.4f, c5, 68f), Vector3.zero);
        Spawn(crateTnt, cratesRoot.transform, new Vector3(2f, c5, 70f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(2f, c5, 71.2f), Vector3.zero);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(0f, 0.5f, 84f), new Vector3(4.6f, 0f, 0f), 3.1f);
        SpawnWumpaLine(wumpaPrefab, fruitRoot.transform, new Vector3(0f, 1.4f, 74f), new Vector3(0f, 0f, 1.4f), 6);

        // Finish
        Spawn(crateLife, cratesRoot.transform, new Vector3(0f, c5, 102f), Vector3.zero);
        Spawn(finishPrefab, null, new Vector3(0f, 0.5f, 109f), Vector3.zero);

        CreateLevelGameManagerAndCanvas(2, "Arctic Antics", "", -4f, player, mainCam.GetComponent<RunnerCameraFollow>());

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Level2.unity");
    }

    // ==================== LEVEL UI & GAME MANAGER (LAB 5) ====================

    private static void CreateLevelGameManagerAndCanvas(
        int levelIndex, string displayName, string nextLevelName, float pitDeathY,
        GameObject playerObj, RunnerCameraFollow cameraFollow)
    {
        EnsureEventSystem();

        GameObject gameGo = new GameObject("RunnerGame");
        RunnerGame game = gameGo.AddComponent<RunnerGame>();

        Canvas canvas = CreateCanvas("GameCanvas");
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject hudBg = new GameObject("HudBar");
        hudBg.transform.SetParent(canvas.transform, false);
        RectTransform hudRt = hudBg.AddComponent<RectTransform>();
        hudRt.anchorMin = new Vector2(0f, 1f);
        hudRt.anchorMax = new Vector2(1f, 1f);
        hudRt.pivot = new Vector2(0.5f, 1f);
        hudRt.anchoredPosition = Vector2.zero;
        hudRt.sizeDelta = new Vector2(0f, 64f);
        Image hudImg = hudBg.AddComponent<Image>();
        hudImg.color = new Color(0.05f, 0.08f, 0.14f, 0.72f);
        hudImg.raycastTarget = false;

        Text livesTxt = CreateText(hudBg.transform, "LivesText", "LIVES  3", font, 24, new Color(0.45f, 1f, 0.45f),
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(110f, 0f), new Vector2(180f, 44f), TextAnchor.MiddleLeft);
        Text fruitTxt = CreateText(hudBg.transform, "WumpaText", "WUMPA  0 / 100", font, 24, new Color(1f, 0.78f, 0.16f),
            new Vector2(0.32f, 0.5f), new Vector2(0.32f, 0.5f), Vector2.zero, new Vector2(240f, 44f), TextAnchor.MiddleCenter);
        Text masksTxt = CreateText(hudBg.transform, "MasksText", "MASKS  0 / 3", font, 24, new Color(0.96f, 0.88f, 0.35f),
            new Vector2(0.62f, 0.5f), new Vector2(0.62f, 0.5f), Vector2.zero, new Vector2(210f, 44f), TextAnchor.MiddleCenter);
        Text cratesTxt = CreateText(hudBg.transform, "CratesText", "CRATES  0 / 0", font, 24, Color.white,
            new Vector2(0.83f, 0.5f), new Vector2(0.83f, 0.5f), Vector2.zero, new Vector2(220f, 44f), TextAnchor.MiddleRight);

        Button pauseHudBtn = CreateButton(hudBg.transform, "PauseButton", "II", font, new Color(0.28f, 0.34f, 0.45f), Vector2.zero, new Vector2(44f, 40f));
        RectTransform pauseBtnRt = pauseHudBtn.GetComponent<RectTransform>();
        pauseBtnRt.anchorMin = new Vector2(1f, 0.5f);
        pauseBtnRt.anchorMax = new Vector2(1f, 0.5f);
        pauseBtnRt.anchoredPosition = new Vector2(-34f, 0f);
        UnityEventTools.AddPersistentListener(pauseHudBtn.onClick, game.PauseGame);

        GameObject promptPanel = new GameObject("PromptBanner");
        promptPanel.transform.SetParent(canvas.transform, false);
        RectTransform prRt = promptPanel.AddComponent<RectTransform>();
        prRt.anchorMin = new Vector2(0.5f, 0f);
        prRt.anchorMax = new Vector2(0.5f, 0f);
        prRt.pivot = new Vector2(0.5f, 0f);
        prRt.anchoredPosition = new Vector2(0f, 24f);
        prRt.sizeDelta = new Vector2(780f, 54f);
        Image prImg = promptPanel.AddComponent<Image>();
        prImg.color = new Color(0.05f, 0.08f, 0.14f, 0.85f);
        prImg.raycastTarget = false;
        Text promptTxt = CreateText(promptPanel.transform, "PromptText", "", font, 20, new Color(1f, 0.94f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(750f, 48f), TextAnchor.MiddleCenter);
        promptPanel.SetActive(false);

        GameObject pausePanel = CreatePanel(canvas.transform, "PausePanel", new Color(0.04f, 0.06f, 0.12f, 0.88f));
        CreateText(pausePanel.transform, "PauseTitle", "PAUSED", font, 44, new Color(1f, 0.72f, 0.15f),
            new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.76f), Vector2.zero, new Vector2(500f, 70f), TextAnchor.MiddleCenter);
        Button resumeBtn = CreateButton(pausePanel.transform, "ResumeButton", "RESUME", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 40f), new Vector2(280f, 56f));
        Button restartBtn = CreateButton(pausePanel.transform, "RestartButton", "RESTART LEVEL", font, new Color(0.82f, 0.5f, 0.12f), new Vector2(0f, -35f), new Vector2(280f, 56f));
        Button quitPauseBtn = CreateButton(pausePanel.transform, "QuitMenuButton", "QUIT TO MENU", font, new Color(0.55f, 0.18f, 0.18f), new Vector2(0f, -110f), new Vector2(280f, 56f));
        UnityEventTools.AddPersistentListener(resumeBtn.onClick, game.ResumeGame);
        UnityEventTools.AddPersistentListener(restartBtn.onClick, game.RestartLevel);
        UnityEventTools.AddPersistentListener(quitPauseBtn.onClick, game.QuitToMenu);
        pausePanel.SetActive(false);

        GameObject gameOverPanel = CreatePanel(canvas.transform, "GameOverPanel", new Color(0.12f, 0.02f, 0.02f, 0.9f));
        CreateText(gameOverPanel.transform, "GameOverTitle", "GAME OVER", font, 48, new Color(1f, 0.35f, 0.25f),
            new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(520f, 80f), TextAnchor.MiddleCenter);
        Button retryBtn = CreateButton(gameOverPanel.transform, "RetryButton", "RETRY (3 LIVES)", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 0f), new Vector2(300f, 60f));
        Button goMenuBtn = CreateButton(gameOverPanel.transform, "MainMenuButton", "MAIN MENU", font, new Color(0.45f, 0.45f, 0.5f), new Vector2(0f, -80f), new Vector2(300f, 56f));
        UnityEventTools.AddPersistentListener(retryBtn.onClick, game.RetryFromGameOver);
        UnityEventTools.AddPersistentListener(goMenuBtn.onClick, game.QuitToMenu);
        gameOverPanel.SetActive(false);

        GameObject completePanel = CreatePanel(canvas.transform, "LevelCompletePanel", new Color(0.04f, 0.12f, 0.22f, 0.92f));
        CreateText(completePanel.transform, "CompleteTitle", "LEVEL COMPLETE!", font, 44, new Color(0.4f, 1f, 0.65f),
            new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(650f, 70f), TextAnchor.MiddleCenter);
        Text completeDetails = CreateText(completePanel.transform, "CompleteDetails", "", font, 24, Color.white,
            new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(700f, 160f), TextAnchor.MiddleCenter);
        Button nextLvlBtn = CreateButton(completePanel.transform, "NextLevelButton", "NEXT LEVEL", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, -95f), new Vector2(300f, 56f));
        Button backSelectBtn = CreateButton(completePanel.transform, "LevelSelectButton", "LEVEL SELECT", font, new Color(0.16f, 0.46f, 0.72f), new Vector2(0f, -165f), new Vector2(300f, 56f));
        UnityEventTools.AddPersistentListener(nextLvlBtn.onClick, game.LoadNextLevel);
        UnityEventTools.AddPersistentListener(backSelectBtn.onClick, game.QuitToMenu);
        completePanel.SetActive(false);

        SerializedObject so = new SerializedObject(game);
        so.FindProperty("levelIndex").intValue = levelIndex;
        so.FindProperty("levelDisplayName").stringValue = displayName;
        so.FindProperty("mainMenuSceneName").stringValue = "MainMenu";
        so.FindProperty("nextLevelSceneName").stringValue = nextLevelName;
        so.FindProperty("pitDeathY").floatValue = pitDeathY;
        so.FindProperty("player").objectReferenceValue = playerObj.GetComponent<RunnerPlayerController>();
        so.FindProperty("cameraFollow").objectReferenceValue = cameraFollow;
        so.FindProperty("livesText").objectReferenceValue = livesTxt;
        so.FindProperty("fruitText").objectReferenceValue = fruitTxt;
        so.FindProperty("masksText").objectReferenceValue = masksTxt;
        so.FindProperty("cratesText").objectReferenceValue = cratesTxt;
        so.FindProperty("promptPanel").objectReferenceValue = promptPanel;
        so.FindProperty("promptText").objectReferenceValue = promptTxt;
        so.FindProperty("pausePanel").objectReferenceValue = pausePanel;
        so.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
        so.FindProperty("levelCompletePanel").objectReferenceValue = completePanel;
        so.FindProperty("levelCompleteDetailsText").objectReferenceValue = completeDetails;
        so.FindProperty("nextLevelButton").objectReferenceValue = nextLvlBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ==================== HELPERS ====================

    private static void PlaceBackdropCopy(GameObject asset, Transform parent, string name, Vector3 pos, Vector3 euler, float scale)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.eulerAngles = euler;
        go.transform.localScale = Vector3.one * scale;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
    }

    private static void SetupLightingAndAtmosphere(Color sunColor, float sunIntensity)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.48f, 0.50f, 0.56f);

        GameObject lightGo = new GameObject("Directional Light");
        Light sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = sunColor;
        sun.intensity = sunIntensity;
        sun.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.sun = sun;
    }

    private static Camera CreateFollowCamera(Transform playerTf, Vector3 initialPos, Color skyColor)
    {
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = initialPos;
        camGo.transform.rotation = Quaternion.Euler(17f, 0f, 0f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 56f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = skyColor;
        camGo.AddComponent<AudioListener>();
        RunnerCameraFollow follow = camGo.AddComponent<RunnerCameraFollow>();

        SerializedObject so = new SerializedObject(follow);
        so.FindProperty("target").objectReferenceValue = playerTf;
        so.FindProperty("offset").vector3Value = new Vector3(0f, 3.2f, -7.2f);
        so.FindProperty("followSpeed").floatValue = 9f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return cam;
    }

    private static void CreatePlatform(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, PhysicsMaterial physMat)
    {
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = name;
        p.layer = GroundLayer;
        p.transform.SetParent(parent, false);
        p.transform.position = pos;
        p.transform.localScale = scale;
        p.GetComponent<Renderer>().sharedMaterial = mat;
        p.GetComponent<BoxCollider>().material = physMat;
    }

    private static void CreatePitTrigger(Transform parent, Vector3 pos, Vector3 size)
    {
        GameObject pit = new GameObject("PitKillTrigger");
        pit.transform.SetParent(parent, false);
        pit.transform.position = pos;
        BoxCollider bc = pit.AddComponent<BoxCollider>();
        bc.size = size;
        bc.isTrigger = true;
        RunnerHazard haz = pit.AddComponent<RunnerHazard>();
        SerializedObject so = new SerializedObject(haz);
        so.FindProperty("hazardType").enumValueIndex = (int)RunnerHazard.HazardType.Pit;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreatePrompt(Transform parent, Vector3 pos, Vector3 size, string message, float duration)
    {
        GameObject go = new GameObject("PromptTrigger");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        BoxCollider bc = go.AddComponent<BoxCollider>();
        bc.size = size;
        bc.isTrigger = true;
        PromptTrigger pt = go.AddComponent<PromptTrigger>();
        pt.ConfigureForSetup(message, duration);
    }

    private static void SpawnCrab(GameObject crabPrefab, Transform parent, Vector3 center, Vector3 patrolOffset, float speed)
    {
        GameObject crab = Spawn(crabPrefab, parent, center, Vector3.zero);
        RunnerCrabPatrol patrol = crab.GetComponent<RunnerCrabPatrol>();
        SerializedObject so = new SerializedObject(patrol);
        so.FindProperty("fallbackPatrolOffset").vector3Value = patrolOffset;
        so.FindProperty("patrolSpeed").floatValue = speed;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SpawnWumpaLine(GameObject prefab, Transform parent, Vector3 start, Vector3 step, int count)
    {
        for (int i = 0; i < count; i++)
            Spawn(prefab, parent, start + step * i, Vector3.zero);
    }

    private static void SpawnWumpaArc(GameObject prefab, Transform parent, Vector3 start, Vector3 step, int count, float arcHeight)
    {
        for (int i = 0; i < count; i++)
        {
            float t = count <= 1 ? 0.5f : (float)i / (count - 1);
            float y = Mathf.Sin(t * Mathf.PI) * arcHeight;
            Spawn(prefab, parent, start + step * i + Vector3.up * y, Vector3.zero);
        }
    }

    private static GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, Vector3 euler)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.eulerAngles = euler;
        return go;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    private static Canvas CreateCanvas(string name)
    {
        GameObject go = new GameObject(name);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        RectTransform rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = panel.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = color.a > 0.01f;
        return panel;
    }

    private static Text CreateText(
        Transform parent, string name, string content, Font font, int fontSize, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        Text txt = go.AddComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = color;
        txt.alignment = align;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private static Button CreateButton(Transform parent, string name, string label, Font font, Color bgColor, Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = bgColor;
        Button btn = go.AddComponent<Button>();

        CreateText(go.transform, "Text", label, font, 22, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        return btn;
    }
}
#endif
