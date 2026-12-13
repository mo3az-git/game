using UnityEngine;

public sealed class RunnerCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 2.55f, -5.8f);
    [SerializeField] private float followSpeed = 10f;
    [SerializeField] private float lateralFollowFactor = 0.90f;
    [SerializeField] private float maxLateralOffset = 30f;
    [SerializeField] private float minTargetY = -0.2f;
    [SerializeField] private float verticalFollowSpeed = 5.5f;
    [SerializeField] private float airVerticalFactor = 0.24f;
    [SerializeField] private float pitchDegrees = 16f;
    [SerializeField] private float maxCanyonYaw = 26f;
    [SerializeField] private float yawFollowSpeed = 3.5f;
    [SerializeField] private LayerMask occlusionMask = 1 << 6;
    [SerializeField] private float occlusionRadius = 0.45f;
    [SerializeField] private float minCameraDistance = 2.4f;

    private Rigidbody targetBody;
    private RunnerPlayerController playerController;
    private float trackedY;
    private float currentYaw;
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

        bool overPit = targetPos.y < minTargetY - 0.5f;
        bool grounded = !overPit && playerController != null && playerController.IsCurrentlyGrounded;
        float clampedTargetY = Mathf.Max(minTargetY, targetPos.y);
        if (grounded)
            trackedY = Mathf.Lerp(trackedY, clampedTargetY, verticalFollowSpeed * Time.deltaTime);
        else if (!overPit && clampedTargetY > trackedY)
            trackedY = Mathf.Lerp(trackedY, Mathf.Lerp(trackedY, clampedTargetY, airVerticalFactor), verticalFollowSpeed * Time.deltaTime);

        // Gently align yaw toward forward canyon motion so bends stay readable without disorienting reversals
        if (targetBody != null)
        {
            Vector3 hv = new Vector3(targetBody.linearVelocity.x, 0f, targetBody.linearVelocity.z);
            if (hv.z > 2.5f && hv.magnitude > 3.5f)
            {
                float targetYaw = Mathf.Clamp(Mathf.Atan2(hv.x, hv.z) * Mathf.Rad2Deg * 0.45f, -maxCanyonYaw, maxCanyonYaw);
                currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, yawFollowSpeed * Time.deltaTime);
            }
        }

        Quaternion camRot = Quaternion.Euler(pitchDegrees, currentYaw, 0f);
        Vector3 pivot = new Vector3(desiredLateral, trackedY + 1.45f, targetPos.z);
        Vector3 backDir = camRot * Vector3.back;
        float targetDist = Mathf.Sqrt(offset.y * offset.y + offset.z * offset.z);
        if (targetDist < 2f) targetDist = 6.2f;

        // Pull forward cleanly if canyon walls or trees would clip between camera and Crash
        float resolvedDist = targetDist;
        Vector3 extraLift = Vector3.zero;
        if (Physics.SphereCast(pivot, occlusionRadius, backDir, out RaycastHit hit, targetDist, occlusionMask, QueryTriggerInteraction.Ignore))
        {
            resolvedDist = Mathf.Max(minCameraDistance, hit.distance - occlusionRadius * 0.7f);
            extraLift = Vector3.up * 0.35f;
        }

        Vector3 desired = pivot + backDir * resolvedDist + extraLift;
        transform.position = Vector3.Lerp(transform.position, desired, followSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, camRot, followSpeed * Time.deltaTime);
    }

    public void ResetToTarget()
    {
        if (target == null) return;
        if (targetBody == null) CacheTargetComponents();

        Vector3 targetPosition = targetBody != null ? targetBody.position : target.position;
        trackedY = Mathf.Max(minTargetY, targetPosition.y);
        currentYaw = 0f;
        initialized = true;
        Quaternion camRot = Quaternion.Euler(pitchDegrees, 0f, 0f);
        float desiredLateral = Mathf.Clamp(targetPosition.x * lateralFollowFactor, -maxLateralOffset, maxLateralOffset);
        Vector3 pivot = new Vector3(desiredLateral, trackedY + 1.45f, targetPosition.z);
        float targetDist = Mathf.Sqrt(offset.y * offset.y + offset.z * offset.z);
        if (targetDist < 2f) targetDist = 6.2f;
        transform.position = pivot + (camRot * Vector3.back) * targetDist;
        transform.rotation = camRot;
    }
}
