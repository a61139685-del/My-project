using System.Collections.Generic;
using UnityEngine;

internal interface IDrivingPath
{
    float Project(Vector3 position, float nearDistance);
    Vector3 PositionAt(float distance);
    Vector3 ForwardAt(float distance);
    float StraightAllowance(float distance, out float untilCorner);
    float SpeedLimit(float distance, float braking);
    float NearestStraightImpact(float desiredDistance, float contactOffset);
}

[DisallowMultipleComponent]
public sealed class DrivingLoopRoute : MonoBehaviour, IDrivingPath
{
    [SerializeField] private Vector3[] corners;
    [SerializeField, Min(0.5f)] private float cornerTrim = 3.2f;
    [SerializeField, Min(1f)] private float cornerSpeed = 6f;

    private const int CornerSamples = 20;
    private readonly List<Vector3> points = new();
    private readonly List<float> distances = new();
    private readonly List<(float start, float end)> straights = new();
    private float length;

    public bool TryBuild()
    {
        points.Clear();
        distances.Clear();
        straights.Clear();
        length = 0f;
        if (corners == null || corners.Length < 3)
            return false;

        for (int index = 0; index < corners.Length; index++)
        {
            if (Vector3.Distance(corners[index], corners[(index + 1) % corners.Length]) < 1f)
                return false;
        }

        Vector3 first = Vector3.zero;
        for (int index = 0; index < corners.Length; index++)
        {
            Vector3 previous = corners[(index + corners.Length - 1) % corners.Length];
            Vector3 center = corners[index];
            Vector3 next = corners[(index + 1) % corners.Length];
            float trim = Mathf.Min(cornerTrim,
                Vector3.Distance(previous, center) * 0.4f, Vector3.Distance(center, next) * 0.4f);
            Vector3 entrance = center + (previous - center).normalized * trim;
            Vector3 exit = center + (next - center).normalized * trim;

            if (index == 0)
                first = entrance;

            float straightStart = length;
            AddPoint(entrance);
            if (index > 0)
                straights.Add((straightStart, length));

            for (int sample = 1; sample <= CornerSamples; sample++)
            {
                float t = (float)sample / CornerSamples;
                AddPoint(Vector3.Lerp(Vector3.Lerp(entrance, center, t), Vector3.Lerp(center, exit, t), t));
            }
        }

        float closingStraight = length;
        AddPoint(first);
        straights.Add((closingStraight, length));
        return length > 0f;
    }

    private void AddPoint(Vector3 localPoint)
    {
        Vector3 point = transform.TransformPoint(localPoint);
        point.y = 0f;
        if (points.Count > 0)
            length += Vector3.Distance(points[^1], point);
        points.Add(point);
        distances.Add(length);
    }

    public float Project(Vector3 position, float nearDistance)
    {
        position.y = 0f;
        float nearest = 0f;
        float bestError = float.PositiveInfinity;
        for (int index = 0; index < points.Count - 1; index++)
        {
            Vector3 segment = points[index + 1] - points[index];
            float segmentLength = distances[index + 1] - distances[index];
            if (segmentLength <= 0.0001f)
                continue;

            float t = Mathf.Clamp01(Vector3.Dot(position - points[index], segment) / segment.sqrMagnitude);
            float error = (position - (points[index] + segment * t)).sqrMagnitude;
            if (error < bestError)
            {
                bestError = error;
                nearest = distances[index] + segmentLength * t;
            }
        }

        return nearest + length * Mathf.Round((nearDistance - nearest) / length);
    }

    public Vector3 PositionAt(float distance)
    {
        float wrapped = Mathf.Repeat(distance, length);
        int index = distances.BinarySearch(wrapped);
        if (index >= 0)
            return points[index];

        index = ~index;
        return Vector3.Lerp(points[index - 1], points[index],
            Mathf.InverseLerp(distances[index - 1], distances[index], wrapped));
    }

    public Vector3 ForwardAt(float distance)
        => (PositionAt(distance + 0.20f) - PositionAt(distance - 0.20f)).normalized;

    public float StraightAllowance(float distance, out float untilCorner)
    {
        float wrapped = Mathf.Repeat(distance, length);
        foreach (var straight in straights)
        {
            if (wrapped < straight.start || wrapped >= straight.end)
                continue;

            untilCorner = straight.end - wrapped;
            return Mathf.Clamp01(Mathf.Min(wrapped - straight.start, untilCorner) / 3f);
        }

        untilCorner = 0f;
        return 0f;
    }

    public float SpeedLimit(float distance, float braking)
    {
        StraightAllowance(distance, out float untilCorner);
        return Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * braking * untilCorner);
    }

    public float NearestStraightImpact(float desiredDistance, float contactOffset)
    {
        float lapStart = Mathf.Floor(desiredDistance / length) * length;
        float nearest = desiredDistance;
        float bestError = float.PositiveInfinity;
        for (int lap = -1; lap <= 1; lap++)
        {
            float origin = lapStart + lap * length;
            foreach (var straight in straights)
            {
                float lower = origin + straight.start + 3f;
                float upper = origin + straight.end - contactOffset - 2f;
                if (upper < lower)
                    continue;

                float candidate = Mathf.Clamp(desiredDistance, lower, upper);
                float error = Mathf.Abs(candidate - desiredDistance);
                if (error < bestError)
                {
                    bestError = error;
                    nearest = candidate;
                }
            }
        }

        return nearest;
    }

    private void OnDrawGizmosSelected()
    {
        if (!isActiveAndEnabled || ((!Application.isPlaying || points.Count == 0) && !TryBuild()))
            return;

        Gizmos.color = Color.cyan;
        Vector3 height = Vector3.up * transform.TransformPoint(corners[0]).y;
        for (int index = 1; index < points.Count; index++)
            Gizmos.DrawLine(points[index - 1] + height, points[index] + height);
    }
}
