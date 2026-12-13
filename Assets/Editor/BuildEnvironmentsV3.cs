using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor-only Arctic Antics map configurator, prefab simplifier, and single-level builder.
/// Builds MainMenu.unity (Arctic Antics single-map flow) and ArcticAntics.unity
/// directly on the original arctic.obj environment with oriented walkable collision.
/// </summary>
public static class BuildEnvironmentsV3
{
    private const int GroundLayer = 6;
    private const float CrateSize = 1.1f;

    [MenuItem("Crash Runner/Arctic Antics/1. Setup Prefabs, VFX & Arctic Materials")]
    public static void Step1PrefabsAndInspectArctic()
    {
        EnsureDirectories();
        SetupVfxMaterialsAndPrefabs();
        WireCrateAndPlayerPrefabs();
        SetupGemAndPropPrefabs();
        ConfigureArcticObjAndMaterials();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BuildEnvironmentsV3] Arctic Antics prefabs/materials complete.");
    }

    [MenuItem("Crash Runner/Arctic Antics/2. Build Single-Level Project & Capture Screenshots")]
    public static void Step2BuildAllAndCaptureAfter()
    {
        Step1PrefabsAndInspectArctic();
        BuildMainMenuScene();
        BuildArcticAnticsScene();
        EnsureBuildSettings();
        AssetDatabase.SaveAssets();
        CaptureAfterScreenshots();
        Debug.Log("[BuildEnvironmentsV3] MainMenu & ArcticAntics built and screenshots captured.");
    }

    private static void EnsureBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/ArcticAntics.unity", true),
        };
    }

    private static void EnsureDirectories()
    {
        string[] dirs =
        {
            "Assets/Materials/VFX",
            "Assets/Materials/Gems",
            "Assets/Prefabs/VFX",
            "Assets/Resources/VFX",
            "Assets/Prefabs/Props",
            "Assets/Art/ArcticAntics/Materials",
            "Assets/Art/ArcticAntics/OrientedMeshes"
        };
        foreach (string dir in dirs)
        {
            if (!AssetDatabase.IsValidFolder(dir))
            {
                string parent = Path.GetDirectoryName(dir).Replace("\\", "/");
                string folderName = Path.GetFileName(dir);
                if (!string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent))
                    AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }

    // ==================== MATERIALS & PREFAB HELPERS ====================

    private static Material CreateOrUpdateMaterial(
        string path, string shaderName, Color color, Texture2D tex = null,
        float gloss = 0.25f, float metallic = 0f, Color? emission = null,
        bool transparent = false, bool cutout = false)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find(shaderName);
        if (sh == null) sh = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (sh != null && mat.shader != sh)
        {
            mat.shader = sh;
        }

        mat.color = color;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (tex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        if (transparent)
        {
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3100;
        }
        else if (cutout)
        {
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = 2450;
        }

        if (emission.HasValue && emission.Value.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject SaveAsPrefabBoth(GameObject root, string prefabPath, string resourcesPath = null)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        if (!string.IsNullOrEmpty(resourcesPath))
            PrefabUtility.SaveAsPrefabAsset(root, resourcesPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // ==================== VFX & PREFAB WIRING ====================

    private static void SetupVfxMaterialsAndPrefabs()
    {
        Material dustMat = CreateOrUpdateMaterial(
            "Assets/Materials/VFX/WoodDustVFX.mat",
            "Particles/Standard Unlit",
            new Color(0.82f, 0.66f, 0.42f, 0.78f),
            transparent: true);

        Material tntMat = CreateOrUpdateMaterial(
            "Assets/Materials/VFX/TntExplosionVFX.mat",
            "Particles/Standard Unlit",
            new Color(1.0f, 0.44f, 0.08f, 0.85f),
            emission: new Color(1.0f, 0.45f, 0.06f) * 1.6f,
            transparent: true);

        Material nitroMat = CreateOrUpdateMaterial(
            "Assets/Materials/VFX/NitroExplosionVFX.mat",
            "Particles/Standard Unlit",
            new Color(0.22f, 1.0f, 0.28f, 0.85f),
            emission: new Color(0.2f, 1.0f, 0.25f) * 1.6f,
            transparent: true);

        CreateOrUpdateMaterial(
            "Assets/Materials/VFX/DangerCircleVFX.mat",
            "Standard",
            new Color(0.95f, 0.14f, 0.08f, 0.42f),
            emission: new Color(0.8f, 0.06f, 0.02f),
            transparent: true);

        CreateOrUpdateMaterial(
            "Assets/Materials/VFX/DropShadow.mat",
            "Standard",
            new Color(0.05f, 0.05f, 0.08f, 0.72f),
            gloss: 0f);

        GameObject dustRoot = new GameObject("CrateWoodDustVFX");
        for (int i = 0; i < 9; i++)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = $"Puff_{i}";
            Object.DestroyImmediate(puff.GetComponent<Collider>());
            puff.transform.SetParent(dustRoot.transform, false);
            float ang = i * (Mathf.PI * 2f / 9f);
            puff.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.16f, (i % 3) * 0.08f, Mathf.Sin(ang) * 0.16f);
            puff.transform.localScale = Vector3.one * (0.20f + (i % 3) * 0.06f);
            Renderer r = puff.GetComponent<Renderer>();
            r.sharedMaterial = dustMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        SaveAsPrefabBoth(dustRoot, "Assets/Prefabs/VFX/CrateWoodDustVFX.prefab", "Assets/Resources/VFX/CrateWoodDustVFX.prefab");

        GameObject tntBlast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tntBlast.name = "TntExplosionVFX";
        Object.DestroyImmediate(tntBlast.GetComponent<Collider>());
        Renderer tntR = tntBlast.GetComponent<Renderer>();
        tntR.sharedMaterial = tntMat;
        tntR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObject tntCore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tntCore.name = "Core";
        Object.DestroyImmediate(tntCore.GetComponent<Collider>());
        tntCore.transform.SetParent(tntBlast.transform, false);
        tntCore.transform.localScale = Vector3.one * 0.65f;
        Material tntCoreMat = CreateOrUpdateMaterial(
            "Assets/Materials/VFX/TntExplosionCoreVFX.mat",
            "Particles/Standard Unlit",
            new Color(1.0f, 0.88f, 0.35f, 0.92f),
            emission: new Color(1.0f, 0.78f, 0.2f) * 2.0f,
            transparent: true);
        tntCore.GetComponent<Renderer>().sharedMaterial = tntCoreMat;
        tntCore.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SaveAsPrefabBoth(tntBlast, "Assets/Prefabs/VFX/TntExplosionVFX.prefab", "Assets/Resources/VFX/TntExplosionVFX.prefab");

        GameObject nitroBlast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nitroBlast.name = "NitroExplosionVFX";
        Object.DestroyImmediate(nitroBlast.GetComponent<Collider>());
        Renderer nitroR = nitroBlast.GetComponent<Renderer>();
        nitroR.sharedMaterial = nitroMat;
        nitroR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObject nitroCore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nitroCore.name = "Core";
        Object.DestroyImmediate(nitroCore.GetComponent<Collider>());
        nitroCore.transform.SetParent(nitroBlast.transform, false);
        nitroCore.transform.localScale = Vector3.one * 0.65f;
        Material nitroCoreMat = CreateOrUpdateMaterial(
            "Assets/Materials/VFX/NitroExplosionCoreVFX.mat",
            "Particles/Standard Unlit",
            new Color(0.68f, 1.0f, 0.55f, 0.92f),
            emission: new Color(0.45f, 1.0f, 0.4f) * 2.0f,
            transparent: true);
        nitroCore.GetComponent<Renderer>().sharedMaterial = nitroCoreMat;
        nitroCore.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SaveAsPrefabBoth(nitroBlast, "Assets/Prefabs/VFX/NitroExplosionVFX.prefab", "Assets/Resources/VFX/NitroExplosionVFX.prefab");
    }

    private static void WireCrateAndPlayerPrefabs()
    {
        GameObject debris = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateShatterDebris.prefab");
        GameObject dust = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/CrateWoodDustVFX.prefab");
        GameObject tntVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/TntExplosionVFX.prefab");
        GameObject nitroVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/NitroExplosionVFX.prefab");
        Material dangerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX/DangerCircleVFX.mat");
        Material dropShadowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX/DropShadow.mat");

        string[] cratePrefabs =
        {
            "Assets/Prefabs/CrateBasic.prefab",
            "Assets/Prefabs/CrateWumpa.prefab",
            "Assets/Prefabs/CrateLife.prefab",
            "Assets/Prefabs/CrateAkuAku.prefab",
            "Assets/Prefabs/CrateCheckpoint.prefab",
            "Assets/Prefabs/CrateTNT.prefab",
            "Assets/Prefabs/CrateNitro.prefab"
        };

        foreach (string path in cratePrefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            CrashCrate cc = root.GetComponent<CrashCrate>();
            if (cc != null)
            {
                SerializedObject so = new SerializedObject(cc);
                if (debris != null) so.FindProperty("shatterDebrisPrefab").objectReferenceValue = debris;
                if (dust != null) so.FindProperty("woodDustVfxPrefab").objectReferenceValue = dust;

                if (path.EndsWith("CrateTNT.prefab"))
                {
                    if (tntVfx != null) so.FindProperty("explosionVfxPrefab").objectReferenceValue = tntVfx;

                    Transform dc = root.transform.Find("DangerCircle");
                    if (dc == null)
                    {
                        GameObject dcGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        dcGo.name = "DangerCircle";
                        Object.DestroyImmediate(dcGo.GetComponent<Collider>());
                        dcGo.transform.SetParent(root.transform, false);
                        dc = dcGo.transform;
                    }
                    dc.localPosition = new Vector3(0f, -0.42f, 0f);
                    dc.localScale = new Vector3(2.9f, 0.02f, 2.9f);
                    Renderer dcR = dc.GetComponent<Renderer>();
                    if (dcR != null && dangerMat != null)
                    {
                        dcR.sharedMaterial = dangerMat;
                        dcR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    dc.gameObject.SetActive(false);

                    Transform ct = root.transform.Find("CountdownText");
                    if (ct == null)
                    {
                        GameObject ctGo = new GameObject("CountdownText");
                        ctGo.transform.SetParent(root.transform, false);
                        ct = ctGo.transform;
                    }
                    ct.localPosition = new Vector3(0f, 0.95f, 0f);
                    TextMesh tm = ct.GetComponent<TextMesh>();
                    if (tm == null) tm = ct.gameObject.AddComponent<TextMesh>();
                    tm.alignment = TextAlignment.Center;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.fontSize = 42;
                    tm.characterSize = 0.14f;
                    tm.color = new Color(1f, 0.92f, 0.25f);
                    tm.text = "3";
                    ct.gameObject.SetActive(false);

                    so.FindProperty("dangerCircle").objectReferenceValue = dc.gameObject;
                    so.FindProperty("countdownText").objectReferenceValue = tm;
                }
                else if (path.EndsWith("CrateNitro.prefab"))
                {
                    if (nitroVfx != null) so.FindProperty("explosionVfxPrefab").objectReferenceValue = nitroVfx;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        string playerPath = "Assets/Prefabs/Player.prefab";
        GameObject playerRoot = PrefabUtility.LoadPrefabContents(playerPath);
        RunnerPlayerController rpc = playerRoot.GetComponent<RunnerPlayerController>();
        if (rpc != null)
        {
            Transform ds = playerRoot.transform.Find("DropShadow");
            if (ds == null)
            {
                GameObject dsGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                dsGo.name = "DropShadow";
                Object.DestroyImmediate(dsGo.GetComponent<Collider>());
                dsGo.transform.SetParent(playerRoot.transform, false);
                ds = dsGo.transform;
            }
            Transform gc = playerRoot.transform.Find("GroundCheck");
            float shadowY = gc != null ? gc.localPosition.y + 0.02f : -0.82f;
            ds.localPosition = new Vector3(0f, shadowY, 0f);
            ds.localScale = new Vector3(0.95f, 0.01f, 0.95f);
            Renderer dsR = ds.GetComponent<Renderer>();
            if (dsR != null)
            {
                if (dropShadowMat != null) dsR.sharedMaterial = dropShadowMat;
                dsR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            SerializedObject pso = new SerializedObject(rpc);
            pso.FindProperty("dropShadow").objectReferenceValue = ds;
            pso.ApplyModifiedPropertiesWithoutUndo();
        }
        CapsuleCollider pCap = playerRoot.GetComponent<CapsuleCollider>();
        if (pCap != null)
        {
            pCap.radius = 0.34f;
            pCap.height = 1.38f;
            pCap.center = new Vector3(0f, -0.31f, 0f);
        }
        PrefabUtility.SaveAsPrefabAsset(playerRoot, playerPath);
        PrefabUtility.UnloadPrefabContents(playerRoot);
    }

    // ==================== MESH BOUNDS HELPER ====================

    private static Bounds CalculateLocalMeshBounds(GameObject root)
    {
        Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
        bool hasAny = false;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] corners =
            {
                new Vector3(mb.min.x, mb.min.y, mb.min.z), new Vector3(mb.max.x, mb.min.y, mb.min.z),
                new Vector3(mb.min.x, mb.max.y, mb.min.z), new Vector3(mb.max.x, mb.max.y, mb.min.z),
                new Vector3(mb.min.x, mb.min.y, mb.max.z), new Vector3(mb.max.x, mb.min.y, mb.max.z),
                new Vector3(mb.min.x, mb.max.y, mb.max.z), new Vector3(mb.max.x, mb.max.y, mb.max.z),
            };
            foreach (Vector3 c in corners)
            {
                Vector3 wc = m.MultiplyPoint3x4(c);
                if (!hasAny) { combined = new Bounds(wc, Vector3.zero); hasAny = true; }
                else combined.Encapsulate(wc);
            }
        }
        return combined;
    }

    // ==================== GEMS & CRATE PROPS ====================

    private static void SetupGemAndPropPrefabs()
    {
        Texture2D gemsTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Gems/gems.png");
        Material clearGemMat = CreateOrUpdateMaterial("Assets/Materials/Gems/ClearGemCrystal.mat", "Standard", new Color(0.84f, 0.96f, 1.0f), gemsTex, 0.90f, 0.25f, new Color(0.28f, 0.42f, 0.50f));
        Material blueGemMat = CreateOrUpdateMaterial("Assets/Materials/Gems/BlueGemCrystal.mat", "Standard", new Color(0.24f, 0.56f, 1.0f), gemsTex, 0.90f, 0.28f, new Color(0.10f, 0.25f, 0.65f));
        Material greenGemMat = CreateOrUpdateMaterial("Assets/Materials/Gems/GreenGemCrystal.mat", "Standard", new Color(0.24f, 0.92f, 0.42f), gemsTex, 0.90f, 0.28f, new Color(0.10f, 0.52f, 0.18f));
        Material redGemMat = CreateOrUpdateMaterial("Assets/Materials/Gems/RedGemCrystal.mat", "Standard", new Color(1.0f, 0.26f, 0.26f), gemsTex, 0.90f, 0.28f, new Color(0.60f, 0.10f, 0.10f));

        string finishPath = "Assets/Prefabs/FinishPad.prefab";
        GameObject finishRoot = PrefabUtility.LoadPrefabContents(finishPath);
        foreach (MeshRenderer mr in finishRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.gameObject.name.ToLowerInvariant().Contains("gem"))
                mr.sharedMaterial = clearGemMat;
        }
        Transform oldFinishLabel = finishRoot.transform.Find("FinishLabel");
        if (oldFinishLabel != null)
            Object.DestroyImmediate(oldFinishLabel.gameObject);

        GameObject flGo = new GameObject("FinishLabel", typeof(RectTransform), typeof(Canvas));
        flGo.transform.SetParent(finishRoot.transform, false);
        RectTransform crt = flGo.GetComponent<RectTransform>();
        crt.localPosition = new Vector3(0f, 1.95f, 0f);
        crt.localRotation = Quaternion.identity;
        crt.localScale = Vector3.one * 0.012f;
        crt.sizeDelta = new Vector2(260f, 70f);
        flGo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        GameObject txtGo = new GameObject("GoalText", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(flGo.transform, false);
        Text txt = txtGo.GetComponent<Text>();
        txt.text = "GOAL";
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 54;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = new Color(0.35f, 0.96f, 1.0f);
        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        PrefabUtility.SaveAsPrefabAsset(finishRoot, finishPath);
        PrefabUtility.UnloadPrefabContents(finishRoot);

        CreateSimplePropPrefab("Assets/Art/Gems/Blue Gem.obj", "Assets/Prefabs/Props/BlueGemRelic.prefab", blueGemMat, targetHeight: 0.55f);
        CreateSimplePropPrefab("Assets/Art/Gems/Green Gem.obj", "Assets/Prefabs/Props/GreenGemRelic.prefab", greenGemMat, targetHeight: 0.55f);
        CreateSimplePropPrefab("Assets/Art/Gems/Red Gem.obj", "Assets/Prefabs/Props/RedGemRelic.prefab", redGemMat, targetHeight: 0.55f);

        Texture2D stdTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/t0023_0.png");
        Texture2D protTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/t0024_0.png");
        if (protTex == null) protTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Crates/t0025_0.png");
        Material stdCrateMat = CreateOrUpdateMaterial("Assets/Materials/Props_StandardCrate.mat", "Standard", Color.white, stdTex, 0.12f);
        Material protCrateMat = CreateOrUpdateMaterial("Assets/Materials/Props_ProtectedCrate.mat", "Standard", Color.white, protTex, 0.35f, 0.35f);

        CreateSimplePropPrefab("Assets/Art/Crates/standard.obj", "Assets/Prefabs/Props/PropStandardCrate.prefab", stdCrateMat, targetHeight: 1.10f, addBoxCollider: true);
        CreateSimplePropPrefab("Assets/Art/Crates/protected_crate.obj", "Assets/Prefabs/Props/PropProtectedCrate.prefab", protCrateMat, targetHeight: 1.10f, addBoxCollider: true);
    }

    private static void CreateSimplePropPrefab(string modelPath, string prefabPath, Material mat, float targetHeight, bool addBoxCollider = false)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (src == null) return;

        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(src);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        foreach (MeshRenderer mr in visual.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] arr = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
            for (int i = 0; i < arr.Length; i++) arr[i] = mat;
            mr.sharedMaterials = arr;
        }
        Bounds rawB = CalculateLocalMeshBounds(visual);
        float h = Mathf.Max(0.01f, rawB.size.y);
        float normScale = targetHeight / h;
        visual.transform.localScale = Vector3.one * normScale;

        if (addBoxCollider)
        {
            Bounds scaledB = CalculateLocalMeshBounds(root);
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = scaledB.center;
            bc.size = scaledB.size;
            root.layer = GroundLayer;
        }
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    // ==================== ARCTIC ANTICS MATERIALS & WALKABLE COLLIDER ====================

    private static void ConfigureArcticObjAndMaterials()
    {
        string arcticPath = "Assets/Art/ArcticAntics/arctic.obj";
        ModelImporter imp = AssetImporter.GetAtPath(arcticPath) as ModelImporter;
        if (imp != null)
        {
            bool changed = false;
            if (!imp.isReadable) { imp.isReadable = true; changed = true; }
            if (imp.addCollider) { imp.addCollider = false; changed = true; }
            if (changed) imp.SaveAndReimport();
        }

        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(arcticPath);
        if (src != null)
        {
            bool remapAdded = false;
            foreach (MeshRenderer mr in src.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (Material m in mr.sharedMaterials)
                {
                    if (m == null) continue;
                    string extPath = $"Assets/Art/ArcticAntics/Materials/{m.name}.mat";
                    Material extMat = AssetDatabase.LoadAssetAtPath<Material>(extPath);
                    if (extMat == null)
                    {
                        extMat = new Material(m);
                        AssetDatabase.CreateAsset(extMat, extPath);
                        if (imp != null)
                        {
                            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), extMat);
                            remapAdded = true;
                        }
                    }

                    string texName = (extMat.mainTexture != null ? extMat.mainTexture.name : "").ToLowerInvariant();
                    if (extMat.HasProperty("_Glossiness")) extMat.SetFloat("_Glossiness", 0.14f);
                    if (extMat.HasProperty("_Metallic")) extMat.SetFloat("_Metallic", 0f);
                    if (texName.Contains("3fd4a39d") || texName.Contains("4aa31b5c"))
                    {
                        if (extMat.HasProperty("_Mode")) extMat.SetFloat("_Mode", 1f);
                        if (extMat.HasProperty("_Cutoff")) extMat.SetFloat("_Cutoff", 0.42f);
                        extMat.SetOverrideTag("RenderType", "TransparentCutout");
                        extMat.EnableKeyword("_ALPHATEST_ON");
                        extMat.DisableKeyword("_ALPHABLEND_ON");
                        extMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        extMat.renderQueue = 2450;
                    }
                    else if (texName.Contains("f83a0a5b"))
                    {
                        if (extMat.HasProperty("_Color")) extMat.SetColor("_Color", new Color(0.84f, 0.94f, 1.0f, 0.72f));
                        if (extMat.HasProperty("_Mode")) extMat.SetFloat("_Mode", 2f);
                        if (extMat.HasProperty("_Glossiness")) extMat.SetFloat("_Glossiness", 0.62f);
                        extMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        extMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        extMat.SetInt("_ZWrite", 0);
                        extMat.SetOverrideTag("RenderType", "Transparent");
                        extMat.DisableKeyword("_ALPHATEST_ON");
                        extMat.EnableKeyword("_ALPHABLEND_ON");
                        extMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        extMat.renderQueue = 3000;
                    }
                    EditorUtility.SetDirty(extMat);
                }
            }
            if (remapAdded && imp != null)
                imp.SaveAndReimport();
        }
    }

    /// <summary>
    /// Builds a clean collision mesh directly from arctic.obj's actual floor/road/bank triangles,
    /// correcting Dolphin-rip inverted normals so all walkable surfaces face +Y in Unity physics.
    /// </summary>
    private static Mesh BuildArcticOrientedWalkableMesh(GameObject arcticInstance, float worldMinY, float worldMaxY)
    {
        var outVerts = new List<Vector3>(32000);
        var outTris = new List<int>(64000);

        Matrix4x4 invRoot = arcticInstance.transform.worldToLocalMatrix;
        foreach (MeshFilter mf in arcticInstance.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh src = mf.sharedMesh;
            if (src == null) continue;
            Vector3[] verts = src.vertices;
            int[] tris = src.triangles;
            Matrix4x4 localToWorld = mf.transform.localToWorldMatrix;

            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 w0 = localToWorld.MultiplyPoint3x4(verts[tris[t]]);
                Vector3 w1 = localToWorld.MultiplyPoint3x4(verts[tris[t + 1]]);
                Vector3 w2 = localToWorld.MultiplyPoint3x4(verts[tris[t + 2]]);

                float avgY = (w0.y + w1.y + w2.y) / 3f;
                if (avgY < worldMinY || avgY > worldMaxY) continue;
                float avgZ = (w0.z + w1.z + w2.z) / 3f;

                Vector3 n = Vector3.Cross(w1 - w0, w2 - w0);
                float mag = n.magnitude;
                if (mag < 1e-5f) continue;
                Vector3 nu = n / mag;

                // Keep walkable floor/slope triangles (|ny| >= 0.48) OR steep barrier walls below canopy height
                bool isFloor = Mathf.Abs(nu.y) >= 0.48f;
                if (!isFloor && avgY > worldMaxY - 0.8f) continue;
                // Exclude fortress doorway lintel caps (Z=56..63) and upper bend overhangs (Z=82..89)
                if (avgZ >= 56f && avgZ <= 63f && avgY > 2.65f) continue;
                if (avgZ >= 82f && avgZ <= 89f && avgY > 3.20f) continue;
                if (!isFloor && nu.y < -0.25f && avgY > worldMinY + 0.5f) continue;

                int baseIdx = outVerts.Count;
                outVerts.Add(invRoot.MultiplyPoint3x4(w0));
                outVerts.Add(invRoot.MultiplyPoint3x4(w1));
                outVerts.Add(invRoot.MultiplyPoint3x4(w2));

                if (isFloor)
                {
                    if (nu.y >= 0f)
                    {
                        outTris.Add(baseIdx);
                        outTris.Add(baseIdx + 1);
                        outTris.Add(baseIdx + 2);
                    }
                    else
                    {
                        // Flip Dolphin inverted floor normal so surface solidly supports Rigidbody
                        outTris.Add(baseIdx);
                        outTris.Add(baseIdx + 2);
                        outTris.Add(baseIdx + 1);
                    }
                }
                else
                {
                    // Wall/curb geometry: emit double-sided collision so side walls never leak
                    outTris.Add(baseIdx); outTris.Add(baseIdx + 1); outTris.Add(baseIdx + 2);
                    outTris.Add(baseIdx); outTris.Add(baseIdx + 2); outTris.Add(baseIdx + 1);
                }
            }
        }

        Mesh colMesh = new Mesh
        {
            name = "ArcticWalkableCollider",
            indexFormat = outVerts.Count > 60000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16
        };
        colMesh.SetVertices(outVerts);
        colMesh.SetTriangles(outTris, 0);
        colMesh.RecalculateNormals();
        colMesh.RecalculateBounds();

        string assetPath = "Assets/Art/ArcticAntics/ArcticWalkableCollider.asset";
        AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(colMesh, assetPath);
        Debug.Log($"[BuildEnvironmentsV3] ArcticWalkableCollider generated: verts={outVerts.Count}, tris={outTris.Count / 3}");
        return colMesh;
    }

    private static bool TrySampleArcticSurface(MeshCollider mc, float worldX, float worldZ, float minY, float maxY, out float hitY)
    {
        Ray ray = new Ray(new Vector3(worldX, maxY + 3f, worldZ), Vector3.down);
        if (mc.Raycast(ray, out RaycastHit hit, (maxY - minY) + 8f))
        {
            if (hit.point.y >= minY && hit.point.y <= maxY)
            {
                hitY = hit.point.y;
                return true;
            }
        }
        hitY = 0f;
        return false;
    }

    private static void ApplyOrientedVisualMeshesToArctic(GameObject arcticInstance)
    {
        foreach (MeshFilter mf in arcticInstance.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh src = mf.sharedMesh;
            if (src == null) continue;
            string safeName = mf.gameObject.name.Replace(".", "_").Replace(" ", "_");
            string outAssetPath = $"Assets/Art/ArcticAntics/OrientedMeshes/{safeName}.asset";

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(outAssetPath);
            if (existing != null)
            {
                mf.sharedMesh = existing;
                continue;
            }

            Vector3[] srcVerts = src.vertices;
            Vector2[] srcUvs = src.uv;
            bool hasUv = srcUvs != null && srcUvs.Length == srcVerts.Length;
            int[] srcTris = src.triangles;

            var newVerts = new List<Vector3>(srcTris.Length);
            var newNorms = new List<Vector3>(srcTris.Length);
            var newUvs = new List<Vector2>(srcTris.Length);
            var newTris = new List<int>(srcTris.Length);

            for (int t = 0; t < srcTris.Length; t += 3)
            {
                int i0 = srcTris[t], i1 = srcTris[t + 1], i2 = srcTris[t + 2];
                Vector3 v0 = srcVerts[i0], v1 = srcVerts[i1], v2 = srcVerts[i2];
                Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
                float mag = n.magnitude;
                if (mag < 1e-6f) continue;
                Vector3 nu = n / mag;

                Vector2 uv0 = hasUv ? srcUvs[i0] : Vector2.zero;
                Vector2 uv1 = hasUv ? srcUvs[i1] : Vector2.zero;
                Vector2 uv2 = hasUv ? srcUvs[i2] : Vector2.zero;

                if (Mathf.Abs(nu.y) >= 0.40f)
                {
                    // Terrain/road/floor: ensure upward facing +Y normal so snow road renders visibly from above
                    bool flip = nu.y < 0f;
                    Vector3 fn = flip ? -nu : nu;
                    int b = newVerts.Count;
                    newVerts.Add(v0); newVerts.Add(v1); newVerts.Add(v2);
                    newNorms.Add(fn); newNorms.Add(fn); newNorms.Add(fn);
                    newUvs.Add(uv0); newUvs.Add(uv1); newUvs.Add(uv2);
                    if (flip) { newTris.Add(b); newTris.Add(b + 2); newTris.Add(b + 1); }
                    else { newTris.Add(b); newTris.Add(b + 1); newTris.Add(b + 2); }
                }
                else
                {
                    // Walls / canyon rocks / pine cards / flags: keep double-sided so no Dolphin culling gap shows sky
                    int b1 = newVerts.Count;
                    newVerts.Add(v0); newVerts.Add(v1); newVerts.Add(v2);
                    newNorms.Add(nu); newNorms.Add(nu); newNorms.Add(nu);
                    newUvs.Add(uv0); newUvs.Add(uv1); newUvs.Add(uv2);
                    newTris.Add(b1); newTris.Add(b1 + 1); newTris.Add(b1 + 2);

                    int b2 = newVerts.Count;
                    newVerts.Add(v0); newVerts.Add(v2); newVerts.Add(v1);
                    newNorms.Add(-nu); newNorms.Add(-nu); newNorms.Add(-nu);
                    newUvs.Add(uv0); newUvs.Add(uv2); newUvs.Add(uv1);
                    newTris.Add(b2); newTris.Add(b2 + 1); newTris.Add(b2 + 2);
                }
            }

            Mesh dst = new Mesh
            {
                name = safeName,
                indexFormat = newVerts.Count > 60000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            dst.SetVertices(newVerts);
            dst.SetNormals(newNorms);
            if (hasUv) dst.SetUVs(0, newUvs);
            dst.SetTriangles(newTris, 0);
            dst.RecalculateBounds();
            AssetDatabase.CreateAsset(dst, outAssetPath);
            mf.sharedMesh = dst;
        }
        Debug.Log("[BuildEnvironmentsV3] Applied oriented double-sided visual meshes for arctic.obj submeshes.");
    }

    // ==================== MAIN MENU: SINGLE-LEVEL ARCTIC ANTICS ====================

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

        // 1. Title Screen
        GameObject titlePanel = CreatePanel(canvas.transform, "TitlePanel", new Color(0f, 0f, 0f, 0f));
        Button startBtn = CreateButton(titlePanel.transform, "PressStartButton", "PRESS START", font, new Color(0.92f, 0.42f, 0.08f),
            new Vector2(0f, -185f), new Vector2(320f, 68f));
        UnityEventTools.AddPersistentListener(startBtn.onClick, menu.ShowMainMenu);

        // 2. Main Menu
        GameObject mainPanel = CreatePanel(canvas.transform, "MainMenuPanel", new Color(0.05f, 0.14f, 0.26f, 0.94f));
        CreateText(mainPanel.transform, "MainTitle", "CRASH: ARCTIC ANTICS", font, 42, new Color(1f, 0.72f, 0.15f),
            new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(640f, 70f), TextAnchor.MiddleCenter);
        Button newGameBtn = CreateButton(mainPanel.transform, "NewGameButton", "NEW GAME", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 75f), new Vector2(300f, 56f));
        Button loadGameBtn = CreateButton(mainPanel.transform, "LoadGameButton", "LOAD GAME", font, new Color(0.16f, 0.46f, 0.72f), new Vector2(0f, 5f), new Vector2(300f, 56f));
        Button selectBtn = CreateButton(mainPanel.transform, "LevelSelectButton", "PLAY ARCTIC ANTICS", font, new Color(0.82f, 0.50f, 0.12f), new Vector2(0f, -65f), new Vector2(300f, 56f));
        Button quitBtn = CreateButton(mainPanel.transform, "QuitButton", "QUIT", font, new Color(0.55f, 0.18f, 0.18f), new Vector2(0f, -135f), new Vector2(300f, 56f));
        UnityEventTools.AddPersistentListener(newGameBtn.onClick, menu.NewGame);
        UnityEventTools.AddPersistentListener(loadGameBtn.onClick, menu.LoadGame);
        UnityEventTools.AddPersistentListener(selectBtn.onClick, menu.ShowLevelSelect);
        UnityEventTools.AddPersistentListener(quitBtn.onClick, menu.QuitGame);

        // 3. Single-Level Select (Arctic Antics)
        GameObject selectPanel = CreatePanel(canvas.transform, "LevelSelectPanel", new Color(0.05f, 0.14f, 0.26f, 0.94f));
        CreateText(selectPanel.transform, "SelectTitle", "ARCTIC ANTICS", font, 42, new Color(0.55f, 0.88f, 1.0f),
            new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.80f), Vector2.zero, new Vector2(600f, 70f), TextAnchor.MiddleCenter);
        Button lvl1Btn = CreateButton(selectPanel.transform, "ArcticAnticsButton", "PLAY ARCTIC ANTICS", font, new Color(0.18f, 0.48f, 0.68f), new Vector2(0f, 20f), new Vector2(440f, 88f));
        Button backBtn = CreateButton(selectPanel.transform, "BackButton", "BACK TO MENU", font, new Color(0.4f, 0.4f, 0.45f), new Vector2(0f, -120f), new Vector2(280f, 52f));
        UnityEventTools.AddPersistentListener(lvl1Btn.onClick, menu.StartArcticAntics);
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
        so.FindProperty("level1StatusText").objectReferenceValue = lvl1Btn.GetComponentInChildren<Text>();
        so.FindProperty("saveSummaryText").objectReferenceValue = saveSummary;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
    }

    // ==================== ARCTIC ANTICS ON ORIGINAL arctic.obj ====================

    private static void BuildArcticAnticsScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupLightingAndAtmosphere(new Color(0.88f, 0.95f, 1.0f), 1.15f);

        PhysicsMaterial noFriction = GetNoFrictionMaterial();
        Material arcticWaterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ArcticWater.mat");
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        GameObject wumpaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WumpaFruit.prefab");
        GameObject crabPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrabEnemy.prefab");
        GameObject finishPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FinishPad.prefab");
        GameObject crateBasic = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateBasic.prefab");
        GameObject crateWumpa = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateWumpa.prefab");
        GameObject crateLife = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateLife.prefab");
        GameObject crateAku = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateAkuAku.prefab");
        GameObject crateCheck = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateCheckpoint.prefab");
        GameObject crateTnt = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateTNT.prefab");
        GameObject crateNitro = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CrateNitro.prefab");
        GameObject blueGemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/BlueGemRelic.prefab");
        GameObject greenGemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/GreenGemRelic.prefab");
        GameObject redGemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/RedGemRelic.prefab");
        GameObject propCrate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/PropStandardCrate.prefab");
        GameObject propProt = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/PropProtectedCrate.prefab");
        GameObject arcticAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/ArcticAntics/arctic.obj");

        GameObject levelRoot = new GameObject("LevelGeometry");
        GameObject hazardsRoot = new GameObject("HazardsAndPits");
        GameObject cratesRoot = new GameObject("Crates");
        GameObject fruitRoot = new GameObject("WumpaFruits");
        GameObject enemiesRoot = new GameObject("Enemies");
        GameObject promptsRoot = new GameObject("Prompts");
        GameObject sceneryRoot = new GameObject("Scenery");

        // Water plane neatly beneath the arctic valley pits
        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane);
        water.name = "ArcticOcean (visual)";
        water.transform.SetParent(sceneryRoot.transform, false);
        water.transform.position = new Vector3(0f, -3.2f, 55f);
        water.transform.localScale = new Vector3(36f, 1f, 36f);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.GetComponent<Renderer>().sharedMaterial = arcticWaterMat;

        CreatePitTrigger(hazardsRoot.transform, new Vector3(0f, -3.6f, 52f), new Vector3(160f, 1.5f, 240f));

        // Align arctic.obj snow canyon path cleanly along +Z, fix Dolphin-rip backface culling visually,
        // and generate +Y walkable physics collider directly from arctic.obj ground surfaces.
        GameObject arcticGo = (GameObject)PrefabUtility.InstantiatePrefab(arcticAsset);
        arcticGo.name = "ArcticAntics_OriginalMap";
        arcticGo.transform.SetParent(levelRoot.transform, false);
        arcticGo.layer = GroundLayer;
        foreach (Transform t in arcticGo.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = GroundLayer;

        ApplyOrientedVisualMeshesToArctic(arcticGo);

        float mapScale = 1.95f;
        Vector3 rawDir = new Vector3(34.7f - 47.4f, 0f, 24.0f - (-24.0f)).normalized;
        Quaternion mapRot = Quaternion.FromToRotation(rawDir, Vector3.forward);
        Vector3 localAnchor = new Vector3(50.2f, 3.12f, -21.0f);
        Vector3 desiredWorldAnchor = new Vector3(0f, 0f, 0f);
        arcticGo.transform.localScale = Vector3.one * mapScale;
        arcticGo.transform.rotation = mapRot;
        arcticGo.transform.position = desiredWorldAnchor - (mapRot * (localAnchor * mapScale));

        Mesh colMesh = BuildArcticOrientedWalkableMesh(arcticGo, -1.6f, 4.1f);
        MeshCollider arcticCollider = arcticGo.AddComponent<MeshCollider>();
        arcticCollider.sharedMesh = colMesh;
        arcticCollider.sharedMaterial = noFriction;

        // Sweep the actual raycast corridor centerline along Z=0..96 at road-level height
        var trailPoints = new List<Vector3>();
        float runningX = 0f;
        float runningY = 0f;
        for (float z = 0f; z <= 96f; z += 4f)
        {
            float minX = 999f, maxX = -999f, sumX = 0f, sumY = 0f;
            int validHits = 0;
            float scanTop = runningY + 1.15f;
            for (float x = runningX - 5.5f; x <= runningX + 5.5f; x += 0.45f)
            {
                Ray ray = new Ray(new Vector3(x, scanTop, z), Vector3.down);
                if (arcticCollider.Raycast(ray, out RaycastHit hit, 2.4f))
                {
                    if (hit.normal.y >= 0.72f && hit.point.y >= runningY - 0.70f && hit.point.y <= runningY + 0.70f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        sumX += x;
                        sumY += hit.point.y;
                        validHits++;
                    }
                }
            }
            if (validHits > 0)
            {
                float cx = sumX / validHits;
                float cy = sumY / validHits;
                runningX = cx;
                runningY = cy;
                trailPoints.Add(new Vector3(cx, cy, z));
                Debug.Log($"[ArcticTrail] Z={z,4:F0} -> centerX={cx,6:F2} [{minX:F1}..{maxX:F1}] avgY={cy,5:F2} hits={validHits}");
            }
            else
            {
                Debug.LogWarning($"[ArcticTrail] Z={z,4:F0} -> NO ROAD HIT near ({runningX:F1}, {runningY:F1})");
            }
        }

        // Helper local lambda returning smoothed ground point right from raycast of arcticCollider near trail height
        float SurfaceYAt(float wx, float wz, float fallbackY)
        {
            float baseH = fallbackY;
            for (int i = 0; i < trailPoints.Count; i++)
            {
                if (Mathf.Abs(trailPoints[i].z - wz) <= 3f) { baseH = trailPoints[i].y; break; }
            }
            Ray ray = new Ray(new Vector3(wx, baseH + 0.85f, wz), Vector3.down);
            if (arcticCollider.Raycast(ray, out RaycastHit hit, 2.0f) && hit.normal.y >= 0.65f)
                return hit.point.y;
            return baseH;
        }

        float XAt(float wz)
        {
            if (trailPoints.Count == 0) return 0f;
            if (wz <= trailPoints[0].z) return trailPoints[0].x;
            for (int i = 1; i < trailPoints.Count; i++)
            {
                if (wz <= trailPoints[i].z)
                {
                    float t = Mathf.InverseLerp(trailPoints[i - 1].z, trailPoints[i].z, wz);
                    return Mathf.Lerp(trailPoints[i - 1].x, trailPoints[i].x, t);
                }
            }
            return trailPoints[trailPoints.Count - 1].x;
        }

        // Keep player strictly on the original arctic.obj terrain (invisible frustum-rim bounds behind start & past finish)
        float startY = SurfaceYAt(0f, 0f, 0f);
        GameObject backstop = new GameObject("ArcticStartBackstop (Invisible)");
        backstop.transform.SetParent(hazardsRoot.transform, false);
        backstop.transform.position = new Vector3(0f, startY + 2f, -3.2f);
        BoxCollider backBc = backstop.AddComponent<BoxCollider>();
        backBc.size = new Vector3(14f, 6f, 1.5f);

        float finishX = XAt(94f);
        float finishY = SurfaceYAt(finishX, 94f, 2.3f);

        GameObject endStop = new GameObject("ArcticFinishBackstop (Invisible)");
        endStop.transform.SetParent(hazardsRoot.transform, false);
        endStop.transform.position = new Vector3(finishX, finishY + 2.5f, 99.2f);
        BoxCollider endBc = endStop.AddComponent<BoxCollider>();
        endBc.size = new Vector3(14f, 6f, 1.5f);

        // Spawn Player on actual arctic.obj start with canyon-tuned eye-level chase camera
        GameObject player = Spawn(playerPrefab, null, new Vector3(0f, startY + 0.9f, 0f), Vector3.zero);
        Camera mainCam = CreateFollowCamera(player.transform, new Vector3(0f, startY + 2.9f, -5.6f), new Color(0.55f, 0.78f, 0.96f), lateralFollow: 0.90f, maxLateral: 30f, camOffset: new Vector3(0f, 2.40f, -5.6f), fov: 62f);

        float cHalf = CrateSize * 0.5f;

        if (propCrate != null) SpawnScaled(propCrate, sceneryRoot.transform, "ArcticSupplyCrate_Start", new Vector3(-1.60f, SurfaceYAt(-1.60f, 2.2f, startY) + 0.52f, 2.2f), new Vector3(0f, 16f, 0f), Vector3.one);

        CreatePrompt(promptsRoot.transform, new Vector3(0f, startY + 1f, 3.0f), new Vector3(9f, 3f, 2f),
            "Arctic Antics: Spin/Stomp Crates & Crabs, dodge Green Nitro, hold Space for high jump!", 2.5f);

        // Opening Wumpa breadcrumb line leading into staggered crates
        foreach (float wz in new[] { 4.2f, 5.8f, 7.4f })
        {
            float wx = XAt(wz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(wx, SurfaceYAt(wx, wz, startY) + 0.85f, wz), Vector3.zero);
        }
        float x7 = XAt(7.0f) + 1.4f;
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x7, SurfaceYAt(x7, 7.0f, startY) + cHalf, 7.0f), Vector3.zero);

        // 1. Opening Canyon Crates (staggered lanes), Crab 1 & Wumpa line on arctic.obj snow road
        float x10 = XAt(10f); float y10 = SurfaceYAt(x10, 10f, 0.2f);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x10 - 1.5f, SurfaceYAt(x10 - 1.5f, 9.5f, y10) + cHalf, 9.5f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(x10 + 0.2f, SurfaceYAt(x10 + 0.2f, 11.2f, y10) + cHalf, 11.2f), Vector3.zero);
        Spawn(crateAku, cratesRoot.transform, new Vector3(x10 + 1.6f, SurfaceYAt(x10 + 1.6f, 12.8f, y10) + cHalf, 12.8f), Vector3.zero);

        foreach (float wz in new[] { 14.2f, 15.6f, 17.0f, 18.4f })
        {
            float wx = XAt(wz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(wx, SurfaceYAt(wx, wz, y10) + 0.85f, wz), Vector3.zero);
        }
        float x16 = XAt(16.5f); float y16 = SurfaceYAt(x16, 16.5f, y10);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x16 - 1.5f, SurfaceYAt(x16 - 1.5f, 16.5f, y16) + cHalf, 16.5f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x16 + 1.5f, SurfaceYAt(x16 + 1.5f, 16.5f, y16) + cHalf, 16.5f), Vector3.zero);

        float x20 = XAt(20f); float y20 = SurfaceYAt(x20, 20f, 0.4f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(x20, y20, 20f), new Vector3(4.0f, 0f, 0f), 2.6f);
        float x23 = XAt(23f) - 1.4f;
        if (redGemPrefab != null)
            Spawn(redGemPrefab, sceneryRoot.transform, new Vector3(x23, SurfaceYAt(x23, 23f, y20) + 0.85f, 23f), Vector3.zero);

        foreach (float wz in new[] { 21.5f, 23.0f, 24.5f, 26.0f })
        {
            float wx = XAt(wz) + 0.5f;
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(wx, SurfaceYAt(wx, wz, y20) + 0.85f, wz), Vector3.zero);
        }
        float x25 = XAt(25f) - 1.3f;
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x25, SurfaceYAt(x25, 25f, y20) + cHalf, 25f), Vector3.zero);

        // Hurdle jump arc over Nitro hazard in log-chute bend
        float x30 = XAt(30f); float y30 = SurfaceYAt(x30, 30f, 0.7f);
        Spawn(crateNitro, cratesRoot.transform, new Vector3(x30, y30 + cHalf, 30f), Vector3.zero);
        SpawnWumpaArc(wumpaPrefab, fruitRoot.transform, new Vector3(x30, y30 + 1.3f, 27.6f), new Vector3(0f, 0f, 1.25f), 5, 1.4f);

        foreach (float wz in new[] { 34.0f, 35.2f, 36.4f, 37.6f })
        {
            float wx = XAt(wz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(wx, SurfaceYAt(wx, wz, y30) + 0.85f, wz), Vector3.zero);
        }
        float x35 = XAt(35.5f) - 1.4f; float y35 = SurfaceYAt(x35, 35.5f, y30);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x35, y35 + cHalf, 35.5f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x35, y35 + cHalf + CrateSize, 35.5f), Vector3.zero);

        // 2. Snow Bend Wumpa Breadcrumbs & Mid Canyon Checkpoint before the stone archway
        CreatePrompt(promptsRoot.transform, new Vector3(XAt(38f), SurfaceYAt(XAt(38f), 38f, 0.7f) + 1f, 38f), new Vector3(10f, 3f, 2f),
            "Smash the Checkpoint Crate (C) and follow the gorge through the fortress gate!", 2.5f);
        foreach (float gz in new[] { 39f, 40.5f, 42f, 43.5f, 45f, 46.5f, 48f, 49.5f, 51f })
        {
            float gx = XAt(gz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(gx, SurfaceYAt(gx, gz, 1.0f) + 0.9f, gz), Vector3.zero);
        }
        float x45 = XAt(45f); float y45 = SurfaceYAt(x45, 45f, 0.9f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(x45, y45, 45f), new Vector3(3.8f, 0f, 0f), 2.8f);
        float x48 = XAt(48.5f) + 1.4f;
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x48, SurfaceYAt(x48, 48.5f, y45) + cHalf, 48.5f), Vector3.zero);

        float x56 = XAt(56f); float y56 = SurfaceYAt(x56, 56f, 1.1f);
        Spawn(crateCheck, cratesRoot.transform, new Vector3(x56, y56 + cHalf, 56f), Vector3.zero);
        float x53 = XAt(53.5f) - 1.3f;
        Spawn(crateBasic, cratesRoot.transform, new Vector3(x53, SurfaceYAt(x53, 53.5f, y56) + cHalf, 53.5f), Vector3.zero);
        float x56r = XAt(56.5f) + 1.3f;
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x56r, SurfaceYAt(x56r, 56.5f, y56) + cHalf, 56.5f), Vector3.zero);
        if (propProt != null)
        {
            float xArm = XAt(54.2f) + 1.8f;
            SpawnScaled(propProt, sceneryRoot.transform, "ArcticFortressArmoredCrate", new Vector3(xArm, SurfaceYAt(xArm, 54.2f, y56) + 0.55f, 54.2f), new Vector3(0f, -22f, 0f), Vector3.one);
        }

        if (blueGemPrefab != null)
            Spawn(blueGemPrefab, sceneryRoot.transform, new Vector3(x56 + 1.4f, SurfaceYAt(x56 + 1.4f, 57f, y56) + 0.85f, 57f), Vector3.zero);

        // Probe exact unobstructed doorway X center across Z=56.5..62.5 at waist height
        float doorSumX = 0f;
        int doorHits = 0;
        float probeY = y56 + 0.65f;
        for (float tx = 4.0f; tx <= 8.5f; tx += 0.15f)
        {
            if (!arcticCollider.Raycast(new Ray(new Vector3(tx, probeY, 56.5f), Vector3.forward), out _, 6.0f))
            {
                doorSumX += tx;
                doorHits++;
            }
        }
        float doorX = doorHits > 0 ? (doorSumX / doorHits) : 5.75f;
        Debug.Log($"[ArcticDoorway] openSamples={doorHits} doorCenterX={doorX:F2} (XAt59={XAt(59f):F2})");

        // 3. Upper Gorge Gauntlet beyond the stone doorway (Nitro, TNT + Basic chain, Wumpa trail, Crab)
        foreach (float gz in new[] { 58.2f, 59.8f, 61.4f, 63.0f, 64.6f, 66.2f, 67.8f })
        {
            float tDoor = gz <= 61.4f ? 1f : (gz <= 64.6f ? Mathf.InverseLerp(64.6f, 61.4f, gz) : 0f);
            float gx = Mathf.Lerp(XAt(gz), doorX, tDoor);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(gx, SurfaceYAt(gx, gz, y56) + 0.9f, gz), Vector3.zero);
        }
        float x64 = XAt(64f) + 1.3f; float y64 = SurfaceYAt(x64, 64f, 1.3f);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x64, y64 + cHalf, 64f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x64, y64 + cHalf + CrateSize, 64f), Vector3.zero);

        CreatePrompt(promptsRoot.transform, new Vector3(XAt(67f), SurfaceYAt(XAt(67f), 67f, 1.4f) + 1f, 67f), new Vector3(10f, 3f, 2f),
            "Light TNT and step back! Dodge Green Nitro (excluded from Gem).", 2.5f);
        float x70 = XAt(70f); float y70 = SurfaceYAt(x70, 70f, 1.4f);
        Spawn(crateNitro, cratesRoot.transform, new Vector3(x70 - 2.0f, y70 + cHalf, 70f), Vector3.zero);
        Spawn(crateTnt, cratesRoot.transform, new Vector3(x70 + 1.8f, y70 + cHalf, 71f), Vector3.zero);
        Spawn(crateBasic, cratesRoot.transform, new Vector3(x70 + 1.8f, y70 + cHalf, 72.3f), Vector3.zero);

        for (int i = 0; i < 8; i++)
        {
            float wz = 74.2f + i * 1.25f;
            float wx = XAt(wz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(wx, SurfaceYAt(wx, wz, y70) + 0.9f, wz), Vector3.zero);
        }

        float x85 = XAt(85f); float y85 = SurfaceYAt(x85, 85f, 2.0f);
        SpawnCrab(crabPrefab, enemiesRoot.transform, new Vector3(x85, y85, 85f), new Vector3(2.8f, 0f, 0f), 2.8f);

        foreach (float gz in new[] { 86.5f, 87.7f, 88.9f, 91.2f, 92.2f, 93.2f })
        {
            float gx = XAt(gz);
            Spawn(wumpaPrefab, fruitRoot.transform, new Vector3(gx, SurfaceYAt(gx, gz, y85) + 0.9f, gz), Vector3.zero);
        }

        // 4. Finish Sanctuary directly on arctic.obj overlook terrace
        float x90 = XAt(90f); float y90 = SurfaceYAt(x90, 90f, finishY);
        if (greenGemPrefab != null)
            Spawn(greenGemPrefab, sceneryRoot.transform, new Vector3(x90 + 1.5f, SurfaceYAt(x90 + 1.5f, 90f, finishY) + 0.9f, 90f), Vector3.zero);
        Spawn(crateWumpa, cratesRoot.transform, new Vector3(x90 - 1.1f, y90 + cHalf, 90f), Vector3.zero);
        Spawn(crateLife, cratesRoot.transform, new Vector3(x90 + 0.5f, y90 + cHalf, 90f), Vector3.zero);
        Spawn(finishPrefab, null, new Vector3(finishX, finishY, 94.5f), Vector3.zero);

        CreateLevelGameManagerAndCanvas(1, "Arctic Antics", "", -3.6f, player, mainCam.GetComponent<RunnerCameraFollow>());

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/ArcticAntics.unity");
    }

    // ==================== AFTER SCREENSHOTS ====================

    [MenuItem("Crash Runner/Arctic Antics/3. Capture Screenshots")]
    public static void CaptureAfterScreenshots()
    {
        string outDir = Path.Combine(Application.dataPath, "..", "scratch", "before_after");
        Directory.CreateDirectory(outDir);

        CaptureSceneShot("Assets/Scenes/MainMenu.unity", Path.Combine(outDir, "After_MainMenu.png"), new Vector3(0f, 0.2f, -6.5f), new Vector3(0f, 0.2f, 0f));
        CaptureSceneShot("Assets/Scenes/ArcticAntics.unity", Path.Combine(outDir, "Arctic_Start.png"), new Vector3(-0.4f, 4.6f, -6.5f), new Vector3(0.0f, 1.2f, 8.0f));
        CaptureSceneShot("Assets/Scenes/ArcticAntics.unity", Path.Combine(outDir, "Arctic_Gorge.png"), new Vector3(7.2f, 5.2f, 32.0f), new Vector3(4.2f, 1.3f, 50.0f));
        CaptureSceneShot("Assets/Scenes/ArcticAntics.unity", Path.Combine(outDir, "Arctic_Finish.png"), new Vector3(-2.5f, 5.4f, 76.0f), new Vector3(-8.5f, 2.3f, 95.0f));
        CaptureSceneShot("Assets/Scenes/ArcticAntics.unity", Path.Combine(outDir, "Arctic_Overview.png"), new Vector3(-22.0f, 38.0f, 18.0f), new Vector3(0.0f, 1.0f, 40.0f));
    }

    private static void CaptureSceneShot(string scenePath, string outputPng, Vector3 camPos, Vector3 lookAt)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Camera cam = Camera.main;
        if (cam == null) return;
        cam.transform.position = camPos;
        cam.transform.LookAt(lookAt);

        int w = 1280, h = 720;
        RenderTexture rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(rt);
        File.WriteAllBytes(outputPng, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Debug.Log($"[BuildEnvironmentsV3] Captured screenshot: {outputPng}");
    }

    // ==================== SHARED LEVEL UI / SPAWN HELPERS ====================

    private static PhysicsMaterial GetNoFrictionMaterial()
    {
        PhysicsMaterial m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/NoFrictionPlayer.physicsMaterial");
        if (m != null) return m;
        return new PhysicsMaterial("NoFrictionPlayer")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
    }

    private static GameObject SpawnScaled(GameObject prefab, Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale)
    {
        if (prefab == null) return null;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.eulerAngles = euler;
        go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
        return go;
    }

    private static void SetupLightingAndAtmosphere(Color sunColor, float sunIntensity)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.64f, 0.78f, 0.94f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.62f, 0.72f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.38f, 0.46f);

        GameObject lightGo = new GameObject("Directional Light");
        Light sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = sunColor;
        sun.intensity = sunIntensity;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.74f;
        sun.shadowBias = 0.03f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.76f, 0.88f, 0.98f);
        RenderSettings.fogDensity = 0.0065f;
    }

    private static Camera CreateFollowCamera(Transform playerTf, Vector3 initialPos, Color skyColor, float lateralFollow = 0.72f, float maxLateral = 4.5f, Vector3? camOffset = null, float fov = 56f)
    {
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = initialPos;
        camGo.transform.rotation = Quaternion.Euler(17f, 0f, 0f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.28f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = skyColor;
        camGo.AddComponent<AudioListener>();
        RunnerCameraFollow follow = camGo.AddComponent<RunnerCameraFollow>();

        SerializedObject so = new SerializedObject(follow);
        so.FindProperty("target").objectReferenceValue = playerTf;
        so.FindProperty("offset").vector3Value = camOffset ?? new Vector3(0f, 3.2f, -7.2f);
        so.FindProperty("followSpeed").floatValue = 9f;
        so.FindProperty("lateralFollowFactor").floatValue = lateralFollow;
        so.FindProperty("maxLateralOffset").floatValue = maxLateral;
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
        GameObject canvasGo = new GameObject(name);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        return canvas;
    }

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

        GameObject promptPanel = CreatePanel(canvas.transform, "PromptPanel", new Color(0.04f, 0.08f, 0.16f, 0.78f));
        RectTransform pRt = promptPanel.GetComponent<RectTransform>();
        pRt.anchorMin = new Vector2(0.5f, 0f);
        pRt.anchorMax = new Vector2(0.5f, 0f);
        pRt.anchoredPosition = new Vector2(0f, 52f);
        pRt.sizeDelta = new Vector2(780f, 54f);
        Text promptTxt = CreateText(promptPanel.transform, "PromptText", "", font, 20, Color.white,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        promptPanel.SetActive(false);

        GameObject pausePanel = CreatePanel(canvas.transform, "PausePanel", new Color(0f, 0f, 0f, 0.8f));
        CreateText(pausePanel.transform, "PauseTitle", "PAUSED", font, 46, new Color(1f, 0.82f, 0.25f),
            new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(400f, 70f), TextAnchor.MiddleCenter);
        Button resumeBtn = CreateButton(pausePanel.transform, "ResumeButton", "RESUME", font, new Color(0.18f, 0.58f, 0.28f), new Vector2(0f, 30f), new Vector2(280f, 56f));
        Button restartBtn = CreateButton(pausePanel.transform, "RestartButton", "RESTART LEVEL", font, new Color(0.22f, 0.45f, 0.72f), new Vector2(0f, -40f), new Vector2(280f, 56f));
        Button quitBtn = CreateButton(pausePanel.transform, "QuitButton", "MAIN MENU", font, new Color(0.6f, 0.24f, 0.2f), new Vector2(0f, -110f), new Vector2(280f, 56f));
        UnityEventTools.AddPersistentListener(resumeBtn.onClick, game.ResumeGame);
        UnityEventTools.AddPersistentListener(restartBtn.onClick, game.RestartLevel);
        UnityEventTools.AddPersistentListener(quitBtn.onClick, game.QuitToMenu);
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

        CreateText(go.transform, "Text", label, font, 22, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        return btn;
    }

    [MenuItem("Crash Runner/Arctic Antics/4. Build Standalone Windows Player")]
    public static void BuildStandaloneWindows()
    {
        EnsureBuildSettings();
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "ArcticAntics"));
        Directory.CreateDirectory(outDir);
        string exePath = Path.Combine(outDir, "ArcticAntics.exe");

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/ArcticAntics.unity" },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[BuildStandaloneWindows] Result={report.summary.result} Errors={report.summary.totalErrors} Warnings={report.summary.totalWarnings} SizeMB={report.summary.totalSize / (1024f * 1024f):F2} Path={exePath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception($"Windows build failed: {report.summary.result} (errors={report.summary.totalErrors})");
    }
}
