using UnityEngine;

/// <summary>Collectible Wumpa Fruit that rotates in place and awards 1 fruit on touch.</summary>
public sealed class RunnerCoin : MonoBehaviour
{
    [SerializeField] private float spinSpeed = 150f;
    private bool collected;

    private void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        RunnerPlayerController player = other.GetComponentInParent<RunnerPlayerController>();
        if (player == null || player.IsDead) return;

        collected = true;
        RunnerGame.Instance?.CollectWumpa(1);
        Destroy(gameObject);
    }
}
