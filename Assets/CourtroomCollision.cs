using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(550)]
[DisallowMultipleComponent]
public sealed class CourtroomCollision : MonoBehaviour
{
    [SerializeField] private Transform[] extraCharacters;
    [SerializeField] private Transform[] extraFurniture;
    [SerializeField, Range(.035f, .25f)] private float wallClearance = .08f;

    private readonly List<Character> characters = new List<Character>();
    private readonly Dictionary<Transform, BoxCollider> furniture =
        new Dictionary<Transform, BoxCollider>();
    private readonly List<Transform> boundaries = new List<Transform>();
    private readonly RaycastHit[] seatHits = new RaycastHit[24];
    private readonly Dictionary<Transform, Vector3> originalPositions =
        new Dictionary<Transform, Vector3>();

    private Transform shapes, woodwork, cast;
    private CharacterController player;
    private Mesh sampledMesh;
    private float left, right, back, front;
    private bool roomFound;
    private float nextScan;
    private int playerLayer;
    private bool oldDetectCollisions;
    private LayerMask oldExcludedLayers;

    private void Start()
    {
        shapes = new GameObject("Courtroom Collision Shapes").transform;
        shapes.SetParent(transform, false);
        sampledMesh = new Mesh { name = "Courtroom Character Pose" };
        woodwork = transform.Find("Woodwork");
        cast = transform.Find("Courtroom Ensemble");

        ReadWalls();
        BindPlayer();
        ScanObjects();
        UpdateCharacters(true);
        Physics.SyncTransforms();
    }

    private void LateUpdate()
    {
        if (shapes == null) return;
        if (player == null) BindPlayer();

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .5f;
            ScanObjects();
        }

        if (UpdateCharacters(false))
            Physics.SyncTransforms();
    }

    private void BindPlayer()
    {
        Transform body = transform.Find("Defendant Player");
        if (body == null || !body.TryGetComponent(out player)) return;

        playerLayer = body.gameObject.layer;
        oldDetectCollisions = player.detectCollisions;
        oldExcludedLayers = player.excludeLayers;
        player.detectCollisions = true;
        player.excludeLayers = oldExcludedLayers.value & ~(1 << playerLayer);

        foreach (Collider proxy in shapes.GetComponentsInChildren<Collider>(true))
            ConfigureProxy(proxy);
    }

    private void ReadWalls()
    {
        Transform room = transform.Find("Room");
        if (room == null) return;

        left = back = float.NegativeInfinity;
        right = front = float.PositiveInfinity;

        foreach (Transform part in room)
        {
            switch (part.name)
            {
                case "Side Wall":
                case "Rear Wall":
                case "Front Wall":
                case "Floor":
                    break;
                default:
                    continue;
            }

            if (!part.TryGetComponent(out MeshFilter mesh) || mesh.sharedMesh == null)
                continue;

            Bounds bounds = TransformBounds(part, mesh.sharedMesh.bounds, transform);

            switch (part.name)
            {
                case "Side Wall":
                    if (bounds.center.x < 0f) left = Mathf.Max(left, bounds.max.x);
                    else right = Mathf.Min(right, bounds.min.x);
                    break;
                case "Rear Wall":
                    back = Mathf.Max(back, bounds.max.z);
                    break;
                case "Front Wall":
                    front = Mathf.Min(front, bounds.min.z);
                    break;
            }

            boundaries.Add(part);
        }

        roomFound = !float.IsInfinity(left) && !float.IsInfinity(right) &&
            !float.IsInfinity(back) && !float.IsInfinity(front) &&
            right - left > 1f && front - back > 1f;

        if (!roomFound)
            Debug.LogWarning("牆面定位需要 Room 下的 Side Wall、Rear Wall、Front Wall。", this);
    }

    private void ScanObjects()
    {
        bool added = false;
        foreach (Transform wall in boundaries)
            added |= AddFurniture(wall, false);

        if (woodwork != null)
        {
            foreach (Transform prop in woodwork)
            {
                if (IsTable(prop.name) || prop.name == "Judge Bench" ||
                    prop.name == "Judge Counter" || prop.name == "Gallery Rail")
                {
                    added |= AddFurniture(prop, false);
                }
            }
        }

        Transform imported = transform.Find("Imported Courtroom Props");
        if (imported != null)
        {
            foreach (Transform prop in imported)
            {
                if (IsTable(prop.name) || prop.name.Contains("Chair"))
                    added |= AddFurniture(prop, false);
            }
        }

        if (extraFurniture != null)
            foreach (Transform prop in extraFurniture) added |= AddFurniture(prop, true);

        added |= AddCharacter(transform.Find("Judge"));
        added |= AddCharacter(transform.Find("Defense Lawyer"));
        added |= AddCharacter(transform.Find("Prosecutor"));
        added |= AddCharacter(transform.Find("Court Clerk"));
        added |= AddCharacter(transform.Find("Clerk"));

        if (cast != null)
        {
            added |= AddCharacter(cast.Find("Victim"));
            added |= AddCharacter(cast.Find("Family Member"));

            Transform audience = cast.Find("Jury");
            if (audience != null)
                foreach (Transform actor in audience) added |= AddCharacter(actor);
        }

        if (extraCharacters != null)
            foreach (Transform actor in extraCharacters) added |= AddCharacter(actor);

        foreach (KeyValuePair<Transform, BoxCollider> prop in furniture)
            prop.Value.enabled = prop.Key != null && prop.Key.gameObject.activeInHierarchy;

        if (added) Physics.SyncTransforms();
    }

    private static bool IsTable(string name)
    {
        return name.Contains("Desk") || name.Contains("Table") ||
            name == "Witness Stand" || name.Contains("桌");
    }

    private bool AddFurniture(Transform item, bool explicitItem)
    {
        if (item == null || !item.gameObject.activeInHierarchy || furniture.ContainsKey(item) ||
            item == transform || item.name == "Defendant Seat" ||
            item.gameObject.scene != gameObject.scene ||
            shapes.IsChildOf(item))
            return false;

        if (!ReadMeshBounds(item, transform, out Bounds box)) return false;
        if (explicitItem) MoveInside(item, ref box);

        BoxCollider collider = NewShape(item.name + " Solid").AddComponent<BoxCollider>();
        collider.center = box.center;
        collider.size = box.size;
        ConfigureProxy(collider);
        furniture.Add(item, collider);
        return true;
    }

    private bool AddCharacter(Transform actor)
    {
        if (actor == null || !actor.gameObject.activeInHierarchy ||
            actor.gameObject.scene != gameObject.scene || actor == transform ||
            shapes.IsChildOf(actor) || actor.name == "Defendant Player")
            return false;

        foreach (Character existing in characters)
            if (existing.Root == actor) return false;

        if (actor.GetComponentInChildren<Renderer>() == null) return false;

        CapsuleCollider body = NewShape(actor.name + " Body").AddComponent<CapsuleCollider>();
        body.height = 1.72f;
        body.radius = .30f;
        ConfigureProxy(body);

        var character = new Character(actor, body);
        characters.Add(character);
        PlaceCharacter(character, true);
        return true;
    }

    private bool UpdateCharacters(bool measure)
    {
        bool moved = false;
        foreach (Character character in characters)
        {
            bool active = character.Root != null && character.Root.gameObject.activeInHierarchy;
            character.Body.enabled = active;
            if (active) moved |= PlaceCharacter(character, measure);
        }
        return moved;
    }

    private bool PlaceCharacter(Character character, bool measure)
    {
        Transform actor = character.Root;
        Vector3 origin = transform.InverseTransformPoint(actor.position);
        bool closeToWall = roomFound &&
            (origin.x - left < character.Reach || right - origin.x < character.Reach ||
             origin.z - back < character.Reach || front - origin.z < character.Reach);

        bool moved = false;
        if (measure || closeToWall)
        {
            if (ReadActorBounds(character, out Bounds bounds))
            {
                character.Reach = Mathf.Max(.95f,
                    Mathf.Max(Mathf.Abs(bounds.min.x - origin.x), Mathf.Abs(bounds.max.x - origin.x),
                        Mathf.Abs(bounds.min.z - origin.z), Mathf.Abs(bounds.max.z - origin.z)) + .24f);

                moved = MoveInside(actor, ref bounds);
                origin = transform.InverseTransformPoint(actor.position);
            }
        }

        Vector3 middle = origin + Vector3.up * .86f;
        if (character.Hips != null)
        {
            Vector3 hips = transform.InverseTransformPoint(character.Hips.position);
            Vector3 offset = Vector3.ClampMagnitude(
                new Vector3(hips.x - origin.x, 0f, hips.z - origin.z), .30f);

            middle += offset;
        }

        if (roomFound)
        {
            middle.x = Mathf.Clamp(middle.x, left + .31f, right - .31f);
            middle.z = Mathf.Clamp(middle.z, back + .31f, front - .31f);
        }

        if (character.Body.transform.localPosition != middle)
        {
            character.Body.transform.localPosition = middle;
            moved = true;
        }

        return moved;
    }

    private bool MoveInside(Transform item, ref Bounds bounds)
    {
        if (!roomFound || bounds.size.x > right - left - 2f * wallClearance ||
            bounds.size.z > front - back - 2f * wallClearance)
            return false;

        Vector3 correction = new Vector3(
            Mathf.Clamp(0f, left + wallClearance - bounds.min.x,
                right - wallClearance - bounds.max.x),
            0f,
            Mathf.Clamp(0f, back + wallClearance - bounds.min.z,
                front - wallClearance - bounds.max.z));

        if (correction.sqrMagnitude < .000001f) return false;

        if (!originalPositions.ContainsKey(item)) originalPositions.Add(item, item.localPosition);
        item.position += transform.TransformVector(correction);
        bounds.center += correction;
        return true;
    }

    private bool ReadActorBounds(Character character, out Bounds result)
    {
        bool found = false;
        result = default;

        foreach (SkinnedMeshRenderer skin in character.Skins)
        {
            if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy ||
                skin.sharedMesh == null)
                continue;

            skin.BakeMesh(sampledMesh, false);
            if (sampledMesh.vertexCount == 0) continue;
            sampledMesh.RecalculateBounds();

            Bounds bounds = TransformBounds(skin.transform, sampledMesh.bounds, transform);
            if (found) result.Encapsulate(bounds);
            else result = bounds;
            found = true;
        }

        return found || ReadMeshBounds(character.Root, transform, out result);
    }

    private static bool ReadMeshBounds(Transform item, Transform space, out Bounds result)
    {
        bool found = false;
        result = default;

        foreach (MeshFilter mesh in item.GetComponentsInChildren<MeshFilter>())
        {
            if (mesh.sharedMesh == null || !mesh.TryGetComponent(out MeshRenderer renderer) ||
                !renderer.enabled)
                continue;

            Bounds bounds = TransformBounds(mesh.transform, mesh.sharedMesh.bounds, space);
            if (found) result.Encapsulate(bounds);
            else result = bounds;
            found = true;
        }

        return found;
    }

    private static Bounds TransformBounds(Transform owner, Bounds bounds, Transform space)
    {
        Matrix4x4 matrix = space.worldToLocalMatrix * owner.localToWorldMatrix;
        Vector3 e = bounds.extents;
        Vector3 x = matrix.MultiplyVector(Vector3.right * e.x);
        Vector3 y = matrix.MultiplyVector(Vector3.up * e.y);
        Vector3 z = matrix.MultiplyVector(Vector3.forward * e.z);
        Vector3 size = new Vector3(
            Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
            Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
            Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 2f;

        return new Bounds(matrix.MultiplyPoint3x4(bounds.center), size);
    }

    private GameObject NewShape(string name)
    {
        var shape = new GameObject(name);
        shape.transform.SetParent(shapes, false);
        return shape;
    }

    private void ConfigureProxy(Collider proxy)
    {
        proxy.gameObject.layer = playerLayer;
        proxy.isTrigger = false;
        proxy.includeLayers = 1 << playerLayer;
        proxy.layerOverridePriority = 10;
    }

    public bool CanReachSeat(CharacterController walker, Transform seat)
    {
        if (!isActiveAndEnabled || shapes == null || walker == null || seat == null)
            return true;

        Vector3 origin = walker.transform.position + transform.up * .69f;
        Vector3 end = seat.position + transform.up * .69f;
        Vector3 direction = end - origin;
        float distance = direction.magnitude;
        if (distance < .02f) return true;

        RaycastHit[] hits = seatHits;
        int count = Physics.SphereCastNonAlloc(origin, .14f, direction / distance,
            hits, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        if (count == hits.Length)
        {
            hits = Physics.SphereCastAll(origin, .14f, direction / distance, distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            Transform obstacle = hit.collider.transform;
            if (obstacle.IsChildOf(walker.transform) || obstacle.IsChildOf(seat)) continue;

            if (obstacle.IsChildOf(shapes) ||
                !Physics.GetIgnoreLayerCollision(walker.gameObject.layer, hit.collider.gameObject.layer))
                return false;
        }

        return true;
    }

    private void OnDisable()
    {
        if (shapes != null) shapes.gameObject.SetActive(false);
        RestorePlayerLayers();
    }

    private void OnEnable()
    {
        if (shapes == null) return;
        shapes.gameObject.SetActive(true);
        if (player != null)
        {
            player.detectCollisions = true;
            player.excludeLayers = oldExcludedLayers.value & ~(1 << playerLayer);
        }
    }

    private void RestorePlayerLayers()
    {
        if (player != null)
        {
            player.detectCollisions = oldDetectCollisions;
            player.excludeLayers = oldExcludedLayers;
        }
    }

    private void OnDestroy()
    {
        foreach (KeyValuePair<Transform, Vector3> entry in originalPositions)
            if (entry.Key != null) entry.Key.localPosition = entry.Value;

        if (shapes != null) Destroy(shapes.gameObject);
        if (sampledMesh != null) Destroy(sampledMesh);
    }

    private sealed class Character
    {
        public readonly Transform Root, Hips;
        public readonly CapsuleCollider Body;
        public readonly SkinnedMeshRenderer[] Skins;
        public float Reach = .95f;

        public Character(Transform root, CapsuleCollider body)
        {
            Root = root;
            Body = body;
            Skins = root.GetComponentsInChildren<SkinnedMeshRenderer>();

            foreach (Transform item in root.GetComponentsInChildren<Transform>())
            {
                if (item.name != "genSuit_Hips" && item.name != "Hips") continue;
                Hips = item;
                break;
            }
        }
    }
}