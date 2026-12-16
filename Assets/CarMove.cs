using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class CarMove : MonoBehaviour
{
    [Header("移動")]
    public float moveSpeed = 12f;
    public float reverseSpeed = 6f;

    [Header("轉向")]
    public float turnSpeed = 80f;

    [Header("煞車")]
    public float brakeForce = 5f;

    private Rigidbody rb;

    float moveInput;
    float turnInput;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        rb.centerOfMass = new Vector3(0, -0.8f, 0);

        rb.linearDamping = 2f;
        rb.angularDamping = 3f;
    }

    void Update()
    {
        moveInput = Input.GetAxis("Vertical");
        turnInput = Input.GetAxis("Horizontal");
    }

    void FixedUpdate()
    {
        Move();
        Turn();
        Brake();
    }

    void Move()
    {
        float currentSpeed;

        if (moveInput > 0)
        {
            currentSpeed = moveSpeed;
        }
        else
        {
            currentSpeed = reverseSpeed;
        }

        Vector3 move =
            transform.forward *
            moveInput *
            currentSpeed *
            Time.fixedDeltaTime;

        rb.MovePosition(rb.position + move);
    }

    void Turn()
    {
        if (Mathf.Abs(moveInput) < 0.05f)
            return;

        float direction = moveInput > 0 ? 1f : -1f;

        float turn =
            turnInput *
            turnSpeed *
            direction *
            Time.fixedDeltaTime;

        Quaternion rotation =
            Quaternion.Euler(0, turn, 0);

        rb.MoveRotation(rb.rotation * rotation);
    }

    void Brake()
    {
        if (Input.GetKey(KeyCode.Space))
        {
            rb.linearVelocity *= 0.9f;
        }
    }
}