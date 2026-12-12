using System.Collections;
using UnityEngine;

public enum CrateType
{
    Basic,
    Wumpa,
    Life,
    AkuAku,
    Checkpoint,
    TNT,
    Nitro
}

/// <summary>
/// Single reusable Crash Bandicoot crate script supporting all seven crate types.
/// Basic, Wumpa, Life, AkuAku, and Checkpoint break on spin or top landing;
/// TNT starts a visible 3-second fuse with a ground danger circle;
/// Nitro detonates immediately on any contact and does not count toward the Gem.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class CrashCrate : MonoBehaviour
{
    [SerializeField] private CrateType crateType = CrateType.Basic;
    [SerializeField] private float tntFuseDuration = 3f;
    [SerializeField] private float explosionRadius = 1.45f;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private GameObject dangerCircle;
    [SerializeField] private TextMesh countdownText;
    [SerializeField] private Renderer tntLabelRenderer;
    [SerializeField] private Texture2D[] tntCountdownTextures; // [0]=1, [1]=2, [2]=3

    [Header("Destruction VFX")]
    [SerializeField] private GameObject shatterDebrisPrefab;
    [SerializeField] private GameObject woodDustVfxPrefab;
    [SerializeField] private GameObject explosionVfxPrefab;

    private BoxCollider boxCollider;
    private bool broken;
    private bool fuseLit;
    private Vector3 nitroBasePos;
    private static Material cachedParticleMat;
    private static GameObject cachedDebrisFallback;

    public CrateType Type => crateType;
    public bool CountsTowardGem => crateType != CrateType.Nitro;
    public bool IsBroken => broken;

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider>();
        nitroBasePos = transform.position;
        if (dangerCircle != null)
            dangerCircle.SetActive(false);
        if (countdownText != null && crateType != CrateType.TNT)
            countdownText.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (broken) return;
        RunnerGame game = RunnerGame.Instance;
        if (game != null && !game.IsPlaying) return;

        // Subtle periodic hop makes Nitro crates visually distinct from safe crates.
        if (crateType == CrateType.Nitro)
        {
            float cycle = Mathf.Repeat(Time.time * 1.4f, 1f);
            float hop = cycle < 0.25f ? Mathf.Sin((cycle / 0.25f) * Mathf.PI) * 0.16f : 0f;
            transform.position = nitroBasePos + Vector3.up * hop;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (broken) return;
        RunnerPlayerController player = collision.gameObject.GetComponentInParent<RunnerPlayerController>();
        if (player == null || player.IsDead) return;

        if (crateType == CrateType.Nitro)
        {
            Explode(player);
            return;
        }

        if (player.IsSpinning)
        {
            HandleSpinOrStomp(player, false);
            return;
        }

        // Top landing: player feet are at/above top face of crate and descending.
        float topThreshold = boxCollider.bounds.max.y - 0.35f;
        if (player.FeetY >= topThreshold && (player.IsDescending || collision.relativeVelocity.y <= 0.25f))
        {
            HandleSpinOrStomp(player, true);
        }
    }

    public void OnSpinHit()
    {
        if (broken) return;
        if (crateType == CrateType.Nitro)
        {
            Explode(null);
            return;
        }

        HandleSpinOrStomp(null, false);
    }

    private void HandleSpinOrStomp(RunnerPlayerController player, bool bouncePlayer)
    {
        if (broken) return;

        if (bouncePlayer && player != null)
            player.BounceFromStomp();

        if (crateType == CrateType.TNT)
        {
            if (!fuseLit)
                StartCoroutine(TntFuseRoutine());
            return;
        }

        BreakNormalCrate();
    }

    private void BreakNormalCrate()
    {
        if (broken) return;
        broken = true;

        RunnerGame game = RunnerGame.Instance;
        if (game != null)
        {
            game.RegisterCrateBroken(CountsTowardGem);
            switch (crateType)
            {
                case CrateType.Wumpa:
                    game.CollectWumpa(5);
                    break;
                case CrateType.Life:
                    game.AddLife(1);
                    break;
                case CrateType.AkuAku:
                    game.AddMask();
                    break;
                case CrateType.Checkpoint:
                    game.SetCheckpoint(transform.position + Vector3.up * 1.1f);
                    break;
            }
        }

        SpawnBreakVfx(false, false);
        Destroy(gameObject);
    }

    private IEnumerator TntFuseRoutine()
    {
        fuseLit = true;
        EnsureTntVisuals();

        bool hasFaceTextures = tntLabelRenderer != null && tntCountdownTextures != null && tntCountdownTextures.Length > 0;
        if (dangerCircle != null)
            dangerCircle.SetActive(true);
        if (countdownText != null)
            countdownText.gameObject.SetActive(!hasFaceTextures);

        float remaining = tntFuseDuration;
        int lastSecond = -1;
        while (remaining > 0f)
        {
            RunnerGame game = RunnerGame.Instance;
            if (game == null || game.IsPlaying)
            {
                int ceilSec = Mathf.CeilToInt(remaining);
                if (ceilSec != lastSecond)
                {
                    lastSecond = ceilSec;
                    if (countdownText != null)
                        countdownText.text = ceilSec.ToString();
                    ApplyCountdownTexture(ceilSec);
                    game?.PlayTickSound();
                }

                if (dangerCircle != null)
                {
                    float pulse = 1f + Mathf.Sin(Time.time * 16f) * 0.06f;
                    dangerCircle.transform.localScale = new Vector3(explosionRadius * 2f * pulse, 0.02f, explosionRadius * 2f * pulse);
                }

                remaining -= Time.deltaTime;
            }
            yield return null;
        }

        Explode(null);
    }

    private void ApplyCountdownTexture(int seconds)
    {
        if (tntLabelRenderer == null || tntCountdownTextures == null) return;
        int idx = Mathf.Clamp(seconds - 1, 0, tntCountdownTextures.Length - 1);
        Texture2D tex = tntCountdownTextures[idx];
        if (tex == null) return;

        Material[] mats = tntLabelRenderer.materials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.Contains("text"))
                mats[i].mainTexture = tex;
        }
    }

    private void EnsureTntVisuals()
    {
        if (dangerCircle == null)
        {
            Transform existingCircle = transform.Find("DangerCircle");
            if (existingCircle != null) dangerCircle = existingCircle.gameObject;
        }
        if (dangerCircle == null)
        {
            GameObject circle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            circle.name = "DangerCircle";
            circle.transform.SetParent(transform, false);
            circle.transform.localPosition = new Vector3(0f, -0.42f, 0f);
            circle.transform.localScale = new Vector3(explosionRadius * 2f, 0.02f, explosionRadius * 2f);
            Destroy(circle.GetComponent<Collider>());

            Renderer r = circle.GetComponent<Renderer>();
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");
            Material mat = new Material(shader);
            mat.color = new Color(0.95f, 0.22f, 0.08f, 0.65f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dangerCircle = circle;
        }

        if (countdownText == null)
            countdownText = GetComponentInChildren<TextMesh>(true);
        if (countdownText == null)
        {
            GameObject textGo = new GameObject("CountdownText");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            TextMesh tm = textGo.AddComponent<TextMesh>();
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontSize = 48;
            tm.characterSize = 0.14f;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.yellow;
            countdownText = tm;
        }
    }

    public void Explode(RunnerPlayerController directTouchPlayer)
    {
        if (broken) return;
        broken = true;

        RunnerGame game = RunnerGame.Instance;
        if (game != null)
        {
            game.RegisterCrateBroken(CountsTowardGem);
            game.PlayExplosionSound();
        }

        bool damagedDirectPlayer = false;
        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i];
            if (col == null) continue;

            RunnerPlayerController player = col.GetComponentInParent<RunnerPlayerController>();
            if (player != null && !player.IsDead)
            {
                damagedDirectPlayer = true;
                game?.TakeHit();
                continue;
            }

            CrashCrate otherCrate = col.GetComponentInParent<CrashCrate>();
            if (otherCrate != null && otherCrate != this && !otherCrate.broken)
            {
                if (otherCrate.crateType == CrateType.TNT || otherCrate.crateType == CrateType.Nitro)
                    otherCrate.Explode(null);
                else
                    otherCrate.BreakNormalCrate();
            }

            RunnerCrabPatrol crab = col.GetComponentInParent<RunnerCrabPatrol>();
            if (crab != null)
                crab.Defeat();
        }

        if (directTouchPlayer != null && !damagedDirectPlayer && !directTouchPlayer.IsDead)
            game?.TakeHit();

        SpawnBreakVfx(true, crateType == CrateType.Nitro);
        Destroy(gameObject);
    }

    private void SpawnBreakVfx(bool isExplosion, bool isNitro)
    {
        Vector3 origin = transform.position;

        // 1. Reusable Rigidbody Wooden Plank Debris (Crate_Debris_V2 prefab)
        GameObject prefab = shatterDebrisPrefab;
        if (prefab == null)
        {
            if (cachedDebrisFallback == null)
                cachedDebrisFallback = Resources.Load<GameObject>("CrateShatterDebris");
            prefab = cachedDebrisFallback;
        }

        if (prefab != null)
        {
            GameObject debrisRoot = Instantiate(prefab, origin, transform.rotation);
            debrisRoot.name = $"{crateType}_Debris";

            int debrisLayer = LayerMask.NameToLayer("Debris");
            int playerLayer = 0;
            RunnerPlayerController player = FindAnyObjectByType<RunnerPlayerController>();
            Collider playerCol = player != null ? player.GetComponent<Collider>() : null;
            if (player != null) playerLayer = player.gameObject.layer;
            if (debrisLayer >= 0)
            {
                Physics.IgnoreLayerCollision(debrisLayer, playerLayer, true);
                Physics.IgnoreLayerCollision(debrisLayer, debrisLayer, true);
            }

            Renderer srcRenderer = GetComponentInChildren<Renderer>(true);
            Texture srcTex = null;
            Color tint = Color.white;
            if (srcRenderer != null && srcRenderer.sharedMaterial != null)
            {
                srcTex = srcRenderer.sharedMaterial.mainTexture;
                tint = srcRenderer.sharedMaterial.color;
            }
            if (crateType == CrateType.TNT) tint = new Color(1f, 0.58f, 0.48f);
            else if (crateType == CrateType.Nitro) tint = new Color(0.55f, 1f, 0.52f);

            Rigidbody[] bodies = debrisRoot.GetComponentsInChildren<Rigidbody>(true);
            float burstForce = isExplosion ? 6.8f : 4.2f;
            float upwardBoost = isExplosion ? 5.6f : 3.6f;

            for (int i = 0; i < bodies.Length; i++)
            {
                Rigidbody rb = bodies[i];
                if (rb == null) continue;
                if (debrisLayer >= 0) rb.gameObject.layer = debrisLayer;

                Collider c = rb.GetComponent<Collider>();
                if (c != null && playerCol != null)
                    Physics.IgnoreCollision(c, playerCol, true);

                if (srcTex != null)
                {
                    Renderer r = rb.GetComponent<Renderer>();
                    if (r != null)
                    {
                        Material[] shardMats = r.materials;
                        for (int m = 0; m < shardMats.Length; m++)
                        {
                            if (shardMats[m] == null) continue;
                            if (m == 0 || shardMats[m].name.Contains("base"))
                                shardMats[m].mainTexture = srcTex;
                            shardMats[m].color = tint;
                        }
                    }
                }

                Vector3 outDir = (rb.position - origin);
                outDir.y = Mathf.Max(0.15f, outDir.y);
                if (outDir.sqrMagnitude < 0.001f) outDir = Random.onUnitSphere;
                outDir.Normalize();

                Vector3 jitter = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.1f, 0.6f), Random.Range(-0.35f, 0.35f));
                rb.AddForce((outDir * burstForce) + Vector3.up * upwardBoost + jitter * 2.5f, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * (isExplosion ? 18f : 11f), ForceMode.Impulse);
            }

            Destroy(debrisRoot, 1.35f);
        }

        // 2. Wood Dust & Impact Particle Burst
        SpawnDustParticles(origin, isExplosion, isNitro);

        // 3. Distinct TNT (fiery orange fireball) vs Nitro (bright neon-green plasma blast) Shockwave
        if (isExplosion)
            SpawnExplosionFlash(origin, isNitro);
    }

    private static Material GetSharedParticleMaterial(Color col, Color emission)
    {
        Shader sh = Shader.Find("Particles/Standard Unlit");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (sh == null) sh = Shader.Find("Standard");
        Material mat = new Material(sh);
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.color = col;
        if (mat.HasProperty("_EmissionColor") && emission.maxColorComponent > 0.01f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        mat.renderQueue = 3100;
        return mat;
    }

    private void SpawnDustParticles(Vector3 origin, bool isExplosion, bool isNitro)
    {
        GameObject vfxPrefab = woodDustVfxPrefab != null ? woodDustVfxPrefab : Resources.Load<GameObject>("VFX/CrateWoodDustVFX");
        if (vfxPrefab != null)
        {
            GameObject prefabGroup = Instantiate(vfxPrefab, origin, Quaternion.identity);
            prefabGroup.name = $"{crateType}_DustVFX";
            int childCount = prefabGroup.transform.childCount;
            var prefabPuffs = new Transform[childCount];
            var prefabVels = new Vector3[childCount];
            var prefabMats = new Material[childCount];
            for (int i = 0; i < childCount; i++)
            {
                Transform ch = prefabGroup.transform.GetChild(i);
                prefabPuffs[i] = ch;
                Renderer r = ch.GetComponent<Renderer>();
                prefabMats[i] = r != null ? r.material : null;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.25f;
                prefabVels[i] = dir.normalized * Random.Range(isExplosion ? 2.5f : 1.2f, isExplosion ? 6.0f : 3.2f);
            }
            float dur = isExplosion ? 0.48f : 0.36f;
            RunnerGame runner = RunnerGame.Instance;
            if (runner != null)
                runner.StartCoroutine(AnimatePuffsRoutine(prefabGroup, prefabPuffs, prefabVels, prefabMats, dur));
            else
                Destroy(prefabGroup, dur);
            return;
        }

        int count = isExplosion ? 14 : 9;
        Color baseC = isExplosion
            ? (isNitro ? new Color(0.22f, 1.0f, 0.28f, 0.85f) : new Color(1.0f, 0.48f, 0.10f, 0.88f))
            : new Color(0.80f, 0.64f, 0.40f, 0.72f);
        Color emitC = isExplosion
            ? (isNitro ? new Color(0.2f, 1f, 0.25f) * 1.1f : new Color(1f, 0.42f, 0.05f) * 1.1f)
            : Color.black;

        if (cachedParticleMat == null)
            cachedParticleMat = GetSharedParticleMaterial(baseC, emitC);

        GameObject dustGroup = new GameObject($"{crateType}_DustVFX");
        dustGroup.transform.position = origin;

        var puffs = new Transform[count];
        var vels = new Vector3[count];
        var mats = new Material[count];
        float duration = isExplosion ? 0.48f : 0.36f;

        for (int i = 0; i < count; i++)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = $"Puff_{i}";
            Destroy(puff.GetComponent<Collider>());
            puff.transform.SetParent(dustGroup.transform, false);
            puff.transform.localPosition = Random.insideUnitSphere * 0.25f;
            float s0 = isExplosion ? Random.Range(0.26f, 0.48f) : Random.Range(0.18f, 0.34f);
            puff.transform.localScale = Vector3.one * s0;

            Renderer r = puff.GetComponent<Renderer>();
            Material m = new Material(cachedParticleMat);
            Color c = (isExplosion && !isNitro && i % 3 == 0)
                ? new Color(0.22f, 0.16f, 0.14f, 0.78f) // TNT dark smoke accent
                : baseC;
            m.color = c;
            if (m.HasProperty("_EmissionColor"))
            {
                if (emitC.maxColorComponent > 0.01f && !(isExplosion && !isNitro && i % 3 == 0))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emitC);
                }
                else
                {
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            puffs[i] = puff.transform;
            mats[i] = m;
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.85f + 0.25f;
            vels[i] = dir.normalized * Random.Range(isExplosion ? 2.5f : 1.2f, isExplosion ? 6.0f : 3.2f);
        }

        RunnerGame gm = RunnerGame.Instance;
        if (gm != null)
            gm.StartCoroutine(AnimatePuffsRoutine(dustGroup, puffs, vels, mats, duration));
        else
            Destroy(dustGroup, duration);
    }

    private static IEnumerator AnimatePuffsRoutine(GameObject group, Transform[] puffs, Vector3[] vels, Material[] mats, float duration)
    {
        float[] startAlphas = new float[mats.Length];
        float[] startScales = new float[puffs.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            startAlphas[i] = mats[i] != null ? mats[i].color.a : 0.7f;
            startScales[i] = puffs[i] != null ? puffs[i].localScale.x : 0.25f;
        }
        float elapsed = 0f;
        while (elapsed < duration && group != null)
        {
            float t = elapsed / duration;
            float dt = Time.deltaTime;
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null) continue;
                puffs[i].position += vels[i] * dt;
                vels[i] *= (1f - 2.2f * dt);
                float sc = Mathf.Lerp(startScales[i], startScales[i] * 2.1f, t);
                puffs[i].localScale = Vector3.one * sc;
                if (mats[i] != null)
                {
                    Color c = mats[i].color;
                    c.a = startAlphas[i] * (1f - t);
                    mats[i].color = c;
                }
            }
            elapsed += dt;
            yield return null;
        }
        if (group != null) Destroy(group);
    }

    private void SpawnExplosionFlash(Vector3 origin, bool isNitro)
    {
        GameObject blastPrefab = explosionVfxPrefab != null
            ? explosionVfxPrefab
            : Resources.Load<GameObject>(isNitro ? "VFX/NitroExplosionVFX" : "VFX/TntExplosionVFX");
        if (blastPrefab != null)
        {
            GameObject blastGo = Instantiate(blastPrefab, origin, Quaternion.identity);
            blastGo.name = isNitro ? "NitroExplosionFlash" : "TntExplosionFlash";
            CoroutineRunnerExpandAndDestroy(blastGo, explosionRadius * 1.9f, 0.30f);
            return;
        }

        GameObject blast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        blast.name = isNitro ? "NitroExplosionFlash" : "TntExplosionFlash";
        blast.transform.position = origin;
        Destroy(blast.GetComponent<Collider>());

        Renderer r = blast.GetComponent<Renderer>();
        Color c = isNitro ? new Color(0.20f, 1.0f, 0.26f, 0.72f) : new Color(1.0f, 0.42f, 0.06f, 0.78f);
        Color emit = (isNitro ? new Color(0.2f, 1f, 0.25f) : new Color(1f, 0.45f, 0.05f)) * 1.6f;
        r.sharedMaterial = GetSharedParticleMaterial(c, emit);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        CoroutineRunnerExpandAndDestroy(blast, explosionRadius * 1.9f, 0.30f);
    }

    private static void CoroutineRunnerExpandAndDestroy(GameObject target, float maxScale, float duration)
    {
        RunnerGame gm = RunnerGame.Instance;
        if (gm != null)
            gm.StartCoroutine(ExpandBlastRoutine(target, maxScale, duration));
        else
            Destroy(target, duration);
    }

    private static IEnumerator ExpandBlastRoutine(GameObject target, float maxScale, float duration)
    {
        if (target == null) yield break;
        Renderer r = target.GetComponent<Renderer>();
        Material mat = r != null ? r.material : null;
        Color startCol = mat != null ? mat.color : Color.white;
        float elapsed = 0f;
        while (elapsed < duration && target != null)
        {
            float t = elapsed / duration;
            float s = Mathf.Lerp(0.45f, maxScale, 1f - Mathf.Pow(1f - t, 2f));
            target.transform.localScale = Vector3.one * s;
            if (mat != null)
            {
                Color c = startCol;
                c.a = startCol.a * (1f - t);
                mat.color = c;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (target != null) Destroy(target);
    }

    public void ConfigureTypeForSetup(CrateType type)
    {
        crateType = type;
    }
}
