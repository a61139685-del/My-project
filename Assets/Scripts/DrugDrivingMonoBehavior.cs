using System.Collections.Generic;
using TMPro;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class DrugDrivingMonoBehavior : MonoBehaviour
{
    public const float ImpactTime = 50f;

    private const float ImpairmentTime = 15f;
    private const float EndingTime = 40f;
    private const float SteeringDelay = 0.3f;
    private const float BrakeDelay = 0.5f;
    private const float SlowMotionScale = 0.2f;
    private const string WarningMessage = "快煞車，要撞到路人了";

    [Header("Driving")]
    [SerializeField] private Vector3 localForward = Vector3.forward;
    [SerializeField, Min(0.1f)] private float laneWidth = 3.5f;
    [SerializeField, Min(0.1f)] private float cruiseSpeed = 14f;
<<<<<<< Updated upstream
=======
    [SerializeField, Range(0f, 1f)] private float surgeMultiplier = 1f;
>>>>>>> Stashed changes
    [SerializeField, Min(0.1f)] private float driveAcceleration = 4f;
    [SerializeField, Min(0.1f)] private float brakeAcceleration = 9f;
    [SerializeField, Min(0.1f)] private float laneChangeSpeed = 5f;
    [SerializeField, Min(0.1f)] private float laneChangeAcceleration = 14f;

<<<<<<< Updated upstream
=======
    [Header("Automatic Turns")]
    [SerializeField] private DrivingLoopRoute loopRoute;
    [SerializeField] private CityDrivingRoute cityRoute;

>>>>>>> Stashed changes
    [Header("Ending")]
    [SerializeField, Range(-1, 1)] private int endingLane;
    [SerializeField, Min(0.15f)] private float endingAcceleration = 2f;
    [SerializeField] private PedestrianMonobehavior crossing;
    [SerializeField] private TMP_Text warningText;
<<<<<<< Updated upstream
=======
    [SerializeField] private DrivingWarningOverlay warningOverlay;
    [SerializeField] private bool preferSceneCrossing;
    [SerializeField, Min(0.15f)] private float maxSceneCrossingAcceleration = 4.5f;
>>>>>>> Stashed changes

    private readonly Queue<(int direction, double executeAt)> laneInputs = new();

    private Rigidbody car;
    private BoxCollider carCollider;
    private Vector3 roadCenter;
    private Vector3 roadForward;
    private Vector3 roadRight;
    private int targetLane;
<<<<<<< Updated upstream
=======
    private bool followsLoop;
    private IDrivingPath activePath;
    private int pendingCityTurn;
    private float routeDistance;
    private float routeImpactDistance;
    private float routeEndingStartDistance;
    private float routeEndingStartSpeed;
    private float routeEndingAcceleration;
    private double routeEndingStartTime;
    private float previousRouteStep;
    private Quaternion meshHeading;
>>>>>>> Stashed changes
    private double brakePressedAt;
    private double nextSurgeAt;
    private double surgeEndsAt;
    private float surgeSpeed;
    private bool ending;

    private Collider warningTrigger;
    private Collider pedestrianCollider;
    private Vector3 impactPosition;

    private bool slowMotion;
    private float previousTimeScale;
    private float previousFixedStep;
    private double warningStartedAt;
    private TMP_FontAsset generatedWarningFont;
    private DrivingCockpit cockpit;
    private float visualSteering;

    public double DrivingElapsed { get; private set; }
    public bool HasCrashed { get; private set; }

    private void Awake()
    {
        car = GetComponent<Rigidbody>();
        carCollider = GetComponent<BoxCollider>();
        PrepareWarningText();
        cockpit = DrivingCockpit.Create(transform, localForward);
    }

    private void OnEnable()
    {
        roadCenter = car.position;
        roadForward = Vector3.ProjectOnPlane(
            transform.TransformDirection(localForward), Vector3.up).normalized;
        roadRight = Vector3.Cross(Vector3.up, roadForward);
<<<<<<< Updated upstream
=======
        activePath = cityRoute != null &&
            cityRoute.Begin(car.position, roadForward, GetComponentInChildren<Camera>())
            ? cityRoute
            : loopRoute != null && loopRoute.TryBuild() ? loopRoute : null;
        followsLoop = activePath != null;
        pendingCityTurn = 0;
        if (followsLoop)
        {
            routeDistance = activePath.Project(car.position, 0f);
            previousRouteStep = Time.fixedDeltaTime;
            meshHeading = Quaternion.Inverse(Quaternion.LookRotation(localForward, Vector3.up));
        }
>>>>>>> Stashed changes

        DrivingElapsed = 0d;
        HasCrashed = false;
        ending = false;
        targetLane = 0;
        visualSteering = 0f;
        laneInputs.Clear();
        brakePressedAt = -1d;
        nextSurgeAt = ImpairmentTime + Random.Range(0.5f, 2f);
        surgeEndsAt = 0d;

        if (warningText != null)
            warningText.enabled = false;
    }

    private void PrepareWarningText()
    {
        if (warningText == null)
            return;

        warningText.text = WarningMessage;
        warningText.enabled = false;
        if (warningText.font != null &&
            warningText.font.HasCharacters(WarningMessage, out uint[] _, true, true))
            return;

        foreach (string family in new[] { "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC" })
        {
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(family, "Regular");
            if (font == null)
                continue;

            if (font.TryAddCharacters(WarningMessage))
            {
                generatedWarningFont = font;
                warningText.font = font;
                return;
            }

            Destroy(font);
        }

        Debug.LogWarning("警告文字需要包含繁體中文字的 TMP 字型。", warningText);
    }

    private void Update()
    {
<<<<<<< Updated upstream
=======
        if (warningOverlay != null)
            warningOverlay.Present(!HasCrashed && (slowMotion || IsCrossingDanger()));

>>>>>>> Stashed changes
        if (slowMotion && warningText != null)
        {
            double blinkTime = Time.unscaledTimeAsDouble - warningStartedAt;
            warningText.enabled = blinkTime % 0.6d < 0.35d;
        }

        if (ending || HasCrashed)
            return;

        int direction = 0;
        bool brakeHeld = false;

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            direction = (keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0)
                - (keyboard.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            brakeHeld = keyboard.spaceKey.isPressed;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        direction = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0)
            - (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0);
        brakeHeld = Input.GetKey(KeyCode.Space);
#endif

        if (direction != 0)
        {
<<<<<<< Updated upstream
            double delay = DrivingElapsed >= ImpairmentTime ? SteeringDelay : 0d;
            laneInputs.Enqueue((direction, Time.timeAsDouble + delay));
=======
            if (cityRoute != null && ReferenceEquals(activePath, cityRoute) && cityRoute.CanChooseTurn(routeDistance))
            {
                pendingCityTurn = direction;
                laneInputs.Clear();
            }
            else
            {
                double delay = DrivingElapsed >= ImpairmentTime ? SteeringDelay : 0d;
                laneInputs.Enqueue((direction, Time.timeAsDouble + delay));
            }
>>>>>>> Stashed changes
        }

        if (!brakeHeld)
            brakePressedAt = -1d;
        else if (brakePressedAt < 0d)
            brakePressedAt = Time.timeAsDouble;
    }

    private void FixedUpdate()
    {
        if (HasCrashed)
            return;

        float step = Time.fixedDeltaTime;

        Vector3 velocity = car.linearVelocity;
        float forwardSpeed = Vector3.Dot(velocity, roadForward);
<<<<<<< Updated upstream
=======
        if (followsLoop)
        {
            float previousDistance = routeDistance;
            routeDistance = activePath.Project(car.position, routeDistance);
            if (ReferenceEquals(activePath, cityRoute))
            {
                if (cityRoute.Advance(routeDistance, pendingCityTurn, ending || DrivingElapsed >= EndingTime))
                    pendingCityTurn = 0;
            }
            forwardSpeed = Mathf.Max(0f, (routeDistance - previousDistance) / previousRouteStep);
            previousRouteStep = step;
            float height = roadCenter.y;
            roadCenter = activePath.PositionAt(routeDistance);
            roadCenter.y = height;
            roadForward = activePath.ForwardAt(routeDistance);
            roadRight = Vector3.Cross(Vector3.up, roadForward);
        }

>>>>>>> Stashed changes
        if (!ending && DrivingElapsed >= EndingTime - 0.0001d)
            BeginEnding(forwardSpeed, step);

        while (laneInputs.Count > 0 &&
               laneInputs.Peek().executeAt <= Time.fixedTimeAsDouble)
        {
            targetLane = Mathf.Clamp(
                targetLane + laneInputs.Dequeue().direction, -1, 1);
        }

        float forwardAcceleration = ending
<<<<<<< Updated upstream
            ? GetEndingAcceleration(forwardSpeed, step)
=======
            ? (followsLoop ? endingAcceleration : GetEndingAcceleration(forwardSpeed, step))
>>>>>>> Stashed changes
            : DrivingAcceleration(forwardSpeed, step);

        float lateralPosition = Vector3.Dot(car.position - roadCenter, roadRight);
        float lateralSpeed = Vector3.Dot(velocity, roadRight);
<<<<<<< Updated upstream
        float laneError = targetLane * laneWidth - lateralPosition;
        visualSteering = Mathf.Clamp(laneError / (laneWidth * 0.65f), -1f, 1f);
=======
        float laneAllowance = followsLoop ? activePath.StraightAllowance(routeDistance, out _) : 1f;
        float laneError = targetLane * laneWidth * laneAllowance - lateralPosition;
        float cornerSteering = followsLoop
            ? Vector3.SignedAngle(roadForward, activePath.ForwardAt(routeDistance + 1.5f), Vector3.up) / 35f
            : 0f;
        visualSteering = Mathf.Clamp(laneError / (laneWidth * 0.65f) + cornerSteering, -1f, 1f);
>>>>>>> Stashed changes
        float stoppingSpeed = Mathf.Sqrt(2f * laneChangeAcceleration * Mathf.Abs(laneError));
        float lateralSpeedLimit = Mathf.Min(laneChangeSpeed, stoppingSpeed);
        float desiredLateralSpeed = Mathf.Clamp(laneError * 3f, -lateralSpeedLimit, lateralSpeedLimit);
        float lateralAcceleration = Mathf.Clamp(
            (desiredLateralSpeed - lateralSpeed) / step,
            -laneChangeAcceleration, laneChangeAcceleration);

<<<<<<< Updated upstream
        Vector3 acceleration =
            roadForward * forwardAcceleration + roadRight * lateralAcceleration;
=======
        Vector3 acceleration = roadForward * forwardAcceleration + roadRight * lateralAcceleration;
        if (followsLoop)
        {
            float nextSpeed = Mathf.Max(0f, forwardSpeed + forwardAcceleration * step);
            float nextDistance = ending && pedestrianCollider != null
                ? GetEndingRouteDistance(step)
                : routeDistance + nextSpeed * step;
            Vector3 nextForward = activePath.ForwardAt(nextDistance);
            Vector3 nextRight = Vector3.Cross(Vector3.up, nextForward);
            float nextOffset = lateralPosition + (lateralSpeed + lateralAcceleration * step) * step;
            Vector3 nextPosition = activePath.PositionAt(nextDistance) + nextRight * nextOffset;
            nextPosition.y = car.position.y;
            acceleration = ((nextPosition - car.position) / step - velocity) / step;
            // Set the heading without replacing the position integration for this physics step.
            car.rotation = Quaternion.LookRotation(nextForward) * meshHeading;

            if (ending && pedestrianCollider != null && routeImpactDistance - routeDistance <= 12f)
                StartSlowMotion();
        }

>>>>>>> Stashed changes

        car.AddForce(car.mass * acceleration, ForceMode.Force);
        DrivingElapsed += step;
    }

    private void LateUpdate()
    {
        cockpit?.UpdateSteering(HasCrashed ? 0f : visualSteering, Time.deltaTime);
    }

<<<<<<< Updated upstream
=======
    private bool IsCrossingDanger()
    {
        if (cityRoute == null || !ReferenceEquals(activePath, cityRoute))
            return false;

        Vector3 forward = Vector3.ProjectOnPlane(transform.TransformDirection(localForward), Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 front = transform.TransformPoint(carCollider.center) + forward * ColliderRadiusAlong(forward);
        return cityRoute.IsPedestrianInPath(front, car.linearVelocity, forward, ColliderRadiusAlong(right));
    }

    private float ColliderRadiusAlong(Vector3 axis)
    {
        Vector3 halfSize = carCollider.size * 0.5f;
        return Mathf.Abs(Vector3.Dot(transform.TransformVector(Vector3.right * halfSize.x), axis)) +
            Mathf.Abs(Vector3.Dot(transform.TransformVector(Vector3.forward * halfSize.z), axis));
    }

>>>>>>> Stashed changes
    private float DrivingAcceleration(float forwardSpeed, float step)
    {
        if (DrivingElapsed >= nextSurgeAt)
        {
<<<<<<< Updated upstream
            surgeSpeed = Random.Range(3f, 7f);
=======
            surgeSpeed = Random.Range(3f, 7f) * surgeMultiplier;
>>>>>>> Stashed changes
            surgeEndsAt = DrivingElapsed + Random.Range(1f, 2f);
            nextSurgeAt = surgeEndsAt + Random.Range(1.5f, 4f);
        }

        bool braking = brakePressedAt >= 0d &&
            (DrivingElapsed < ImpairmentTime ||
             Time.fixedTimeAsDouble - brakePressedAt >= BrakeDelay);

        float desiredSpeed = cruiseSpeed;
        if (braking)
            desiredSpeed = 0f;
        else if (DrivingElapsed < surgeEndsAt)
            desiredSpeed += surgeSpeed;

<<<<<<< Updated upstream
=======
        if (followsLoop)
            desiredSpeed = Mathf.Min(desiredSpeed, activePath.SpeedLimit(routeDistance, brakeAcceleration));

>>>>>>> Stashed changes
        return Mathf.Clamp(
            (desiredSpeed - forwardSpeed) / step,
            -brakeAcceleration, driveAcceleration);
    }

    private void BeginEnding(float forwardSpeed, float step)
    {
        ending = true;
        targetLane = endingLane;
        laneInputs.Clear();

        if (crossing == null)
            return;

        float remaining = (float)(ImpactTime - DrivingElapsed);
        float distance = Mathf.Max(0f, forwardSpeed) * remaining
            + 0.5f * endingAcceleration * remaining * (remaining + step);
<<<<<<< Updated upstream
        impactPosition = car.position + roadForward * distance;

        Vector3 halfSize = carCollider.size * 0.5f;
        float frontOffset =
            Vector3.Dot(transform.TransformVector(carCollider.center), roadForward) +
            Mathf.Abs(Vector3.Dot(transform.TransformVector(Vector3.right * halfSize.x), roadForward)) +
            Mathf.Abs(Vector3.Dot(transform.TransformVector(Vector3.forward * halfSize.z), roadForward));
        float lateralPosition = Vector3.Dot(car.position - roadCenter, roadRight);
        Vector3 crossingCenter = impactPosition + roadForward * (frontOffset + crossing.HitBoxHalfDepth)
=======
        Vector3 contactHeading = followsLoop ? transform.TransformDirection(localForward).normalized : roadForward;
        float frontOffset = Vector3.Dot(transform.TransformVector(carCollider.center), contactHeading)
            + ColliderRadiusAlong(contactHeading);
        float contactOffset = frontOffset + crossing.HitBoxHalfDepth;
        if (followsLoop)
        {
            if (ReferenceEquals(activePath, cityRoute))
                cityRoute.ExtendForEnding(routeDistance + distance + contactOffset);

            routeImpactDistance = activePath.NearestStraightImpact(routeDistance + distance, contactOffset);
            routeEndingStartDistance = routeDistance;
            routeEndingStartSpeed = Mathf.Max(0f, forwardSpeed);
            routeEndingStartTime = DrivingElapsed;
            routeEndingAcceleration = 2f * (routeImpactDistance - routeDistance -
                routeEndingStartSpeed * remaining) / (remaining * remaining);
            float crossingDistance = routeImpactDistance + contactOffset;
            (warningTrigger, pedestrianCollider) = crossing.Prepare(
                this, activePath.PositionAt(crossingDistance), activePath.ForwardAt(crossingDistance),
                laneWidth, endingLane);
            return;
        }

        if (preferSceneCrossing)
        {
            float sceneDistance = Vector3.Dot(crossing.transform.position - car.position, roadForward)
                - contactOffset;
            float plannedAcceleration = GetRequiredAcceleration(sceneDistance, forwardSpeed, remaining, step);
            if (plannedAcceleration >= 0.15f &&
                plannedAcceleration <= Mathf.Min(maxSceneCrossingAcceleration, driveAcceleration + endingAcceleration))
            {
                distance = sceneDistance;
            }
        }

        impactPosition = car.position + roadForward * distance;
        float lateralPosition = Vector3.Dot(car.position - roadCenter, roadRight);
        Vector3 crossingCenter = impactPosition + roadForward * contactOffset
>>>>>>> Stashed changes
            - roadRight * lateralPosition;

        (warningTrigger, pedestrianCollider) = crossing.Prepare(
            this, crossingCenter, roadForward, laneWidth, endingLane);
    }

    private float GetEndingAcceleration(float forwardSpeed, float step)
    {
        if (pedestrianCollider == null)
            return endingAcceleration;

        if (DrivingElapsed >= ImpactTime)
            return 0.15f;

        float distance = Vector3.Dot(impactPosition - car.position, roadForward);
        float remaining = Mathf.Max(step, (float)(ImpactTime - DrivingElapsed));

        // 依剩餘距離和物理步長估算抵達碰撞點所需的加速度。
<<<<<<< Updated upstream
        float acceleration = 2f * (distance - forwardSpeed * remaining)
            / (remaining * (remaining + step));
=======
        float acceleration = GetRequiredAcceleration(distance, forwardSpeed, remaining, step);
>>>>>>> Stashed changes

        return Mathf.Clamp(acceleration, 0.15f, driveAcceleration + endingAcceleration);
    }

<<<<<<< Updated upstream
=======
    private static float GetRequiredAcceleration(float distance, float speed, float remaining, float step)
        => 2f * (distance - speed * remaining) / (remaining * (remaining + step));

    private float GetEndingRouteDistance(float step)
    {
        // Follow the same ten-second ending along the road, counting distance through bends.
        float nextTime = (float)(DrivingElapsed + step - routeEndingStartTime);
        float duration = (float)(ImpactTime - routeEndingStartTime);
        float time = Mathf.Min(nextTime, duration);
        float speedAtImpact = routeEndingStartSpeed + routeEndingAcceleration * duration;
        return routeEndingStartDistance + routeEndingStartSpeed * time +
            0.5f * routeEndingAcceleration * time * time + speedAtImpact * (nextTime - time);
    }

>>>>>>> Stashed changes
    private void OnTriggerEnter(Collider other) => TryStartSlowMotion(other);

    private void OnTriggerStay(Collider other) => TryStartSlowMotion(other);

    private void TryStartSlowMotion(Collider other)
    {
<<<<<<< Updated upstream
        if (!isActiveAndEnabled || !ending || HasCrashed ||
            slowMotion || other != warningTrigger || Time.timeScale <= 0f)
=======
        if (!followsLoop && other == warningTrigger)
            StartSlowMotion();
    }

    private void StartSlowMotion()
    {
        if (!isActiveAndEnabled || !ending || HasCrashed || slowMotion || Time.timeScale <= 0f)
>>>>>>> Stashed changes
            return;

        previousTimeScale = Time.timeScale;
        previousFixedStep = Time.fixedDeltaTime;
        warningStartedAt = Time.unscaledTimeAsDouble;
        slowMotion = true;

        Time.timeScale = SlowMotionScale;
        Time.fixedDeltaTime = previousFixedStep * SlowMotionScale / previousTimeScale;

        if (warningText != null)
            warningText.enabled = true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!isActiveAndEnabled || !ending || HasCrashed ||
            collision.collider != pedestrianCollider)
            return;

        HasCrashed = true;
        car.linearVelocity = Vector3.zero;
        car.angularVelocity = Vector3.zero;
        ClearWarning();
    }

    private void OnDisable() => ClearWarning();

    private void OnDestroy()
    {
        cockpit?.Dispose();
        if (generatedWarningFont != null)
            Destroy(generatedWarningFont);
    }

    private void ClearWarning()
    {
        if (slowMotion)
        {
            Time.timeScale = previousTimeScale;
            Time.fixedDeltaTime = previousFixedStep;
            slowMotion = false;
        }

        if (warningText != null)
            warningText.enabled = false;
<<<<<<< Updated upstream
=======

        if (warningOverlay != null)
            warningOverlay.Present(false);
>>>>>>> Stashed changes
    }
}
