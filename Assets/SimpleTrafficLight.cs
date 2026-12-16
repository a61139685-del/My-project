using UnityEngine;
using System.Collections;

public class SimpleTrafficLight : MonoBehaviour
{
    [Header("UI")]
    public GameObject trafficAhead;
    public GameObject redLight;
    public GameObject greenLight;

    [Header("Light Timing")]
    public bool isRed = true;

    public float redTime = 5f;
    public float greenTime = 5f;

    private float timer;

    private bool playerInZone = false;

    void Start()
    {
        trafficAhead.SetActive(false);
        redLight.SetActive(false);
        greenLight.SetActive(false);
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (isRed && timer >= redTime)
        {
            isRed = false;
            timer = 0f;
        }
        else if (!isRed && timer >= greenTime)
        {
            isRed = true;
            timer = 0f;
        }

        if (playerInZone)
        {
            redLight.SetActive(isRed);
            greenLight.SetActive(!isRed);
        }
    }

    public void ShowTrafficLight()
    {
        isRed = true;
        timer = 0f;

        StopAllCoroutines();
        StartCoroutine(ShowTrafficSequence());
    }

    IEnumerator ShowTrafficSequence()
    {
        playerInZone = false;

        trafficAhead.SetActive(true);

        redLight.SetActive(false);
        greenLight.SetActive(false);

        yield return new WaitForSeconds(1f);

        trafficAhead.SetActive(false);

        playerInZone = true;

        redLight.SetActive(isRed);
        greenLight.SetActive(!isRed);
    }

    public void HideTrafficLight()
    {
        StopAllCoroutines();

        playerInZone = false;

        trafficAhead.SetActive(false);
        redLight.SetActive(false);
        greenLight.SetActive(false);
    }

    public bool IsRedLight()
    {
        return isRed;
    }
}
