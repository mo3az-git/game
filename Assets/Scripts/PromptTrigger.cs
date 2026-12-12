using UnityEngine;

/// <summary>Displays a non-blocking gameplay hint when Crash enters a safe teaching zone.</summary>
public sealed class PromptTrigger : MonoBehaviour
{
    [SerializeField, TextArea] private string promptMessage = "Hold Space to jump higher. No double jump.";
    [SerializeField] private float duration = 4f;
    [SerializeField] private bool showOnce = true;

    private bool shown;

    private void OnTriggerEnter(Collider other)
    {
        if (showOnce && shown) return;
        RunnerPlayerController player = other.GetComponentInParent<RunnerPlayerController>();
        if (player == null || player.IsDead) return;

        shown = true;
        RunnerGame.Instance?.ShowPrompt(promptMessage, duration);
    }

    public void ConfigureForSetup(string message, float displayDuration = 4f)
    {
        promptMessage = message;
        duration = displayDuration;
    }
}
