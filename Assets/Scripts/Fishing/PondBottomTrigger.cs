using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PondBottomTrigger : MonoBehaviour
{
    [SerializeField] private float datamoshDuration = 4f;
    [SerializeField] private float motionStrengthDisableTime = 0.5f;

    private DatamoshController datamoshController;

    void Start()
    {
        datamoshController = FindObjectOfType<DatamoshController>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        datamoshController?.StartDatamosh(datamoshDuration);
        datamoshController?.DisableMotionStrengthTemporarily(motionStrengthDisableTime);
        CheckpointManager.Instance.RespawnAtCheckpoint(ShowResults);
    }

    // Static so the callback still works if this trigger's scene unloads during a cross-scene respawn
    private static void ShowResults()
    {
        FishResultsScreen.Instance?.Begin();
    }
}