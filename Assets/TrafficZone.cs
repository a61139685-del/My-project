using UnityEngine;

public class TrafficZone : MonoBehaviour
{
    public SimpleTrafficLight trafficLight;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (trafficLight.isRed)
        {
            Debug.Log("闖紅燈");
        }
        else
        {
            Debug.Log("合法通過");
        }
    }
}