using UnityEngine;

public class RaceManager : MonoBehaviour
{
    public static RaceManager Instance;

    public bool raceStarted = false;

    public bool checkpointAPassed = false;
    public bool checkpointBPassed = false;


    private void Awake()
    {
        Instance = this;
    }

    public void StartRace()
    {
        if (raceStarted)
            return;

        raceStarted = true;

        checkpointAPassed = false;
        checkpointBPassed = false;

        Debug.Log("任務開始");
    }

    public void FinishRace()
    {
        if (!raceStarted)
        {
            Debug.Log("尚未開始任務");
            return;
        }

        if (!checkpointAPassed)
        {
            Debug.Log("尚未通過 Checkpoint A");
            return;
        }

        if (!checkpointBPassed)
        {
            Debug.Log("尚未通過 Checkpoint B");
            return;
        }

        Debug.Log("Mission Complete!");

        raceStarted = false;
    }

}