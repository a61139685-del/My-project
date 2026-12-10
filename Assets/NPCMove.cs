using UnityEngine;

public class NPCMove : MonoBehaviour
{
    public Transform[] waypoints;

    public float speed = 4f;

    public float rotateSpeed = 5f;

    public float reachDistance = 1f;

    private int currentPoint = 0;

    void Update()
    {
        if (waypoints.Length == 0)
            return;

        Transform target = waypoints[currentPoint];

        Vector3 direction =
            target.position - transform.position;

        direction.y = 0;

        transform.position +=
            direction.normalized *
            speed *
            Time.deltaTime;

        if (direction != Vector3.zero)
        {
            Quaternion targetRotation =
                Quaternion.LookRotation(direction);

            transform.rotation =
                Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    rotateSpeed * Time.deltaTime
                );
        }

        if (direction.magnitude < reachDistance)
        {
            currentPoint++;

            if (currentPoint >= waypoints.Length)
            {
                currentPoint = 0;
            }
        }
    }
}