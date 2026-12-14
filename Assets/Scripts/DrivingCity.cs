using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DrivingCity : MonoBehaviour
{
    [Header("District")]
    [SerializeField, Min(28f)] private float blockSize = 38f;
    [SerializeField] private float groundOffset = -3.28f;
    [SerializeField, Range(8f, 14f)] private float roadWidth = 10.5f;
    [SerializeField, Min(35f)] private float fogDistance = 64f;
    [SerializeField] private int layoutSeed = 348;
    [SerializeField] private GameObject[] shopFronts;
    [SerializeField] private GameObject middleFloor;
    [SerializeField] private GameObject roof;
    [SerializeField] private GameObject streetLamp;
    [SerializeField] private GameObject tree;

    [Header("Street activity")]
    [SerializeField] private GameObject[] pedestrianPrefabs;
    [SerializeField] private RuntimeAnimatorController walkingController;
    [SerializeField] private GameObject trafficCone;
    [SerializeField, Range(1, 4)] private int walkersPerPavement = 2;
    [SerializeField, Min(2f)] private float redSeconds = 6f;
    [Tooltip("Zero gives each drive a different sequence. Set a number to repeat a test route.")]
    [SerializeField] private int encounterSeed;

    private readonly Dictionary<Vector2Int, GameObject> blocks = new();
    private readonly List<Vector2Int> expiredBlocks = new();
    private readonly List<StreetRequest> requests = new();
    private readonly List<StreetActivity> activities = new();
    private readonly HashSet<Vector2Int> occupiedJunctions = new();
    private readonly HashSet<(Vector2Int, Vector2Int)> occupiedPavements = new();
    private readonly int[] encounterOrder = { 0, 1, 2 };
    private int encounterIndex = 3;
    private System.Random events;
    private System.Random encounterRandom;
    private Camera view;
    private bool initialized;
    private Vector2Int loadedCell;
    private Transform generated;
    private Material asphalt, pavement, paint, grass, metal, red, green, dark, glass;
    private bool previousFog;
    private FogMode previousFogMode;
    private Color previousFogColor;
    private float previousFogStart, previousFogEnd;

    public float BlockSize => blockSize;
    private float GroundY => transform.position.y + groundOffset;
    private float HalfRoad => roadWidth * 0.5f;

    public bool IsPedestrianInPath(Vector3 front, Vector3 velocity, Vector3 forward, float halfWidth)
    {
        float speed = Vector3.Dot(velocity, forward);
        if (speed < 1f)
            return false;

        Vector3 right = Vector3.Cross(Vector3.up, forward);
        foreach (StreetActivity activity in activities)
        {
            if (activity.redRemaining <= 0f)
                continue;

            foreach (Walker walker in activity.walkers)
            {
                Vector3 delta = walker.end - walker.start;
                float length = delta.magnitude;
                if (!walker.crossing || walker.walked >= length)
                    continue;

                float time = Vector3.Dot(walker.body.position - front, forward) / speed;
                if (time < -0.1f || time > 1.5f)
                    continue;

                time = Mathf.Max(0f, time);
                float progress = Mathf.Clamp01((walker.walked + walker.speed * time) / length);
                Vector3 predicted = Vector3.Lerp(walker.start, walker.end, progress);
                if (Mathf.Abs(Vector3.Dot(predicted - (front + velocity * time), right)) < halfWidth + 0.45f)
                    return true;
            }
        }

        return false;
    }

    private sealed class StreetRequest
    {
        public Vector2Int junction;
        public Vector2Int heading;
        public int encounter;
        public bool pavement;
    }

    private sealed class StreetActivity
    {
        public Transform root;
        public Vector2Int junction;
        public (Vector2Int, Vector2Int) pavementKey;
        public bool pavement;
        public Transform redLamp;
        public Transform greenLamp;
        public Vector3 forward;
        public Vector3 stopLine;
        public float redRemaining = -1f;
        public readonly List<Walker> walkers = new();
    }

    private sealed class Walker
    {
        public Transform body;
        public Animator animator;
        public Vector3 start;
        public Vector3 end;
        public float speed;
        public float walked;
        public bool crossing;
    }

    public Vector2Int CellAt(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        return new Vector2Int(Mathf.FloorToInt(offset.x / blockSize), Mathf.FloorToInt(offset.z / blockSize));
    }

    public Vector3 Intersection(Vector2Int cell)
        => new(transform.position.x + cell.x * blockSize, GroundY, transform.position.z + cell.y * blockSize);

    public void Begin(Camera drivingView, Vector3 position)
    {
        view = drivingView;
        if (generated != null)
            return;

        initialized = true;
        int seed = encounterSeed != 0 ? encounterSeed : UnityEngine.Random.Range(1, int.MaxValue);
        encounterRandom = new System.Random(seed);
        events = new System.Random(seed ^ 0x2582);
        generated = new GameObject("Generated City").transform;
        generated.SetParent(transform, false);
        asphalt = MakeMaterial("Asphalt", new Color(0.23f, 0.26f, 0.29f));
        pavement = MakeMaterial("Paving", new Color(0.57f, 0.56f, 0.53f));
        paint = MakeMaterial("Road Paint", new Color(0.91f, 0.90f, 0.82f));
        grass = MakeMaterial("Courtyard", new Color(0.33f, 0.41f, 0.28f));
        metal = MakeMaterial("Signal Housing", new Color(0.13f, 0.17f, 0.18f));
        dark = MakeMaterial("Signal Lens Off", new Color(0.20f, 0.24f, 0.23f));
        glass = MakeMaterial("Facade Glass", new Color(0.16f, 0.29f, 0.37f));
        red = MakeMaterial("Signal Red", new Color(1f, 0.045f, 0.025f), true);
        green = MakeMaterial("Signal Green", new Color(0.07f, 0.94f, 0.25f), true);
        previousFog = RenderSettings.fog;
        previousFogMode = RenderSettings.fogMode;
        previousFogColor = RenderSettings.fogColor;
        previousFogStart = RenderSettings.fogStartDistance;
        previousFogEnd = RenderSettings.fogEndDistance;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.64f, 0.73f, 0.81f);
        RenderSettings.fogStartDistance = fogDistance * 0.48f;
        RenderSettings.fogEndDistance = fogDistance;
        RefreshBlocks(CellAt(position));
        SpawnPavement(CellAt(position), Vector2Int.right);
    }

    public void QueueStreet(Vector2Int corner, Vector2Int direction, bool turned)
    {
        QueuePavement(corner + direction * 2, direction);

        if (!turned)
            return;

        if (encounterIndex == encounterOrder.Length)
        {
            for (int index = encounterOrder.Length - 1; index > 0; index--)
            {
                int selected = encounterRandom.Next(index + 1);
                (encounterOrder[index], encounterOrder[selected]) = (encounterOrder[selected], encounterOrder[index]);
            }
            encounterIndex = 0;
        }

        requests.Add(new StreetRequest
        {
            junction = corner,
            heading = direction,
            encounter = encounterOrder[encounterIndex++]
        });
    }

    public void QueuePavement(Vector2Int corner, Vector2Int direction)
    {
        var key = PavementKey(corner, direction);
        if (!occupiedPavements.Contains(key))
            requests.Add(new StreetRequest { junction = corner, heading = direction, pavement = true });
    }

    private void LateUpdate()
    {
        if (view == null || generated == null)
            return;

        Vector3 eye = view.transform.position;
        Vector2Int cell = CellAt(eye);
        if (cell != loadedCell)
            RefreshBlocks(cell);

        for (int index = requests.Count - 1; index >= 0; index--)
        {
            StreetRequest request = requests[index];
            if (Vector3.Distance(eye, Intersection(request.junction)) > blockSize * 3.5f ||
                TryPlace(request))
                requests.RemoveAt(index);
        }

        for (int index = activities.Count - 1; index >= 0; index--)
        {
            StreetActivity activity = activities[index];
            if (Vector3.Distance(eye, activity.root.position) > fogDistance + blockSize * 1.6f)
            {
                if (activity.pavement)
                    occupiedPavements.Remove(activity.pavementKey);
                else
                    occupiedJunctions.Remove(activity.junction);
                Destroy(activity.root.gameObject);
                activities.RemoveAt(index);
                continue;
            }
            UpdateActivity(activity, eye);
        }
    }

    private bool TryPlace(StreetRequest request)
    {
        Vector3 axis = CityDrivingRoute.Axis(request.heading);
        if (request.pavement)
        {
            if (occupiedPavements.Contains(PavementKey(request.junction, request.heading)))
                return true;

            return SpawnPavement(request.junction, request.heading, true);
        }

        for (int ahead = 1; ahead <= 3; ahead++)
        {
            Vector2Int street = request.junction + request.heading * ahead;
            if (occupiedJunctions.Contains(street))
                continue;

            Vector3 point = Intersection(street) - axis * (request.encounter == 0 ? HalfRoad + 1.2f : 16f);
            if (Vector3.Dot(point - view.transform.position, axis) < 14f ||
                !HiddenArea(point, axis, 4f, HalfRoad + 1.4f))
                continue;

            SpawnEncounter(street, point, axis, request.encounter);
            return true;
        }
        return false;
    }

    private bool HiddenArea(Vector3 center, Vector3 forward, float halfLength, float halfWidth)
    {
        Vector3 eye = view.transform.position;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            Vector3 point = center + right * (x * halfWidth) + forward * (z * halfLength);
            for (float height = 0.5f; height <= 4.5f; height += 2f)
            {
                Vector3 delta = point + Vector3.up * height - eye;
                if (delta.magnitude >= fogDistance + 2f)
                    continue;

                Vector3 viewport = view.WorldToViewportPoint(eye + delta);
                if (viewport.z <= 0f || viewport.x < -0.12f || viewport.x > 1.12f ||
                    viewport.y < -0.12f || viewport.y > 1.12f)
                    continue;

                // Nearby moving obstacles are not reliable cover. Only the permanent buildings count.
                if (!Physics.Raycast(eye, delta.normalized, out RaycastHit hit,
                    delta.magnitude - 0.35f, ~0, QueryTriggerInteraction.Ignore) ||
                    hit.collider.gameObject.name != "Building Occluder")
                    return false;
            }
        }
        return true;
    }

    private bool SpawnPavement(Vector2Int corner, Vector2Int heading, bool requireHidden = false)
    {
        var key = PavementKey(corner, heading);
        if (occupiedPavements.Contains(key))
            return true;

        Vector3 axis = CityDrivingRoute.Axis(heading);
        Vector3 right = Vector3.Cross(Vector3.up, axis);
        Vector3 crossing = Intersection(corner);
        StreetActivity activity = null;
        for (int side = -1; side <= 1; side += 2)
        for (int index = 0; index < walkersPerPavement; index++)
        {
            Vector3 edge = crossing + right * (side * (HalfRoad + 1.25f)) + Vector3.up * 0.14f;
            Vector3 start = edge + axis * (HalfRoad + 2f);
            Vector3 end = edge + axis * (blockSize - HalfRoad - 2f);
            if ((index + side) % 2 == 0)
                (start, end) = (end, start);

            float progress = (index + 1f) / (walkersPerPavement + 1f);
            if (requireHidden && !HiddenArea(Vector3.Lerp(start, end, progress), axis, 0.8f, 0.6f))
                continue;

            if (activity == null)
            {
                activity = NewActivity("Sidewalk pedestrians", crossing + axis * (blockSize * 0.5f));
                activity.pavement = true;
                activity.pavementKey = key;
            }
            AddWalker(activity, start, end, false, progress);
        }

        return activity != null && occupiedPavements.Add(key);
    }

    private static (Vector2Int, Vector2Int) PavementKey(Vector2Int corner, Vector2Int heading)
        => heading.x < 0 || heading.y < 0 ? (corner + heading, -heading) : (corner, heading);

    private void SpawnEncounter(Vector2Int street, Vector3 point, Vector3 axis, int kind)
    {
        occupiedJunctions.Add(street);
        Vector3 right = Vector3.Cross(Vector3.up, axis);
        var activity = NewActivity(kind == 0 ? "Pedestrian red light" : kind == 1 ? "Fallen roadside tree" : "Roadwork cones", point);
        activity.junction = street;
        if (kind == 0)
        {
            activity.forward = axis;
            activity.stopLine = point - axis * 1.7f;
            Vector3 pole = point + right * (HalfRoad + 0.75f) + Vector3.up * 0.15f;
            Box("Signal pole", activity.root, pole + Vector3.up * 1.75f, new Vector3(0.14f, 3.5f, 0.14f), metal);
            Vector3 lamp = pole + Vector3.up * 3.0f - right * 0.44f;
            Quaternion rotation = Quaternion.LookRotation(-axis);
            Box("Signal housing", activity.root, lamp + Vector3.up * 0.42f, new Vector3(0.62f, 1.35f, 0.26f), metal, rotation);
            Transform lenses = new GameObject("Red").transform;
            lenses.SetParent(activity.root, false);
            activity.redLamp = lenses;
            Box("Red lens", lenses, lamp + Vector3.up * 0.82f - axis * 0.15f, new Vector3(0.40f, 0.36f, 0.08f), red, rotation);
            Box("Amber lens", activity.root, lamp + Vector3.up * 0.41f - axis * 0.15f, new Vector3(0.40f, 0.36f, 0.08f), dark, rotation);
            activity.greenLamp = Box("Green lens", activity.root, lamp - axis * 0.15f,
                new Vector3(0.40f, 0.36f, 0.08f), green, rotation);
            activity.greenLamp.gameObject.SetActive(false);
            for (int index = 0; index < 3; index++)
            {
                int side = index == 1 ? 1 : -1;
                Vector3 start = point + right * (side * (HalfRoad + 0.95f)) +
                    axis * ((index - 1) * 0.95f) + Vector3.up * 0.02f;
                AddWalker(activity, start, start - right * (side * (roadWidth + 1.9f)), true, 0f);
            }
            return;
        }

        float lane = events.Next(2) == 0 ? -1f : 1f;
        Vector3 laneCenter = point + right * lane * (roadWidth / 3f);
        if (kind == 1 && tree != null)
        {
            var fallen = Instantiate(tree, laneCenter + Vector3.up * 0.35f,
                Quaternion.LookRotation(axis) * Quaternion.Euler(0f, 0f, -lane * 90f), activity.root);
            DisableColliders(fallen);
            PhysicalObstacle(activity.root, laneCenter + Vector3.up * 0.35f, axis,
                new Vector3(2.45f, 0.7f, 1.15f));
        }
        else
        {
            for (int index = -1; index <= 1; index++)
            {
                Vector3 location = laneCenter + axis * (index * 1.6f) + right * (index * 0.45f);
                if (trafficCone != null)
                {
                    var cone = Instantiate(trafficCone, location, Quaternion.LookRotation(axis), activity.root);
                    DisableColliders(cone);
                }
                else
                    Box("Cone", activity.root, location + Vector3.up * 0.32f, new Vector3(0.32f, 0.64f, 0.32f), red);
                PhysicalObstacle(activity.root, location + Vector3.up * 0.30f, axis, new Vector3(0.48f, 0.60f, 0.48f));
            }
        }
    }

    private StreetActivity NewActivity(string label, Vector3 position)
    {
        Transform root = new GameObject(label).transform;
        root.SetParent(generated, false);
        root.position = position;
        var activity = new StreetActivity { root = root };
        activities.Add(activity);
        return activity;
    }

    private void AddWalker(StreetActivity activity, Vector3 start, Vector3 end, bool crossing, float progress)
    {
        if (pedestrianPrefabs == null || pedestrianPrefabs.Length == 0)
            return;

        GameObject prefab = pedestrianPrefabs[events.Next(pedestrianPrefabs.Length)];
        if (prefab == null)
            return;

        var person = Instantiate(prefab, Vector3.Lerp(start, end, progress), Quaternion.LookRotation(end - start), activity.root);
        person.name = crossing ? "Crossing pedestrian" : "Sidewalk pedestrian";
        DisableColliders(person);
        Animator animator = person.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (walkingController != null)
                animator.runtimeAnimatorController = walkingController;
            animator.applyRootMotion = false;
            animator.speed = crossing ? 0f : 1f;
        }
        activity.walkers.Add(new Walker
        {
            body = person.transform,
            animator = animator,
            start = start,
            end = end,
            speed = crossing ? (roadWidth + 1.9f) / Mathf.Max(2f, redSeconds) : 1.2f + (float)events.NextDouble() * 0.35f,
            walked = Vector3.Distance(start, end) * progress,
            crossing = crossing
        });
    }

    private void UpdateActivity(StreetActivity activity, Vector3 eye)
    {
        if (activity.redLamp != null)
        {
            if (activity.redRemaining < 0f &&
                Vector3.Distance(eye, activity.stopLine) < 25f &&
                Vector3.Dot(activity.stopLine - eye, activity.forward) > 0f)
            {
                activity.redRemaining = redSeconds + 0.7f;
            }
            if (activity.redRemaining > 0f)
            {
                activity.redRemaining = Mathf.Max(0f, activity.redRemaining - Time.deltaTime);
                if (activity.redRemaining <= 0f)
                {
                    activity.redLamp.gameObject.SetActive(false);
                    activity.greenLamp.gameObject.SetActive(true);
                }
            }
        }

        foreach (Walker walker in activity.walkers)
        {
            if (walker.crossing && activity.redRemaining < 0f)
                continue;

            float length = Vector3.Distance(walker.start, walker.end);
            walker.walked += walker.speed * Time.deltaTime;
            float progress = walker.crossing
                ? Mathf.Clamp01(walker.walked / length)
                : Mathf.PingPong(walker.walked / length, 1f);
            Vector3 position = Vector3.Lerp(walker.start, walker.end, progress);
            Vector3 motion = position - walker.body.position;
            walker.body.position = position;
            if (motion.sqrMagnitude > 0.000001f)
                walker.body.rotation = Quaternion.RotateTowards(walker.body.rotation,
                    Quaternion.LookRotation(motion), 260f * Time.deltaTime);
            if (walker.animator != null && walker.crossing)
                walker.animator.speed = progress < 1f ? 1f : 0f;
        }
    }

    private void RefreshBlocks(Vector2Int center)
    {
        loadedCell = center;
        int radius = Mathf.Max(2, Mathf.CeilToInt((fogDistance + 5f) / blockSize));
        for (int x = -radius; x <= radius; x++)
        for (int z = -radius; z <= radius; z++)
        {
            Vector2Int cell = center + new Vector2Int(x, z);
            if (!blocks.ContainsKey(cell))
                BuildBlock(cell);
        }

        expiredBlocks.Clear();
        foreach (var block in blocks)
        {
            Vector2Int offset = block.Key - center;
            if (Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) > radius + 1)
                expiredBlocks.Add(block.Key);
        }
        foreach (Vector2Int expired in expiredBlocks)
        {
            Destroy(blocks[expired]);
            blocks.Remove(expired);
        }
    }

    private void BuildBlock(Vector2Int cell)
    {
        Transform block = new GameObject($"Block {cell.x}, {cell.y}").transform;
        block.SetParent(generated, false);
        Vector3 origin = Intersection(cell);
        block.position = origin;
        blocks.Add(cell, block.gameObject);
        float interior = blockSize - roadWidth;
        float center = blockSize * 0.5f;
        Box("Street surface", block, origin + new Vector3(center, -0.11f, center),
            new Vector3(blockSize, 0.20f, blockSize), asphalt);
        Box("Pavement and curb", block, origin + new Vector3(center, 0.06f, center),
            new Vector3(interior, 0.15f, interior), pavement);
        Box("Courtyard", block, origin + new Vector3(center, 0.135f, center),
            new Vector3(interior - 4.4f, 0.025f, interior - 4.4f), grass);
        PaintBlock(block, origin);

        var rng = new System.Random(unchecked(layoutSeed ^ (cell.x * 73856093) ^ (cell.y * 19349663)));
        var facadeVertices = new List<Vector3>();
        var facadeFaces = new List<int>();
        bool park = rng.Next(6) == 0;
        for (int index = 0; index < 4; index++)
        {
            Vector3 plot = origin + new Vector3(center + (index % 2 == 0 ? -1f : 1f) * interior * 0.23f,
                0.15f, center + (index < 2 ? -1f : 1f) * interior * 0.23f);
            if (park && index < 3 && tree != null)
            {
                Instantiate(tree, plot, Quaternion.Euler(0f, rng.Next(360), 0f), block);
                continue;
            }
            float width = interior * (0.26f + (float)rng.NextDouble() * 0.085f);
            BuildBuilding(block, plot, rng, index, width, facadeVertices, facadeFaces);
        }
        if (facadeFaces.Count > 0)
            MakeMesh(block, "Facade windows", facadeVertices, facadeFaces, glass);

        if (tree != null && rng.Next(4) != 0)
        {
            Vector3 planter = origin + new Vector3(center, 0.15f, HalfRoad + 3.1f);
            Box("Planter", block, planter + Vector3.up * 0.08f, new Vector3(1.8f, 0.20f, 1.8f), grass);
            var streetTree = Instantiate(tree, planter + Vector3.up * 0.18f, Quaternion.identity, block);
            streetTree.transform.localScale *= 0.72f;
        }

        if (streetLamp != null)
        {
            Instantiate(streetLamp, origin + new Vector3(HalfRoad + 0.6f, 0.15f, HalfRoad + 0.65f),
                Quaternion.Euler(0f, 180f, 0f), block);
            Instantiate(streetLamp, origin + new Vector3(blockSize - HalfRoad - 0.6f, 0.15f, blockSize - HalfRoad - 0.65f),
                Quaternion.identity, block);
        }
    }

    private void BuildBuilding(Transform block, Vector3 position, System.Random rng, int index, float width,
        List<Vector3> facadeVertices, List<int> facadeFaces)
    {
        int floors = rng.Next(1, 4);
        Quaternion facing = Quaternion.Euler(0f, (index / 2) * 180f, 0f);
        GameObject shop = shopFronts != null && shopFronts.Length > 0
            ? shopFronts[rng.Next(shopFronts.Length)] : null;
        if (shop == null)
            return;

        float height = PlaceModule(shop, block, position, facing, width, 3.5f);
        for (int floor = 0; floor < floors && middleFloor != null; floor++)
            height += PlaceModule(middleFloor, block, position + Vector3.up * height, facing, width, 2.6f);
        if (roof != null)
            height += PlaceModule(roof, block, position + Vector3.up * height, facing, width, 1.15f);

        Vector3 buildingCenter = position - block.position;
        int columns = width > 8.7f ? 3 : 2;
        for (int face = 0; face < 4; face++)
        {
            Vector3 normal = Quaternion.Euler(0f, face * 90f, 0f) * Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, normal);
            for (int floor = 0; floor <= floors; floor++)
            for (int column = 0; column < columns; column++)
            {
                Vector3 window = buildingCenter + normal * (width * 0.5f + 0.025f) +
                    across * ((column + 0.5f - columns * 0.5f) * width * 0.73f / columns) +
                    Vector3.up * (floor == 0 ? 1.63f : 2.2f + floor * 2.6f);
                Vector3 horizontal = across * (width * (floor == 0 ? 0.31f : 0.23f) / columns);
                Vector3 vertical = Vector3.up * (floor == 0 ? 0.94f : 0.68f);
                Quad(facadeVertices, facadeFaces, window - horizontal - vertical,
                    window + horizontal - vertical, window + horizontal + vertical, window - horizontal + vertical);
            }
        }

        GameObject collision = new GameObject("Building Occluder");
        collision.transform.SetParent(block, false);
        collision.transform.position = position + Vector3.up * (height * 0.5f);
        collision.AddComponent<BoxCollider>().size = new Vector3(width * 0.94f, height, width * 0.94f);
    }

    private static float PlaceModule(GameObject prefab, Transform block, Vector3 position,
        Quaternion rotation, float width, float height)
    {
        var part = Instantiate(prefab, position, rotation, block);
        Renderer[] renderers = part.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return 0f;

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);
        Vector3 scale = new(width / Mathf.Max(0.1f, bounds.size.x),
            height / Mathf.Max(0.1f, bounds.size.y), width / Mathf.Max(0.1f, bounds.size.z));
        Vector3 offset = bounds.center - position;
        offset.y = bounds.min.y - position.y;
        part.transform.localScale = Vector3.Scale(part.transform.localScale, scale);
        part.transform.position -= Vector3.Scale(offset, scale);
        DisableColliders(part);
        return height;
    }

    private void PaintBlock(Transform block, Vector3 origin)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        void Mark(float x, float z, float width, float depth)
        {
            Quad(vertices, triangles,
                new Vector3(x - width * 0.5f, 0.001f, z - depth * 0.5f),
                new Vector3(x - width * 0.5f, 0.001f, z + depth * 0.5f),
                new Vector3(x + width * 0.5f, 0.001f, z + depth * 0.5f),
                new Vector3(x + width * 0.5f, 0.001f, z - depth * 0.5f));
        }

        for (float distance = HalfRoad + 6f; distance <= blockSize - HalfRoad - 5f; distance += 5.5f)
        {
            Mark(distance, roadWidth / 6f, 2.2f, 0.09f);
            Mark(distance, -roadWidth / 6f, 2.2f, 0.09f);
            Mark(roadWidth / 6f, distance, 0.09f, 2.2f);
            Mark(-roadWidth / 6f, distance, 0.09f, 2.2f);
        }
        for (int side = -1; side <= 1; side += 2)
        for (float stripe = -HalfRoad + 0.6f; stripe < HalfRoad - 0.3f; stripe += 0.95f)
        {
            float edge = side * (HalfRoad + 1.2f);
            Mark(edge, stripe, 2.25f, 0.42f);
            Mark(stripe, edge, 0.42f, 2.25f);
        }

        MakeMesh(block, "Crosswalks and lane markings", vertices, triangles, paint);
    }

    private static void Quad(List<Vector3> vertices, List<int> triangles,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int index = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        triangles.AddRange(new[] { index, index + 1, index + 2, index, index + 2, index + 3 });
    }

    private static void MakeMesh(Transform block, string label, List<Vector3> vertices,
        List<int> triangles, Material material)
    {
        var markings = new GameObject(label);
        markings.transform.SetParent(block, false);
        Mesh mesh = new() { name = label };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        markings.AddComponent<MeshFilter>().sharedMesh = mesh;
        markings.AddComponent<MeshRenderer>().sharedMaterial = material;
        markings.AddComponent<DrivingCityMesh>().Mesh = mesh;
    }

    private static Transform Box(string label, Transform parent, Vector3 position, Vector3 size,
        Material material, Quaternion rotation = default)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = label;
        box.transform.SetParent(parent, false);
        box.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        var collider = box.GetComponent<BoxCollider>();
        collider.enabled = false;
        Destroy(collider);
        return box.transform;
    }

    private static void PhysicalObstacle(Transform parent, Vector3 position, Vector3 forward, Vector3 size)
    {
        var obstacle = new GameObject("Obstacle collider").transform;
        obstacle.SetParent(parent, false);
        obstacle.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        obstacle.gameObject.AddComponent<BoxCollider>().size = size;
    }

    private static void DisableColliders(GameObject instance)
    {
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>())
            collider.enabled = false;
    }

    private static Material MakeMaterial(string label, Color color, bool luminous = false)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label, color = color };
        material.SetFloat("_Smoothness", 0.12f);
        if (luminous)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color);
        }
        return material;
    }

    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying)
            return;

        Gizmos.color = new Color(0.30f, 0.87f, 0.94f, 0.8f);
        Vector3 height = Vector3.up * 0.08f;
        for (int line = -2; line <= 2; line++)
        {
            Gizmos.DrawLine(Intersection(new Vector2Int(line, -2)) + height,
                Intersection(new Vector2Int(line, 2)) + height);
            Gizmos.DrawLine(Intersection(new Vector2Int(-2, line)) + height,
                Intersection(new Vector2Int(2, line)) + height);
        }
    }

    private void OnDestroy()
    {
        if (!initialized)
            return;

        RenderSettings.fog = previousFog;
        RenderSettings.fogMode = previousFogMode;
        RenderSettings.fogColor = previousFogColor;
        RenderSettings.fogStartDistance = previousFogStart;
        RenderSettings.fogEndDistance = previousFogEnd;
        foreach (Material material in new[] { asphalt, pavement, paint, grass, metal, red, green, dark, glass })
            Destroy(material);
        if (generated != null)
            Destroy(generated.gameObject);
    }
}
