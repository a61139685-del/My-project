using UnityEngine;

public class TrafficWarningZone : MonoBehaviour
{
    public SimpleTrafficLight trafficLight;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            trafficLight.ShowTrafficLight();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            trafficLight.HideTrafficLight();
        }
    }
}