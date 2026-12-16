using UnityEngine;

public class CheckpointA : MonoBehaviour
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

        Debug.Log("Checkpoint A ³q¹L");
    }
}