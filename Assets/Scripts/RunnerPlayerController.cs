using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class RunnerPlayerController : MonoBehaviour
{
    [Header("Movement & Jump")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private Transform crashModel;
    [SerializeField] private float rotationSpeed = 14f;
    [SerializeField] private float jumpForce = 9.5f;
    [SerializeField] private float bounceForce = 9.0f;
    [SerializeField] private float riseGravityMultiplier = 1.45f;
    [SerializeField] private float fallGravityMultiplier = 2.0f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask ground;
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpCutMultiplier = 0.6f;

    [Header("Spin Attack")]
    [SerializeField] private float spinDuration = 0.35f;
    [SerializeField] private float spinCooldown = 0.3f;
    [SerializeField] private float spinRadius = 1.35f;
    [SerializeField] private GameObject spinSwirlVfx;
    [SerializeField] private float swirlSpinSpeed = 1080f;

    [Header("Visuals & Audio")]
    [SerializeField] private Transform dropShadow;
    [SerializeField] private Transform akuAkuVisual;
    [SerializeField] private AudioSource jumpAudio;
    [SerializeField] private AudioSource spinAudio;

    private RunnerGame game;
    private Rigidbody body;
    private CapsuleCollider capsuleCollider;
    private Animator animator;
    private Renderer[] modelRenderers;

    private float coyoteCounter;
    private bool jumpRequested;
    private bool jumpHeld;
    private bool canCutJump;
    private float horizontalInput;
    private float verticalInput;
    private bool grounded;
    private bool isDead;
    private bool isPitDead;
    private float spinTimer;
    private float spinCooldownTimer;
    private float jumpTakeoffTimer;
    private Quaternion visualRestRotation = Quaternion.identity;
    private Vector3 startPosition;
    private Vector3 steepWallNormal;
    private bool hasSteepWallContact;
    private MaterialPropertyBlock flashMpb;
    private bool hasV3SpinRibbon;

#if UNITY_EDITOR
    private bool editorInputOverride;
    private float editorHoriz;
    private float editorVert;
    private bool editorJumpHeld;
    private bool editorJumpDownQueued;
    private bool editorSpinDownQueued;

    public void SetEditorInputOverride(bool active, float horiz = 0f, float vert = 0f, bool jumpDown = false, bool jumpHeld = false, bool spinDown = false)
    {
        editorInputOverride = active;
        editorHoriz = horiz;
        editorVert = vert;
        this.editorJumpHeld = jumpHeld;
        if (jumpDown) editorJumpDownQueued = true;
        if (spinDown) editorSpinDownQueued = true;
    }
#endif

    public Vector3 PhysicsPosition => body != null ? body.position : transform.position;
    public bool IsCurrentlyGrounded => grounded;
    public bool IsAirborne => !grounded;
    public bool IsDescending => body != null && body.linearVelocity.y < -0.05f;
    public bool IsSpinning => spinTimer > 0f;
    public bool IsDead => isDead;
    public float FeetY => capsuleCollider != null ? capsuleCollider.bounds.min.y : transform.position.y - 1f;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        startPosition = transform.position;

        if (crashModel == null)
        {
            Transform foundModel = transform.Find("Crash Model");
            if (foundModel != null) crashModel = foundModel;
        }
        if (crashModel != null)
        {
            visualRestRotation = crashModel.localRotation;
            animator = crashModel.GetComponentInChildren<Animator>(true);
            modelRenderers = crashModel.GetComponentsInChildren<Renderer>(true);
            if (spinSwirlVfx == null)
            {
                Transform foundSwirl = crashModel.Find("SpinSwirlVFX");
                if (foundSwirl != null) spinSwirlVfx = foundSwirl.gameObject;
            }
        }
        if (spinSwirlVfx != null)
        {
            hasV3SpinRibbon = spinSwirlVfx.GetComponent("SpinRibbon") != null;
            spinSwirlVfx.SetActive(false);
        }

        if (akuAkuVisual == null)
        {
            Transform foundAku = transform.Find("AkuAkuFollower");
            if (foundAku != null) akuAkuVisual = foundAku;
        }
        if (akuAkuVisual != null)
            akuAkuVisual.gameObject.SetActive(false);

        if (groundCheck == null)
        {
            Transform foundCheck = transform.Find("GroundCheck");
            if (foundCheck != null) groundCheck = foundCheck;
        }
        if (ground.value == 0)
        {
            ground = LayerMask.GetMask("Ground");
        }

        EnsureDropShadow();
    }

    private void Start()
    {
        game = RunnerGame.Instance;
    }

    private void EnsureDropShadow()
    {
        if (dropShadow != null) return;
        GameObject shadowObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shadowObj.name = "DropShadow";
        shadowObj.transform.SetParent(transform, false);
        shadowObj.transform.localScale = new Vector3(0.95f, 0.01f, 0.95f);
        Destroy(shadowObj.GetComponent<Collider>());

        Renderer r = shadowObj.GetComponent<Renderer>();
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        Material mat = new Material(shader);
        mat.color = new Color(0.05f, 0.05f, 0.08f, 0.7f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dropShadow = shadowObj.transform;
    }

    private bool IsGrounded()
    {
        if (jumpTakeoffTimer > 0f) return false;
        Vector3 origin = groundCheck != null
            ? groundCheck.position + Vector3.up * 0.35f
            : transform.position + Vector3.down * 0.45f;

        if (Physics.SphereCast(origin, 0.26f, Vector3.down, out RaycastHit hit, 0.48f, ground, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y >= 0.55f)
                return true;
        }
        return groundCheck != null && Physics.CheckSphere(groundCheck.position, 0.16f, ground, QueryTriggerInteraction.Ignore);
    }

    private void Update()
    {
        if (game == null) game = RunnerGame.Instance;
        if (isDead || (game != null && !game.IsPlaying))
        {
            horizontalInput = 0f;
            verticalInput = 0f;
            jumpHeld = false;
            return;
        }

#if UNITY_EDITOR
        if (editorInputOverride)
        {
            horizontalInput = editorHoriz;
            verticalInput = editorVert;
            if (editorJumpDownQueued)
            {
                jumpRequested = true;
                editorJumpDownQueued = false;
            }
            jumpHeld = editorJumpHeld;
            if (editorSpinDownQueued && spinTimer <= 0f && spinCooldownTimer <= 0f)
            {
                editorSpinDownQueued = false;
                StartSpin();
            }
        }
        else
#endif
        {
            horizontalInput = Input.GetAxisRaw("Horizontal");
            verticalInput = Input.GetAxisRaw("Vertical");

            if (Input.GetButtonDown("Jump"))
                jumpRequested = true;

            jumpHeld = Input.GetButton("Jump");

            if ((Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.J) || Input.GetButtonDown("Fire1") || Input.GetButtonDown("Fire3"))
                && spinTimer <= 0f && spinCooldownTimer <= 0f)
            {
                StartSpin();
            }
        }

        if (spinCooldownTimer > 0f)
            spinCooldownTimer -= Time.deltaTime;

        if (spinTimer > 0f)
        {
            spinTimer -= Time.deltaTime;
            if (spinTimer <= 0f)
            {
                spinTimer = 0f;
                spinCooldownTimer = spinCooldown;
            }
        }

        UpdateAnimator();
        UpdateSpinSwirlVfx();
        UpdateProtectionBlink();
    }

    private void UpdateSpinSwirlVfx()
    {
        if (spinSwirlVfx == null) return;
        bool show = IsSpinning && !isDead;
        if (spinSwirlVfx.activeSelf != show)
            spinSwirlVfx.SetActive(show);

        if (show && !hasV3SpinRibbon)
        {
            float progress = 1f - Mathf.Clamp01(spinTimer / Mathf.Max(0.01f, spinDuration));
            float env = progress < 0.15f ? progress / 0.15f : (progress > 0.85f ? (1f - progress) / 0.15f : 1f);
            float s = Mathf.Lerp(0.55f, 1.05f, env);
            spinSwirlVfx.transform.localScale = Vector3.one * s;
            spinSwirlVfx.transform.Rotate(Vector3.up, swirlSpinSpeed * Time.deltaTime, Space.Self);
        }
    }

    private void FixedUpdate()
    {
        if (isDead)
        {
            jumpRequested = false;
            if (isPitDead)
            {
                if (body.isKinematic) body.isKinematic = false;
                body.linearVelocity = new Vector3(0f, Mathf.Min(body.linearVelocity.y, -2f), 0f);
            }
            else if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
            }
            return;
        }

        if (game != null && !game.IsPlaying)
        {
            jumpRequested = false;
            if (!body.isKinematic)
                body.linearVelocity = Vector3.zero;
            return;
        }

        if (body.isKinematic)
            body.isKinematic = false;

        Vector3 movement = new Vector3(horizontalInput, 0f, verticalInput);
        movement = Vector3.ClampMagnitude(movement, 1f);

        if (jumpTakeoffTimer > 0f)
            jumpTakeoffTimer = Mathf.Max(0f, jumpTakeoffTimer - Time.fixedDeltaTime);

        Vector3 horizVel = movement * moveSpeed;

        // Ground Check and Coyote Time (allows smooth uphill velocity while grounded)
        bool floorBelow = IsGrounded();
        grounded = floorBelow && body.linearVelocity.y <= 3.6f;

        // Prevent capsule wedging/hovering mid-air when pressing against steep canyon walls
        if (!grounded && hasSteepWallContact)
        {
            Vector3 flatWall = new Vector3(steepWallNormal.x, 0f, steepWallNormal.z);
            if (flatWall.sqrMagnitude > 0.001f)
            {
                flatWall.Normalize();
                float intoWall = Vector3.Dot(horizVel, flatWall);
                if (intoWall < 0f)
                    horizVel -= flatWall * intoWall;
            }
        }
        hasSteepWallContact = false;

        // Player Movement (same horizontal speed target on ground and in air)
        body.linearVelocity = new Vector3(
            horizVel.x,
            body.linearVelocity.y,
            horizVel.z
        );

        // Character Rotation (Lab 6 Slerp toward movement; spin clip drives spin rotation cleanly)
        if (crashModel != null && !IsSpinning && movement.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(movement.normalized, Vector3.up);
            crashModel.rotation = Quaternion.Slerp(crashModel.rotation, targetRot, Time.fixedDeltaTime * rotationSpeed);
        }

        if (grounded)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter = Mathf.Max(0f, coyoteCounter - Time.fixedDeltaTime);

        // Jump
        if (jumpRequested && coyoteCounter > 0f)
        {
            body.linearVelocity = new Vector3(
                body.linearVelocity.x,
                jumpForce,
                body.linearVelocity.z
            );

            jumpTakeoffTimer = 0.14f;
            coyoteCounter = 0f;
            grounded = false;
            canCutJump = true;
            PlayJumpAudio();
        }

        jumpRequested = false;

        // Variable Jump Height
        if (canCutJump)
        {
            if (body.linearVelocity.y <= 0f)
            {
                canCutJump = false;
            }
            else if (!jumpHeld)
            {
                body.linearVelocity = new Vector3(
                    body.linearVelocity.x,
                    body.linearVelocity.y * jumpCutMultiplier,
                    body.linearVelocity.z
                );

                canCutJump = false;
            }
        }

        // Snappy Crash platforming gravity (avoids moon-floatiness while preserving arc control).
        if (!grounded)
        {
            float gravMult = body.linearVelocity.y > 0f ? riseGravityMultiplier : fallGravityMultiplier;
            if (gravMult > 1f)
                body.AddForce(Physics.gravity * (gravMult - 1f), ForceMode.Acceleration);
        }

        if (IsSpinning)
        {
            PerformSpinHits();
        }
    }

    private void LateUpdate()
    {
        UpdateDropShadow();
        UpdateAkuAkuFollower();
    }

    private void UpdateAkuAkuFollower()
    {
        if (akuAkuVisual == null) return;
        int maskCount = game != null ? game.Masks : 0;
        bool active = maskCount > 0 && !isDead;
        if (akuAkuVisual.gameObject.activeSelf != active)
            akuAkuVisual.gameObject.SetActive(active);

        if (!active) return;

        float bob = Mathf.Sin(Time.time * 3.5f) * 0.12f;
        float sway = Mathf.Cos(Time.time * 2.2f) * 0.14f;
        akuAkuVisual.position = transform.position + new Vector3(-0.78f + sway, 0.55f + bob, -0.35f);
        float scale = maskCount >= 3 ? 2.15f : 1.75f;
        akuAkuVisual.localScale = Vector3.one * scale;
    }

    private void UpdateDropShadow()
    {
        if (dropShadow == null) return;
        if (isDead)
        {
            dropShadow.gameObject.SetActive(false);
            return;
        }

        Vector3 rayOrigin = transform.position + Vector3.up * 0.2f;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 18f, ground, QueryTriggerInteraction.Ignore))
        {
            dropShadow.gameObject.SetActive(true);
            dropShadow.position = new Vector3(hit.point.x, hit.point.y + 0.02f, hit.point.z);
            float height = Mathf.Max(0f, FeetY - hit.point.y);
            float size = Mathf.Lerp(0.95f, 0.45f, Mathf.Clamp01(height / 5f));
            dropShadow.localScale = new Vector3(size, 0.01f, size);
        }
        else
        {
            dropShadow.gameObject.SetActive(false);
        }
    }

    private void StartSpin()
    {
        spinTimer = spinDuration;
        if (spinAudio != null && spinAudio.clip != null)
            spinAudio.Play();
        else if (game != null)
            game.PlaySpinSound();
    }

    private void PerformSpinHits()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, spinRadius, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i];
            if (col == null || col.transform == transform) continue;

            RunnerCrabPatrol crab = col.GetComponentInParent<RunnerCrabPatrol>();
            if (crab != null)
            {
                crab.Defeat();
                continue;
            }

            CrashCrate crate = col.GetComponentInParent<CrashCrate>();
            if (crate != null)
                crate.OnSpinHit();
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (((1 << collision.gameObject.layer) & ground.value) == 0) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 n = collision.GetContact(i).normal;
            if (n.y < 0.55f)
            {
                steepWallNormal = n;
                hasSteepWallContact = true;
                break;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (isDead) return;
        if (other.CompareTag("Finish"))
        {
            RunnerGame.Instance?.CompleteLevel();
        }
    }

    private void PlayJumpAudio()
    {
        if (jumpAudio != null && jumpAudio.clip != null)
            jumpAudio.Play();
        else if (game != null)
            game.PlayJumpSound();
    }

    public void BounceFromStomp()
    {
        if (isDead) return;
        body.linearVelocity = new Vector3(body.linearVelocity.x, bounceForce, body.linearVelocity.z);
        coyoteCounter = 0f;
        grounded = false;
        canCutJump = false;
        PlayJumpAudio();
    }

    public void SetDeadState(bool dead, bool pitDeath = false)
    {
        isDead = dead;
        isPitDead = dead && pitDeath;
        if (dead)
        {
            spinTimer = 0f;
            jumpRequested = false;
            canCutJump = false;
            if (spinSwirlVfx != null) spinSwirlVfx.SetActive(false);
            if (body != null)
            {
                if (isPitDead)
                {
                    body.isKinematic = false;
                    body.linearVelocity = new Vector3(0f, Mathf.Min(body.linearVelocity.y, -4f), 0f);
                }
                else
                {
                    body.linearVelocity = Vector3.zero;
                    body.isKinematic = true;
                }
            }
        }
        else if (body != null)
        {
            body.isKinematic = false;
        }
        UpdateAnimator();
    }

    public void RespawnAt(Vector3 position)
    {
        isDead = false;
        isPitDead = false;
        spinTimer = 0f;
        spinCooldownTimer = 0f;
        coyoteCounter = 0f;
        jumpRequested = false;
        canCutJump = false;

        body.isKinematic = true;
        body.position = position;
        transform.position = position;
        Physics.SyncTransforms();
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        if (crashModel != null)
            crashModel.localRotation = visualRestRotation;
        if (spinSwirlVfx != null)
        {
            hasV3SpinRibbon = spinSwirlVfx.GetComponent("SpinRibbon") != null;
            spinSwirlVfx.SetActive(false);
        }
        SetModelVisible(true);
        UpdateAnimator();
    }

    public void ResetPlayer()
    {
        RespawnAt(startPosition);
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;
        Vector3 horizVel = body != null ? new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z) : Vector3.zero;
        float horizSpeed = horizVel.magnitude;
        animator.SetBool("isRunning", grounded && horizSpeed > 0.1f && !isDead);
        animator.SetBool("isGrounded", grounded);
        animator.SetFloat("verticalVelocity", body != null ? body.linearVelocity.y : 0f);
        animator.SetBool("isSpinning", IsSpinning && !isDead);
        animator.SetBool("isDead", isDead && !isPitDead);
        animator.SetBool("isPitDead", isDead && isPitDead);
        float runSpeedMult = horizSpeed > 0.05f ? Mathf.Clamp(horizSpeed / Mathf.Max(0.1f, moveSpeed), 0.25f, 1.15f) : 1f;
        animator.SetFloat("runSpeed", runSpeedMult);
    }

    private void UpdateProtectionBlink()
    {
        if (modelRenderers == null || modelRenderers.Length == 0) return;
        bool prot = game != null && game.IsProtected && !isDead;
        if (!prot)
        {
            if (flashMpb != null)
            {
                flashMpb.Clear();
                for (int i = 0; i < modelRenderers.Length; i++)
                {
                    if (modelRenderers[i] != null)
                        modelRenderers[i].SetPropertyBlock(null);
                }
            }
            SetModelVisible(true);
            return;
        }

        if (flashMpb == null) flashMpb = new MaterialPropertyBlock();
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 28f);
        Color tint = Color.Lerp(Color.white, new Color(1.0f, 0.85f, 0.45f, 1f), pulse);
        for (int i = 0; i < modelRenderers.Length; i++)
        {
            Renderer r = modelRenderers[i];
            if (r == null) continue;
            r.enabled = true;
            flashMpb.SetColor("_Color", tint);
            flashMpb.SetColor("_EmissionColor", new Color(0.45f, 0.25f, 0.05f) * pulse);
            r.SetPropertyBlock(flashMpb);
        }
    }

    private void SetModelVisible(bool visible)
    {
        if (modelRenderers == null) return;
        for (int i = 0; i < modelRenderers.Length; i++)
        {
            if (modelRenderers[i] != null)
                modelRenderers[i].enabled = visible;
        }
    }
}
