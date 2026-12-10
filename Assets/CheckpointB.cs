using UnityEngine;

public class CheckpointB : MonoBehaviour
{
    bool triggered = false;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered)
            return;

        if (!other.CompareTag("Player"))
            return;

        if (!RaceManager.Instance.raceStarted)
            return;

        triggered = true;

        RaceManager.Instance.checkpointAPassed = true;

        Debug.Log("Checkpoint B ³q¹L");
    }
}