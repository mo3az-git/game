using UnityEngine;

public sealed class RunnerCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 3.2f, -7.2f);
    [SerializeField] private float followSpeed = 9f;
    [SerializeField] private float lateralFollowFactor = 0.72f;
    [SerializeField] private float maxLateralOffset = 4.5f;
    [SerializeField] private float minTargetY = -0.2f;
    [SerializeField] private float verticalFollowSpeed = 4.5f;
    [SerializeField] private float airVerticalFactor = 0.22f;

    private Rigidbody targetBody;
    private RunnerPlayerController playerController;
    private float trackedY;
    private bool initialized;

    private void Awake()
    {
        CacheTargetComponents();
        if (target != null)
        {
            trackedY = Mathf.Max(minTargetY, target.position.y);
            initialized = true;
        }
    }

    private void CacheTargetComponents()
    {
        if (target == null) return;
        targetBody = target.GetComponent<Rigidbody>();
        playerController = target.GetComponent<RunnerPlayerController>();
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (!initialized)
        {
            trackedY = Mathf.Max(minTargetY, target.position.y);
            initialized = true;
        }

        if (playerController != null && playerController.IsDead) return;

        Vector3 targetPos = target.position;
        float desiredLateral = Mathf.Clamp(targetPos.x * lateralFollowFactor, -maxLateralOffset, maxLateralOffset);

        // Clamp Y above pits so camera never plunges downward, while still tracking XZ cleanly.
        bool overPit = targetPos.y < minTargetY - 0.5f;
        bool grounded = !overPit && playerController != null && playerController.IsCurrentlyGrounded;
        float clampedTargetY = Mathf.Max(minTargetY, targetPos.y);
        if (grounded)
        {
            trackedY = Mathf.Lerp(trackedY, clampedTargetY, verticalFollowSpeed * Time.deltaTime);
        }
        else if (!overPit && clampedTargetY > trackedY)
        {
            float subtleClimb = Mathf.Lerp(trackedY, clampedTargetY, airVerticalFactor);
            trackedY = Mathf.Lerp(trackedY, subtleClimb, verticalFollowSpeed * Time.deltaTime);
        }

        Vector3 desired = new Vector3(
            desiredLateral + offset.x,
            trackedY + offset.y,
            targetPos.z + offset.z
        );

        // Position-only follow preserves fixed camera angle regardless of Crash rotation or spin.
        transform.position = Vector3.Lerp(transform.position, desired, followSpeed * Time.deltaTime);
    }

    public void ResetToTarget()
    {
        if (target == null) return;
        if (targetBody == null) CacheTargetComponents();

        Vector3 targetPosition = targetBody != null ? targetBody.position : target.position;
        trackedY = Mathf.Max(minTargetY, targetPosition.y);
        initialized = true;
        float desiredLateral = Mathf.Clamp(targetPosition.x * lateralFollowFactor, -maxLateralOffset, maxLateralOffset);
        transform.position = new Vector3(
            desiredLateral + offset.x,
            trackedY + offset.y,
            targetPosition.z + offset.z
        );
    }
}
