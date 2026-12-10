using UnityEngine;

internal sealed class DrivingCockpit
{
    private const float WheelAngle = 48f;
    private const float WheelTurnSpeed = 200f;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");

    private readonly Transform car;
    private readonly Camera camera;
    private readonly Transform wheel;
    private readonly Transform grips;
    private readonly Vector3 cameraPosition;
    private readonly Quaternion cameraRotation;
    private readonly float cameraFieldOfView;
    private readonly float cameraNearClip;
    private readonly Vector3 wheelPosition;
    private readonly Quaternion wheelRotation;
    private readonly Vector3 rimOffset;
    private readonly Transform[] wrists = new Transform[2];
    private readonly Transform[] sleeves = new Transform[2];
    private readonly Vector3[] elbowPositions = new Vector3[2];
    private float angle;

    public static DrivingCockpit Create(Transform car, Vector3 localForward)
    {
        Camera camera = car.GetComponentInChildren<Camera>();
        Transform wheel = car.Find("Interior/SteeringWheelNeck/SteeringWheel");
        if (camera == null || wheel == null ||
            !wheel.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
            return null;

        return new DrivingCockpit(car, camera, wheel, filter.sharedMesh.bounds, localForward);
    }

    private DrivingCockpit(
        Transform car, Camera camera, Transform wheel, Bounds rim, Vector3 localForward)
    {
        this.car = car;
        this.camera = camera;
        this.wheel = wheel;
        cameraPosition = camera.transform.localPosition;
        cameraRotation = camera.transform.localRotation;
        cameraFieldOfView = camera.fieldOfView;
        cameraNearClip = camera.nearClipPlane;
        wheelPosition = wheel.localPosition;
        wheelRotation = wheel.localRotation;
        rimOffset = Vector3.Scale(rim.center, wheel.localScale);

        Vector3 forward = car.TransformDirection(localForward.normalized);
        Vector3 up = car.up;
        Vector3 right = Vector3.Cross(up, forward).normalized;
        camera.transform.SetPositionAndRotation(
            wheel.TransformPoint(rim.center) - forward * 0.36f + up * 0.33f + right * 0.103f,
            Quaternion.LookRotation(forward - up * Mathf.Tan(17f * Mathf.Deg2Rad), up));
        camera.fieldOfView = 68f;
        camera.nearClipPlane = 0.04f;

        grips = new GameObject("Steering Wheel Hands").transform;
        grips.SetParent(wheel, false);
        grips.localPosition = rim.center;
        grips.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

        float radius = Mathf.Min(rim.extents.y, rim.extents.z);
        MaterialPropertyBlock colors = new();
        BuildHand(0, 1f, radius, colors);
        BuildHand(1, -1f, radius, colors);
        UpdateSteering(0f, 0f);
    }

    private void BuildHand(int index, float side, float radius, MaterialPropertyBlock colors)
    {
        Color skin = new(0.73f, 0.49f, 0.34f);
        Color fabric = new(0.19f, 0.27f, 0.33f);
        Transform grip = new GameObject(index == 0 ? "Left Hand" : "Right Hand").transform;
        grip.SetParent(grips, false);
        grip.localPosition = new Vector3(side * radius * 0.85f, radius * 0.48f, 0.031f);
        grip.localRotation = Quaternion.Euler(0f, 0f, -side * 25f);

        AddShape(PrimitiveType.Sphere, "Palm", grip, Vector3.zero,
            new Vector3(0.079f, 0.090f, 0.045f), skin, colors);
        for (int finger = 0; finger < 4; finger++)
        {
            AddShape(PrimitiveType.Sphere, "Finger", grip,
                new Vector3(side * (0.037f - 0.014f * finger), 0.031f, -0.025f),
                new Vector3(0.018f, 0.025f, 0.062f), skin, colors);
        }

        Transform thumb = AddShape(PrimitiveType.Sphere, "Thumb", grip,
            new Vector3(-side * 0.034f, 0.001f, 0.013f),
            new Vector3(0.025f, 0.058f, 0.030f), skin, colors);
        thumb.localRotation = Quaternion.Euler(0f, 0f, side * 36f);

        Transform wrist = new GameObject("Wrist").transform;
        wrist.SetParent(grip, false);
        wrist.localPosition = new Vector3(side * 0.014f, -0.039f, 0.012f);
        wrists[index] = wrist;
        elbowPositions[index] = car.InverseTransformPoint(wrist.position)
            + new Vector3(0.27f, -0.22f, -side * 0.06f);
        sleeves[index] = AddShape(PrimitiveType.Capsule, "Sleeve", grips, Vector3.zero,
            Vector3.one, fabric, colors);
    }

    public void UpdateSteering(float steering, float deltaTime)
    {
        if (wheel == null)
            return;

        angle = Mathf.MoveTowards(angle, steering * WheelAngle, WheelTurnSpeed * deltaTime);
        wheel.localRotation = wheelRotation * Quaternion.AngleAxis(angle, Vector3.right);
        wheel.localPosition = wheelPosition + wheelRotation * rimOffset - wheel.localRotation * rimOffset;

        for (int index = 0; index < sleeves.Length; index++)
        {
            Vector3 wrist = grips.InverseTransformPoint(wrists[index].position);
            Vector3 elbow = grips.InverseTransformPoint(car.TransformPoint(elbowPositions[index]));
            Vector3 arm = wrist - elbow;
            Transform sleeve = sleeves[index];
            sleeve.localPosition = (wrist + elbow) * 0.5f;
            sleeve.localRotation = Quaternion.FromToRotation(Vector3.up, arm);
            sleeve.localScale = new Vector3(0.086f, (arm.magnitude + 0.065f) * 0.5f, 0.086f);
        }
    }

    private static Transform AddShape(
        PrimitiveType shape, string name, Transform parent, Vector3 position,
        Vector3 scale, Color color, MaterialPropertyBlock colors)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.layer = parent.gameObject.layer;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        colors.SetColor(BaseColor, color);
        colors.SetColor(ColorProperty, color);
        part.GetComponent<Renderer>().SetPropertyBlock(colors);
        return part.transform;
    }

    public void Dispose()
    {
        if (wheel != null)
            wheel.SetLocalPositionAndRotation(wheelPosition, wheelRotation);

        if (camera != null)
        {
            camera.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
            camera.fieldOfView = cameraFieldOfView;
            camera.nearClipPlane = cameraNearClip;
        }

        if (grips != null)
            Object.Destroy(grips.gameObject);
    }
}
