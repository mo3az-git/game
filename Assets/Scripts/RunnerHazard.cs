using UnityEngine;

/// <summary>
/// Handles Pit hazards (always lethal regardless of Aku Aku masks). Spin has no effect.
/// </summary>
public sealed class RunnerHazard : MonoBehaviour
{
    public enum HazardType
    {
        Pit,
        HazardZone
    }

    [SerializeField] private HazardType hazardType = HazardType.Pit;

    private void OnTriggerEnter(Collider other)
    {
        HandleTouch(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        HandleTouch(collision.gameObject);
    }

    private void HandleTouch(GameObject target)
    {
        RunnerPlayerController player = target.GetComponentInParent<RunnerPlayerController>();
        if (player == null || player.IsDead) return;

        if (hazardType == HazardType.Pit)
        {
            RunnerGame.Instance?.DieFromPit();
            return;
        }

        RunnerGame.Instance?.TakeHit();
    }
}
