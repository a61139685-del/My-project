using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CityDrivingRoute : MonoBehaviour, IDrivingPath
{
    [SerializeField] private DrivingCity city;
    [SerializeField, Min(2f)] private float cornerTrim = 4.5f;
    [SerializeField, Min(1f)] private float cornerSpeed = 7f;
    [SerializeField, Range(4f, 20f)] private float turnInputDistance = 13f;

    private readonly List<(Vector3 start, Vector3 end, float from, float to)> segments = new();
    private readonly List<(float from, float to)> straights = new();
    private readonly Queue<(float distance, Vector2Int junction, Vector2Int heading, bool turned)> arrivals = new();
    private Vector2Int junction;
    private Vector2Int heading;
    private Vector3 end;
    private float length;
    private bool lastWasStraight;

    public bool Begin(Vector3 position, Vector3 forward, Camera view)
    {
        if (city == null)
            return false;

        segments.Clear();
        straights.Clear();
        arrivals.Clear();
        length = 0f;
        lastWasStraight = false;
        heading = Mathf.Abs(forward.x) >= Mathf.Abs(forward.z)
            ? new Vector2Int(forward.x >= 0f ? 1 : -1, 0)
            : new Vector2Int(0, forward.z >= 0f ? 1 : -1);
        Vector2Int start = city.CellAt(position);
        Vector3 axis = Axis(heading);
        junction = start;
        if (Vector3.Dot(position - city.Intersection(start), axis) >= -cornerTrim)
            junction += heading;

        end = Flatten(city.Intersection(junction - heading));
        Append(Flatten(city.Intersection(junction)) - axis * cornerTrim, true);
        city.Begin(view, position);
        city.QueueStreet(junction - heading, heading, false);
        return true;
    }

    public bool Advance(float distance, int turn, bool ending)
    {
        while (arrivals.Count > 0 && distance >= arrivals.Peek().distance)
        {
            var arrival = arrivals.Dequeue();
            if (!ending)
                city.QueueStreet(arrival.junction, arrival.heading, arrival.turned);
        }

        float commitDistance = turn != 0 && !ending ? turnInputDistance : 1.5f;
        if (distance < length - commitDistance)
            return false;

        AppendJunction(ending ? 0 : turn, !ending);
        int obsolete = segments.FindIndex(segment => segment.to >= distance - 90f);
        if (obsolete > 0)
            segments.RemoveRange(0, obsolete);
        straights.RemoveAll(straight => straight.to < distance - 90f);
        return true;
    }

    public bool CanChooseTurn(float distance) => distance >= length - turnInputDistance;

    public bool IsPedestrianInPath(Vector3 front, Vector3 velocity, Vector3 forward, float halfWidth)
        => city.IsPedestrianInPath(front, velocity, forward, halfWidth);

    public void ExtendForEnding(float distance)
    {
        while (length < distance + city.BlockSize)
            AppendJunction(0, false);
    }

    private void AppendJunction(int turn, bool trackArrival)
    {
        Vector3 center = Flatten(city.Intersection(junction));
        if (turn != 0)
        {
            heading = new Vector2Int(heading.y * turn, -heading.x * turn);
            Vector3 entrance = end;
            Vector3 exit = center + Axis(heading) * cornerTrim;
            for (int index = 1; index <= 20; index++)
            {
                float t = index / 20f;
                Append(Vector3.Lerp(Vector3.Lerp(entrance, center, t), Vector3.Lerp(center, exit, t), t), false);
            }
        }
        else
        {
            Append(center + Axis(heading) * cornerTrim, true);
        }

        if (trackArrival)
        {
            city.QueuePavement(junction, heading);
            arrivals.Enqueue((length, junction, heading, turn != 0));
        }

        junction += heading;
        Append(Flatten(city.Intersection(junction)) - Axis(heading) * cornerTrim, true);
    }

    private void Append(Vector3 point, bool straight)
    {
        float size = Vector3.Distance(end, point);
        if (size < 0.001f)
            return;

        segments.Add((end, point, length, length + size));
        if (straight && lastWasStraight)
            straights[^1] = (straights[^1].from, length + size);
        else if (straight)
            straights.Add((length, length + size));

        lastWasStraight = straight;
        end = point;
        length += size;
    }

    public float Project(Vector3 position, float nearDistance)
    {
        position = Flatten(position);
        float distance = nearDistance;
        float best = float.PositiveInfinity;
        foreach (var segment in segments)
        {
            if (segment.to < nearDistance - 7f || segment.from > nearDistance + 10f)
                continue;

            Vector3 delta = segment.end - segment.start;
            float t = Mathf.Clamp01(Vector3.Dot(position - segment.start, delta) / delta.sqrMagnitude);
            float error = (position - (segment.start + delta * t)).sqrMagnitude;
            if (error < best)
            {
                best = error;
                distance = Mathf.Lerp(segment.from, segment.to, t);
            }
        }
        return distance;
    }

    public Vector3 PositionAt(float distance)
    {
        foreach (var segment in segments)
        {
            if (distance <= segment.to)
                return Vector3.Lerp(segment.start, segment.end, Mathf.InverseLerp(segment.from, segment.to, distance));
        }
        return end;
    }

    public Vector3 ForwardAt(float distance)
        => (PositionAt(distance + 0.2f) - PositionAt(distance - 0.2f)).normalized;

    public float StraightAllowance(float distance, out float untilCorner)
    {
        foreach (var straight in straights)
        {
            if (distance < straight.from || distance >= straight.to)
                continue;

            untilCorner = straight.to - distance;
            return Mathf.Clamp01(Mathf.Min(distance - straight.from, untilCorner) / 5f);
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
        float nearest = desiredDistance;
        float best = float.PositiveInfinity;
        foreach (var straight in straights)
        {
            float lower = straight.from + 4f;
            float upper = straight.to - contactOffset - 3f;
            if (lower > upper)
                continue;

            float candidate = Mathf.Clamp(desiredDistance, lower, upper);
            float error = Mathf.Abs(candidate - desiredDistance);
            if (error < best)
            {
                best = error;
                nearest = candidate;
            }
        }
        return nearest;
    }

    internal static Vector3 Axis(Vector2Int direction) => new(direction.x, 0f, direction.y);
    private static Vector3 Flatten(Vector3 position) => new(position.x, 0f, position.z);
}
