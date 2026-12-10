using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class PedestrianMonobehavior : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float walkingSpeed = 1.4f;
    [SerializeField, Min(0.1f)] private float warningDistance = 20f;
    [SerializeField] private Vector3 hitBoxSize = new(1.15f, 1.68f, 0.55f);

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");

    private readonly Transform[] limbs = new Transform[8];
    private DrugDrivingMonoBehavior driver;
    private MaterialPropertyBlock colors;
    private Rigidbody walkers;
    private BoxCollider warning;
    private BoxCollider hitBox;
    private Vector3 startPosition;
    private Vector3 destination;
    private float travelDistance;
    private double walkStartTime;

    public float HitBoxHalfDepth => hitBoxSize.z * 0.5f;

    public (Collider warningTrigger, Collider pedestrianCollider) Prepare(
        DrugDrivingMonoBehavior driving, Vector3 center, Vector3 forward,
        float laneWidth, int endingLane)
    {
        driver = driving;
        center.y = transform.position.y;
        transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward));
        destination = transform.TransformPoint(Vector3.right * (endingLane * laneWidth));
        startPosition = transform.TransformPoint(Vector3.right * (1.5f * laneWidth + 0.65f));
        travelDistance = Vector3.Distance(startPosition, destination);
        walkStartTime = System.Math.Max(driver.DrivingElapsed,
            DrugDrivingMonoBehavior.ImpactTime - travelDistance / walkingSpeed);

        if (walkers == null)
            BuildCrossing(laneWidth);

        walkers.position = startPosition;
        walkers.rotation = transform.rotation;
        return (warning, hitBox);
    }

    private void BuildCrossing(float laneWidth)
    {
        colors = new MaterialPropertyBlock();
        Transform group = CreateChild("Mother and Daughter", transform);
        walkers = group.gameObject.AddComponent<Rigidbody>();
        walkers.isKinematic = true;
        walkers.interpolation = RigidbodyInterpolation.Interpolate;
        hitBox = group.gameObject.AddComponent<BoxCollider>();
        hitBox.center = Vector3.up * (hitBoxSize.y * 0.5f);
        hitBox.size = hitBoxSize;

        BuildPerson("Mother", group, -0.28f, -90f, 1.68f,
            new Color(0.19f, 0.42f, 0.65f), 0);
        BuildPerson("Daughter", group, 0.28f, -90f, 1.15f,
            new Color(0.91f, 0.51f, 0.28f), 4);

        Transform zone = CreateChild("Crossing Warning Trigger", transform);
        zone.localPosition = new Vector3(0f, 1.5f, -warningDistance);
        warning = zone.gameObject.AddComponent<BoxCollider>();
        warning.isTrigger = true;
        warning.size = new Vector3(3f * laneWidth, 3f, 6f);

        Transform stripes = CreateChild("Crosswalk", transform);
        for (int stripe = -6; stripe <= 6; stripe++)
        {
            AddShape(PrimitiveType.Cube, "Stripe", stripes,
                new Vector3(stripe * laneWidth * 0.22f, 0.01f, 0f),
                new Vector3(laneWidth * 0.14f, 0.012f, 3.6f), Color.white);
        }
    }

    private void FixedUpdate()
    {
        if (driver == null || driver.HasCrashed || travelDistance <= 0.001f)
            return;

        double timeWalking = driver.DrivingElapsed - walkStartTime;
        double walkingDuration = DrugDrivingMonoBehavior.ImpactTime - walkStartTime;
        float progress = Mathf.Clamp01((float)(timeWalking / walkingDuration));
        float distance = progress * travelDistance;

        walkers.MovePosition(
            Vector3.Lerp(startPosition, destination, progress));

        bool walking = distance > 0f && distance < travelDistance;
        float swing = walking ? Mathf.Sin(distance * 8f) * 23f : 0f;

        for (int i = 0; i < limbs.Length; i++)
        {
            float angle = i % 2 == 0 ? swing : -swing;
            limbs[i].localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }

    private void BuildPerson(
        string personName, Transform group, float offset, float yaw,
        float height, Color shirt, int limbIndex)
    {
        Transform person = CreateChild(personName, group);
        person.localPosition = Vector3.right * offset;
        person.localRotation = Quaternion.Euler(0f, yaw, 0f);

        Color skin = new(0.80f, 0.58f, 0.42f);
        Color hair = new(0.15f, 0.10f, 0.08f);
        Color trousers = new(0.17f, 0.21f, 0.26f);

        AddShape(PrimitiveType.Sphere, "Head", person,
            new Vector3(0f, 0.88f, 0f) * height,
            new Vector3(0.20f, 0.22f, 0.19f) * height, skin);
        AddShape(PrimitiveType.Sphere, "Hair", person,
            new Vector3(0f, 0.93f, -0.02f) * height,
            new Vector3(0.21f, 0.15f, 0.20f) * height, hair);
        AddShape(PrimitiveType.Capsule, "Body", person,
            new Vector3(0f, 0.61f, 0f) * height,
            new Vector3(0.23f, 0.18f, 0.14f) * height, shirt);

        limbs[limbIndex] = AddLimb("Left Leg", person,
            -0.065f * height, 0.43f * height, 0.41f * height, 0.09f * height, trousers);
        limbs[limbIndex + 1] = AddLimb("Right Leg", person,
            0.065f * height, 0.43f * height, 0.41f * height, 0.09f * height, trousers);
        limbs[limbIndex + 2] = AddLimb("Right Arm", person,
            0.145f * height, 0.72f * height, 0.30f * height, 0.065f * height, shirt);
        limbs[limbIndex + 3] = AddLimb("Left Arm", person,
            -0.145f * height, 0.72f * height, 0.30f * height, 0.065f * height, shirt);
    }

    private Transform AddLimb(
        string limbName, Transform person, float x, float y,
        float length, float width, Color color)
    {
        Transform joint = CreateChild(limbName, person);
        joint.localPosition = new Vector3(x, y, 0f);

        AddShape(PrimitiveType.Capsule, "Mesh", joint,
            Vector3.down * (length * 0.5f),
            new Vector3(width, length * 0.5f, width), color);

        return joint;
    }

    private void AddShape(
        PrimitiveType shape, string shapeName, Transform parent,
        Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = shapeName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;

        Collider shapeCollider = part.GetComponent<Collider>();
        shapeCollider.enabled = false;
        Destroy(shapeCollider);

        colors.SetColor(BaseColor, color);
        colors.SetColor(ColorProperty, color);
        part.GetComponent<Renderer>().SetPropertyBlock(colors);
    }

    private static Transform CreateChild(string childName, Transform parent)
    {
        Transform child = new GameObject(childName).transform;
        child.SetParent(parent, false);
        return child;
    }
}
