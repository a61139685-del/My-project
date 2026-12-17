using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(340)]
[DisallowMultipleComponent]
public sealed class CourtroomPolish : MonoBehaviour
{
    [Header("第一人稱")]
    [SerializeField, Range(1.35f, 1.60f)] private float walkingEyeHeight = 1.49f;

    [Header("場景")]
    [SerializeField, Range(.75f, 1.5f)] private float lightBrightness = 1f;

    [Tooltip("將穿出牆面的桌椅或道具根物件放進來。")]
    [SerializeField] private Transform[] extraFurniture;

    [Tooltip("選填。可拖入場景原先的 Directional Light。")]
    [SerializeField] private Light[] originalSceneLights;

    private readonly Dictionary<Transform, Vector3> moved =
        new Dictionary<Transform, Vector3>();
    private readonly List<Collider> createdColliders = new List<Collider>();
    private readonly List<Light> muted = new List<Light>();
    private readonly Dictionary<Camera, float> clipPlanes =
        new Dictionary<Camera, float>();

    private const float SeatedEye = 1.22f;
    private const float OriginalWalkingEye = 1.64f;
    private const float WallGap = .035f;

    private Transform room, lamps, trial, playerEye, foyerEye;
    private CharacterController player, foyerPlayer;
    private Light interiorFill;
    private float oldFoyerEye, nextFoyerCheck;
    private bool hasRoom, prepared, changedAmbient;
    private float left, right, back, front, floor, ceiling;
    private AmbientMode oldAmbient;
    private Color oldSky, oldWall, oldGround;
    private float oldHeight, oldRadius, oldSkin, oldStep, oldEye;
    private Vector3 oldCenter;

    private void Start()
    {
        room = transform.Find("Room");
        trial = transform.Find("Trial UI");

        if (room == null)
        {
            Debug.LogWarning("Courtroom Polish 請放在有 Room 的 Standalone Courtroom。", this);
            return;
        }

        hasRoom = ReadRoom();
        ApplyLighting();

        if (hasRoom)
            PrepareFurniture();

        Physics.SyncTransforms();
        prepared = true;
        FindPlayer();
    }

    private void LateUpdate()
    {
        if (!prepared) return;
        if (player == null) FindPlayer();
        if (trial == null) trial = transform.Find("Trial UI");

        if (player != null && playerEye != null)
        {
            Vector3 eye = playerEye.localPosition;

            if (player.enabled)
            {
                eye.y = walkingEyeHeight;
            }
            else if (trial != null && !trial.gameObject.activeSelf && eye.y > SeatedEye)
            {
                float amount = Mathf.InverseLerp(SeatedEye, OriginalWalkingEye, eye.y);
                eye.y = Mathf.Lerp(SeatedEye, walkingEyeHeight, amount);
            }

            playerEye.localPosition = eye;
            GuardCamera(playerEye.GetComponent<Camera>());
        }

        GuardShot("Trial Camera");
        GuardShot("Courtroom Reaction Camera");
        GuardShot("Court Order Shot");
        AdjustFoyer();
    }

    private void FindPlayer()
    {
        Transform body = transform.Find("Defendant Player");
        if (body == null) return;

        CharacterController motion = body.GetComponent<CharacterController>();
        Transform eye = body.Find("Defendant Camera");
        if (motion == null || eye == null || !motion.enabled) return;

        player = motion;
        playerEye = eye;
        oldHeight = player.height;
        oldRadius = player.radius;
        oldSkin = player.skinWidth;
        oldStep = player.stepOffset;
        oldCenter = player.center;
        oldEye = playerEye.localPosition.y;

        player.height = walkingEyeHeight + .11f;
        player.radius = .29f;
        player.center = new Vector3(0f, player.height * .5f, 0f);
        player.skinWidth = .03f;
        player.stepOffset = .18f;
    }

    private void AdjustFoyer()
    {
        if (foyerPlayer == null && trial != null && !trial.gameObject.activeSelf &&
            Time.unscaledTime >= nextFoyerCheck)
        {
            nextFoyerCheck = Time.unscaledTime + .2f;
            GameObject body = GameObject.Find("Departure · Night Foyer/Epilogue Player");

            if (body != null)
            {
                foyerPlayer = body.GetComponent<CharacterController>();
                foyerEye = body.transform.Find("Epilogue View");

                if (foyerEye != null)
                    oldFoyerEye = foyerEye.localPosition.y;
            }
        }

        bool inFoyer = foyerEye != null && foyerEye.gameObject.activeInHierarchy;
        if (interiorFill != null) interiorFill.enabled = !inFoyer;
        if (!inFoyer || foyerPlayer == null || !foyerPlayer.enabled) return;

        Vector3 eye = foyerEye.localPosition;
        eye.y = walkingEyeHeight;
        foyerEye.localPosition = eye;
    }

    private bool ReadRoom()
    {
        left = float.NegativeInfinity;
        right = float.PositiveInfinity;
        back = float.NegativeInfinity;
        front = float.PositiveInfinity;
        floor = float.NegativeInfinity;
        ceiling = float.PositiveInfinity;

        foreach (Transform part in room)
        {
            switch (part.name)
            {
                case "Side Wall":
                case "Rear Wall":
                case "Front Wall":
                case "Floor":
                case "Ceiling":
                    break;
                default:
                    continue;
            }

            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Bounds mesh = filter.sharedMesh.bounds;
            Bounds box = InCourtSpace(part, mesh);

            switch (part.name)
            {
                case "Side Wall":
                    if (box.center.x < 0f)
                        left = Mathf.Max(left, box.max.x);
                    else
                        right = Mathf.Min(right, box.min.x);
                    break;
                case "Rear Wall":
                    back = box.max.z;
                    break;
                case "Front Wall":
                    front = box.min.z;
                    break;
                case "Floor":
                    floor = box.max.y;
                    break;
                case "Ceiling":
                    ceiling = box.min.y;
                    break;
            }

            AddSolidBoxIfMissing(part, mesh);
        }

        bool found = !float.IsInfinity(left) && !float.IsInfinity(right) &&
            !float.IsInfinity(back) && !float.IsInfinity(front) &&
            !float.IsInfinity(floor) && !float.IsInfinity(ceiling) &&
            right - left > 1f && front - back > 1f && ceiling - floor > 1f;

        if (!found)
            Debug.LogWarning("找不到完整的法庭牆面、地板與天花板。請確認 Room 的物件名稱。", this);

        return found;
    }

    private void PrepareFurniture()
    {
        Transform imported = transform.Find("Imported Courtroom Props");

        if (imported != null)
        {
            foreach (Transform item in imported)
            {
                bool solid = item.name.Contains("Chair") ||
                    item.name.Contains("Desk") || item.name.Contains("Plant");

                FitFurniture(item, solid);
            }
        }

        FitFurniture(transform.Find("Defendant Seat"), false);

        if (extraFurniture == null) return;
        foreach (Transform item in extraFurniture)
            FitFurniture(item, true);
    }

    private void FitFurniture(Transform item, bool addCollider)
    {
        if (item == null || !item.IsChildOf(transform) || item == transform ||
            item == room || item.IsChildOf(room) || room.IsChildOf(item))
            return;

        MeshRenderer[] renderers = item.GetComponentsInChildren<MeshRenderer>();
        bool found = false;
        Bounds bounds = default;

        foreach (MeshRenderer renderer in renderers)
        {
            if (!renderer.enabled) continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Bounds part = InCourtSpace(renderer.transform, filter.sharedMesh.bounds);
            if (found)
                bounds.Encapsulate(part);
            else
                bounds = part;

            found = true;
        }

        if (!found) return;

        Vector3 low = new Vector3(left + WallGap, floor - .025f, back + WallGap);
        Vector3 high = new Vector3(right - WallGap, ceiling - WallGap, front - WallGap);

        if (bounds.size.x > high.x - low.x ||
            bounds.size.y > high.y - low.y ||
            bounds.size.z > high.z - low.z)
        {
            Debug.LogWarning("物件尺寸超出法庭室內範圍，請在場景中確認大小。", item);
            return;
        }

        Vector3 shift = new Vector3(
            Mathf.Clamp(0f, low.x - bounds.min.x, high.x - bounds.max.x),
            Mathf.Clamp(0f, low.y - bounds.min.y, high.y - bounds.max.y),
            Mathf.Clamp(0f, low.z - bounds.min.z, high.z - bounds.max.z));

        if (shift.sqrMagnitude > .000001f)
        {
            if (!moved.ContainsKey(item))
                moved.Add(item, item.localPosition);

            item.position += transform.TransformVector(shift);
        }

        if (!addCollider) return;

        foreach (Collider collider in item.GetComponentsInChildren<Collider>())
        {
            if (collider.enabled && !collider.isTrigger)
                return;
        }

        foreach (MeshRenderer renderer in renderers)
        {
            if (!renderer.enabled) continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
                AddSolidBoxIfMissing(renderer.transform, filter.sharedMesh.bounds);
        }
    }

    private void AddSolidBoxIfMissing(Transform item, Bounds mesh)
    {
        foreach (Collider collider in item.GetComponents<Collider>())
        {
            if (collider.enabled && !collider.isTrigger)
                return;
        }

        BoxCollider box = item.gameObject.AddComponent<BoxCollider>();
        box.center = mesh.center;
        box.size = mesh.size;
        createdColliders.Add(box);
    }

    private Bounds InCourtSpace(Transform item, Bounds local)
    {
        Matrix4x4 matrix = transform.worldToLocalMatrix * item.localToWorldMatrix;
        Vector3 x = matrix.MultiplyVector(new Vector3(local.extents.x, 0f, 0f));
        Vector3 y = matrix.MultiplyVector(new Vector3(0f, local.extents.y, 0f));
        Vector3 z = matrix.MultiplyVector(new Vector3(0f, 0f, local.extents.z));

        Vector3 size = new Vector3(
            Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
            Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
            Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 2f;

        return new Bounds(matrix.MultiplyPoint3x4(local.center), size);
    }

    private void GuardShot(string name)
    {
        Transform shot = transform.Find(name);
        if (shot != null)
            GuardCamera(shot.GetComponent<Camera>());
    }

    private void GuardCamera(Camera camera)
    {
        if (camera == null || !camera.isActiveAndEnabled) return;

        if (!clipPlanes.ContainsKey(camera))
            clipPlanes.Add(camera, camera.nearClipPlane);

        camera.nearClipPlane = .035f;
        if (!hasRoom) return;

        Vector3 position = transform.InverseTransformPoint(camera.transform.position);
        const float clearance = .12f;

        Vector3 safe = new Vector3(
            Mathf.Clamp(position.x, left + clearance, right - clearance),
            Mathf.Clamp(position.y, floor + clearance, ceiling - clearance),
            Mathf.Clamp(position.z, back + clearance, front - clearance));

        if (position != safe)
            camera.transform.position = transform.TransformPoint(safe);
    }

    private void ApplyLighting()
    {
        lamps = new GameObject("Courtroom Soft Lighting").transform;
        lamps.SetParent(transform, false);

        foreach (Light light in room.GetComponentsInChildren<Light>(true))
        {
            if (light.name == "Ceiling Light" ||
                light.name == "Judge Face Light" ||
                light.name == "Lawyer Face Light")
            {
                Mute(light);
            }
        }

        Mute(transform.Find("Courtroom Finish/Soft Courtroom Fill")?.GetComponent<Light>());
        Mute(transform.Find("Courtroom Architectural Details/Soft Courtroom Fill")
            ?.GetComponent<Light>());

        if (originalSceneLights != null)
        {
            foreach (Light light in originalSceneLights)
                Mute(light);
        }

        LightAt("Bench Key",
            new Vector3(-.9f, 4.26f, 3.85f), new Vector3(0f, 1.65f, 5.85f),
            new Color(1f, .92f, .84f), 2.6f, 7f, 68f, true);

        LightAt("Bench Fill",
            new Vector3(2.6f, 3.6f, 3.2f), new Vector3(.1f, 1.6f, 5.7f),
            new Color(.89f, .94f, 1f), 1.35f, 7f, 84f, false);

        LightAt("Counsel Downlight",
            new Vector3(0f, 4.40f, 1.40f), new Vector3(0f, .3f, .15f),
            new Color(1f, .95f, .89f), 2.75f, 8.8f, 108f, true);

        LightAt("Gallery Downlight",
            new Vector3(0f, 4.40f, -3.60f), new Vector3(0f, .25f, -4.6f),
            new Color(.95f, .97f, 1f), 2.6f, 8.8f, 115f, false);

        LightAt("Gallery Face Fill",
            new Vector3(.8f, 3.25f, -1.6f), new Vector3(-2.12f, 1.45f, -3.5f),
            new Color(1f, .95f, .89f), 1.22f, 7f, 80f, false);

        if (IsHdrp()) return;

        interiorFill = new GameObject("Soft Interior Fill").AddComponent<Light>();
        interiorFill.transform.SetParent(lamps, false);
        interiorFill.transform.localRotation = Quaternion.Euler(28f, -14f, 0f);
        interiorFill.type = LightType.Directional;
        interiorFill.color = new Color(1f, .97f, .92f);
        interiorFill.intensity = .48f * lightBrightness;
        interiorFill.shadows = LightShadows.None;

        oldAmbient = RenderSettings.ambientMode;
        oldSky = RenderSettings.ambientSkyColor;
        oldWall = RenderSettings.ambientEquatorColor;
        oldGround = RenderSettings.ambientGroundColor;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.50f, .52f, .55f);
        RenderSettings.ambientEquatorColor = new Color(.38f, .38f, .39f);
        RenderSettings.ambientGroundColor = new Color(.27f, .24f, .21f);
        changedAmbient = true;
    }

    private static bool IsHdrp()
    {
        RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
        return asset != null && asset.GetType().Name == "HDRenderPipelineAsset";
    }

    private void Mute(Light light)
    {
        if (light == null || !light.enabled) return;

        muted.Add(light);
        light.enabled = false;
    }

    private void LightAt(
        string name, Vector3 position, Vector3 target, Color color,
        float strength, float range, float cone, bool shadows)
    {
        Light light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(lamps, false);
        light.transform.localPosition = position;
        light.transform.LookAt(transform.TransformPoint(target), transform.up);

        light.type = LightType.Spot;
        light.color = color;
        light.intensity = strength * lightBrightness * (IsHdrp() ? 350f : 1f);
        light.range = range;
        light.spotAngle = cone;
        light.innerSpotAngle = cone * .53f;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.shadowStrength = .67f;
        light.shadowBias = .035f;
        light.shadowNormalBias = .22f;
    }

    private void OnDestroy()
    {
        if (lamps != null)
            Destroy(lamps.gameObject);

        foreach (Light light in muted)
        {
            if (light != null)
                light.enabled = true;
        }

        if (changedAmbient)
        {
            RenderSettings.ambientMode = oldAmbient;
            RenderSettings.ambientSkyColor = oldSky;
            RenderSettings.ambientEquatorColor = oldWall;
            RenderSettings.ambientGroundColor = oldGround;
        }

        foreach (KeyValuePair<Transform, Vector3> item in moved)
        {
            if (item.Key != null)
                item.Key.localPosition = item.Value;
        }

        foreach (Collider box in createdColliders)
        {
            if (box != null)
                Destroy(box);
        }

        foreach (KeyValuePair<Camera, float> entry in clipPlanes)
        {
            if (entry.Key != null)
                entry.Key.nearClipPlane = entry.Value;
        }

        if (player != null)
        {
            player.height = oldHeight;
            player.radius = oldRadius;
            player.skinWidth = oldSkin;
            player.stepOffset = oldStep;
            player.center = oldCenter;

            if (player.enabled && playerEye != null)
            {
                Vector3 eye = playerEye.localPosition;
                eye.y = oldEye;
                playerEye.localPosition = eye;
            }
        }

        if (foyerPlayer != null && foyerPlayer.enabled && foyerEye != null)
        {
            Vector3 eye = foyerEye.localPosition;
            eye.y = oldFoyerEye;
            foyerEye.localPosition = eye;
        }
    }
}