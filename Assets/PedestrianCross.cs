using UnityEngine;

public class PedestrianCross : MonoBehaviour
{
    public Transform targetPoint;

    public float moveSpeed = 2f;

    void Update()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            targetPoint.position,
            moveSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, targetPoint.position) < 0.2f)
        {
            enabled = false;
        }
    }
}