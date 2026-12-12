using UnityEngine;

/// <summary>
/// Moves a crab predictably between two points, pausing and turning at each endpoint.
/// Supports defeat by spin attack or landing on top, and deals a hit on side contact.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class RunnerCrabPatrol : MonoBehaviour
{
    [Header("Patrol Path (Lab 3 Waypoints)")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [SerializeField] private Vector3 fallbackPatrolOffset = new Vector3(4.5f, 0f, 0f);
    [SerializeField, Min(0.2f)] private float patrolSpeed = 2.6f;
    [SerializeField, Min(0f)] private float pauseDuration = 0.4f;
    [SerializeField, Range(0f, 35f)] private float scuttleYawDegrees = 14f;
    [SerializeField, Min(1f)] private float turnSpeed = 10f;

    [Header("Visuals")]
    [SerializeField] private Transform visual;
    [SerializeField] private LayerMask groundMask = 1 << 6;

    private Rigidbody body;
    private BoxCollider boxCollider;
    private Animator animator;
    private Vector3 worldPointA;
    private Vector3 worldPointB;
    private Vector3 currentTarget;
    private Quaternion baseVisualRotation;
    private float pauseTimer;
    private bool defeated;
    private bool movingToB = true;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        boxCollider = GetComponent<BoxCollider>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        if (visual == null) visual = FindVisual();
        if (visual != null)
        {
            baseVisualRotation = visual.localRotation;
            animator = GetComponentInChildren<Animator>(true);
        }

        if (pointA != null && pointB != null)
        {
            worldPointA = pointA.position;
            worldPointB = pointB.position;
        }
        else
        {
            worldPointA = transform.position - fallbackPatrolOffset * 0.5f;
            worldPointB = transform.position + fallbackPatrolOffset * 0.5f;
        }

        Vector3 snappedStart = SnapToGround(worldPointA);
        transform.position = snappedStart;
        body.position = snappedStart;
        currentTarget = worldPointB;
        movingToB = true;
    }

    private Vector3 SnapToGround(Vector3 p)
    {
        int mask = groundMask.value != 0 ? groundMask.value : (1 << 6);
        if (Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 3.2f, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y >= 0.55f)
                p.y = hit.point.y;
        }
        return p;
    }

    private void FixedUpdate()
    {
        if (defeated) return;
        RunnerGame game = RunnerGame.Instance;
        if (game != null && !game.IsPlaying) return;

        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.fixedDeltaTime;
            UpdateAnimator(false);
            if (visual != null)
                visual.localRotation = Quaternion.Slerp(visual.localRotation, baseVisualRotation, turnSpeed * Time.fixedDeltaTime);
            return;
        }

        Vector3 flatTarget = new Vector3(currentTarget.x, body.position.y, currentTarget.z);
        Vector3 nextPos = Vector3.MoveTowards(body.position, flatTarget, patrolSpeed * Time.fixedDeltaTime);
        Vector3 snapped = SnapToGround(nextPos);
        nextPos.y = Mathf.Lerp(body.position.y, snapped.y, Time.fixedDeltaTime * 16f);
        float dirSign = Mathf.Sign(currentTarget.x - body.position.x);
        if (visual != null)
        {
            // Keep crab facing toward the player (-Z) while scuttling sideways and turning smoothly at endpoints.
            Quaternion targetRot = baseVisualRotation * Quaternion.Euler(0f, -dirSign * scuttleYawDegrees, 0f);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, targetRot, turnSpeed * Time.fixedDeltaTime);
        }

        body.MovePosition(nextPos);
        UpdateAnimator(true);

        float xzDist = Vector2.Distance(new Vector2(nextPos.x, nextPos.z), new Vector2(currentTarget.x, currentTarget.z));
        if (xzDist < 0.05f)
        {
            pauseTimer = pauseDuration;
            movingToB = !movingToB;
            currentTarget = movingToB ? worldPointB : worldPointA;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        HandlePlayerTouch(other);
    }

    private void OnTriggerStay(Collider other)
    {
        HandlePlayerTouch(other);
    }

    private void HandlePlayerTouch(Collider other)
    {
        if (defeated) return;
        RunnerPlayerController player = other.GetComponentInParent<RunnerPlayerController>();
        if (player == null || player.IsDead) return;

        if (player.IsSpinning)
        {
            Defeat();
            return;
        }

        // Landing on top of the crab defeats it and bounces Crash up.
        float stompThreshold = boxCollider != null ? boxCollider.bounds.center.y + 0.05f : transform.position.y + 0.1f;
        if (player.IsDescending && player.FeetY >= stompThreshold)
        {
            player.BounceFromStomp();
            Defeat();
            return;
        }

        RunnerGame.Instance?.TakeHit();
    }

    public void Defeat()
    {
        if (defeated) return;
        defeated = true;
        RunnerGame.Instance?.PlayEnemyDefeatSound();
        Destroy(gameObject);
    }

    private void UpdateAnimator(bool moving)
    {
        if (animator == null) return;
        animator.SetBool("isMoving", moving);
    }

    private Transform FindVisual()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child.GetComponentInChildren<Renderer>(true) != null)
                return child;
        }
        return null;
    }
}
