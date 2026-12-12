using UnityEngine;

/// <summary>
/// Scene entry point. The prototype builds its world at runtime so the scene stays
/// independent of imported third-party models and can be opened with a clean Unity install.
/// </summary>
public sealed class RunnerBootstrap : MonoBehaviour
{
    private void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;

        if (FindAnyObjectByType<RunnerGame>() == null)
        {
            new GameObject("Runner Game").AddComponent<RunnerGame>();
        }
    }
}
