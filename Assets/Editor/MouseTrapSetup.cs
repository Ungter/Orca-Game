using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Orca > Set Up Mouse Trap: puts the lighthouse's final game (LighthouseMouseTrap) into
// the open scene and makes what it needs:
// - "Lighthouse island/Mouse trap" with the game, wired to the stair up the lighthouse
//   (Lighthouse-aiStandardSurface6 12), the lantern (Supplied lighthouse/pCylinder3) the player
//   looks out from, a "Lighthouse door" (Assets/Models/LighthouseDoor.fbx) on the tower's west
//   side facing the walkable rock at its foot, and a "Mouse trap entrance" in front of that door
//   where the [E] prompt shows (PlaceDoor);
// - its materials in Resources/MouseTrap (the seams, the cleared view, the hex beam);
// - readable copies of the big paved meshes on the main island a player build can't read back
//   (Assets/Generated/MouseTrap), so they can be cut into hexes too.
// Re-runnable: it replaces its own output.
public static class MouseTrapSetup
{
    public const string ResourcesFolder = "Assets/Resources/MouseTrap";
    public const string GeneratedFolder = "Assets/Generated/MouseTrap";
    public const string TriggerName = "Lighthouse-aiStandardSurface6 12";
    public const string LookoutPath = "Supplied lighthouse/pCylinder3";
    public const string TowerPath = "Supplied lighthouse/pCylinder1";
    public const string DoorModelPath = "Assets/Models/LighthouseDoor.fbx";
    public const string DoorName = "Lighthouse door";
    // The door's height in metres (the player stands about 3.8), where it sits round the tower
    // (degrees from +x towards +z: just south of west, clear of the stair house), how far into the
    // tower's curved wall its back goes, and how far in front of it the [E] spot is at most (the
    // nearest level ground with room for the player within EntranceReach of the door).
    public const float DoorHeight = 5.5f;
    public const float DoorAngle = 190f;
    public const float DoorInset = 0.2f;
    public const float EntranceOut = 0.3f;
    public const float EntranceReach = 3f;
    public const float LevelGround = 0.8f;
    public static readonly Color DoorLampColour = new Color(1f, 0.78f, 0.45f);
    public const float DoorLampRange = 9f;
    public const float DoorLampIntensity = 6f;

    [MenuItem("Tools/Orca/Set Up Mouse Trap")]
    public static void SetUpOpenScene()
    {
        LighthouseMouseTrap trap = SetUp(SceneManager.GetActiveScene());
        if (trap == null)
        {
            Debug.LogError("[MouseTrapSetup] Couldn't find Lighthouse island, its stair or its lantern in the open scene.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(trap.gameObject.scene);
        Selection.activeObject = trap.gameObject;
        Debug.Log("[MouseTrapSetup] Mouse trap set up on " + trap.name + ".");
    }

    public static LighthouseMouseTrap SetUp(Scene scene)
    {
        MakeMaterials();
        GameObject island = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "Lighthouse island") island = root;
        if (island == null) return null;
        Transform trigger = island.transform.Find(TriggerName);
        Transform lookout = island.transform.Find(LookoutPath);
        if (trigger == null || lookout == null) return null;

        Transform holder = island.transform.Find("Mouse trap");
        if (holder == null)
        {
            holder = new GameObject("Mouse trap").transform;
            holder.SetParent(island.transform, false);
        }
        Transform entrance = holder.Find("Mouse trap entrance");
        if (entrance == null)
        {
            entrance = new GameObject("Mouse trap entrance").transform;
            entrance.SetParent(holder, false);
        }
        if (PlaceDoor(island, holder, entrance) == null) entrance.position = StairFoot(trigger);
        LighthouseMouseTrap trap = holder.GetComponent<LighthouseMouseTrap>();
        if (trap == null) trap = holder.gameObject.AddComponent<LighthouseMouseTrap>();
        trap.Configure(trigger, entrance, lookout);
        BakeReadableCopies(scene, trap);
        EditorUtility.SetDirty(trap);
        return trap;
    }

    // The entrance (the game's [E] spot) in front of the door. A door already in the scene stays
    // wherever it has been moved to; without one, the door model is put on the tower, its front
    // facing out, its foot on the ground. Null without a door and without the tower or the model.
    public static Transform PlaceDoor(GameObject island, Transform holder, Transform entrance)
    {
        Transform placed = holder.Find(DoorName);
        if (placed == null) placed = NewDoor(island, holder);
        if (placed == null) return null;
        PlaceEntrance(placed, entrance);
        return placed;
    }

    // The [E] spot straight out from the door's face: the middle of the first stretch of level
    // ground there with room for the player.
    public static void PlaceEntrance(Transform door, Transform entrance)
    {
        Bounds own = OwnBounds(door);
        Vector3 outward = door.forward;
        outward.y = 0f;
        outward.Normalize();
        Vector3 foot = door.TransformPoint(new Vector3(own.center.x, own.min.y, own.max.z));
        entrance.position = StandingSpot(foot, outward, foot + outward * EntranceOut, foot.y);
        EditorUtility.SetDirty(entrance);
    }

    // The door's renderers' bounds in its own space (its collider when it has one).
    private static Bounds OwnBounds(Transform door)
    {
        if (door.TryGetComponent(out BoxCollider box)) return new Bounds(box.center, box.size);
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool first = true;
        foreach (MeshFilter part in door.GetComponentsInChildren<MeshFilter>())
        {
            if (part.sharedMesh == null) continue;
            Bounds mesh = part.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? mesh.min.x : mesh.max.x, (i & 2) == 0 ? mesh.min.y : mesh.max.y, (i & 4) == 0 ? mesh.min.z : mesh.max.z);
                Vector3 local = door.InverseTransformPoint(part.transform.TransformPoint(corner));
                if (first) { bounds = new Bounds(local, Vector3.zero); first = false; }
                else bounds.Encapsulate(local);
            }
        }
        return bounds;
    }

    private static Transform NewDoor(GameObject island, Transform holder)
    {
        Transform towerBody = island.transform.Find(TowerPath);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(DoorModelPath);
        Renderer towerRenderer = towerBody != null ? towerBody.GetComponent<Renderer>() : null;
        if (towerRenderer == null || model == null) return null;

        var door = (GameObject)PrefabUtility.InstantiatePrefab(model, holder.gameObject.scene);
        door.name = DoorName;
        door.transform.SetParent(holder, false);
        // Measured upright and unturned at its own size, then scaled to DoorHeight.
        door.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        door.transform.localScale = Vector3.one;
        Bounds own = RendererBounds(door);
        float scale = DoorHeight / Mathf.Max(1e-5f, own.size.y);
        door.transform.localScale = Vector3.one * scale / Mathf.Max(1e-5f, holder.lossyScale.y);

        Bounds body = towerRenderer.bounds;
        float radius = Mathf.Min(body.extents.x, body.extents.z);
        float angle = DoorAngle * Mathf.Deg2Rad;
        var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        var axis = new Vector3(body.center.x, 0f, body.center.z);
        float depth = own.size.z * scale;
        float ground = GroundAt(axis + outward * (radius + depth + 0.3f), body.min.y);
        // Local +z out of the tower; the model's centre lifted so its foot is on the ground and its
        // back pressed DoorInset into the wall.
        Quaternion turn = Quaternion.LookRotation(outward, Vector3.up);
        Vector3 centre = axis + outward * (radius - DoorInset + depth * 0.5f);
        centre.y = ground + own.extents.y * scale;
        door.transform.SetPositionAndRotation(centre - turn * (own.center * scale), turn);

        var box = door.AddComponent<BoxCollider>();
        box.center = own.center;
        box.size = own.size;
        foreach (Renderer part in door.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        // A warm lamp over the door: the tower's west side is in the moon's shadow, where the dark
        // wood would otherwise read as a black hole.
        var lamp = new GameObject("Door lamp").AddComponent<Light>();
        lamp.transform.SetParent(door.transform, false);
        lamp.transform.position = axis + outward * (radius + depth + 2.5f) + Vector3.up * (ground + DoorHeight * 0.9f);
        lamp.type = LightType.Point;
        lamp.color = DoorLampColour;
        lamp.range = DoorLampRange;
        lamp.intensity = DoorLampIntensity;
        lamp.shadows = LightShadows.None;

        EditorUtility.SetDirty(door);
        return door.transform;
    }

    private static Bounds RendererBounds(GameObject root)
    {
        Renderer[] parts = root.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
        return bounds;
    }

    // Straight out from the door's face (from EntranceOut out to EntranceReach), the middle of the
    // first stretch of level ground with room for the player, well clear of where it slopes off;
    // the fallback point otherwise.
    private static Vector3 StandingSpot(Vector3 face, Vector3 outward, Vector3 fallback, float fallbackGround)
    {
        Physics.SyncTransforms();
        var run = new List<Vector3>();
        for (float out_ = EntranceOut; out_ <= EntranceReach + 1e-3f; out_ += 0.1f)
        {
            Vector3 p = face + outward * out_;
            bool level = Physics.Raycast(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, out RaycastHit hit, 80f) && hit.normal.y >= LevelGround &&
                !Physics.CheckCapsule(hit.point + Vector3.up * 0.6f, hit.point + Vector3.up * 1.35f, 0.42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (level) run.Add(hit.point);
            else if (run.Count > 0) break;
        }
        if (run.Count > 0) return run[run.Count / 2];
        fallback.y = GroundAt(fallback, fallbackGround);
        return fallback;
    }

    // The highest ground under a point (from 40 above it), or fallback.
    private static float GroundAt(Vector3 point, float fallback)
    {
        Physics.SyncTransforms();
        return Physics.Raycast(new Vector3(point.x, point.y + 40f, point.z), Vector3.down, out RaycastHit hit, 80f)
            ? hit.point.y : fallback;
    }

    // The low end of the stair: the middle of its lowest points.
    private static Vector3 StairFoot(Transform trigger)
    {
        var filter = trigger.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return trigger.position;
        Vector3[] vertices = filter.sharedMesh.vertices;
        float low = float.MaxValue;
        var world = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            world[i] = trigger.TransformPoint(vertices[i]);
            low = Mathf.Min(low, world[i].y);
        }
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Vector3 p in world)
        {
            if (p.y > low + 1.5f) continue;
            sum += p;
            count++;
        }
        return count > 0 ? new Vector3(sum.x / count, low, sum.z / count) : trigger.position;
    }

    private static void MakeMaterials()
    {
        Directory.CreateDirectory(ResourcesFolder);
        MakeMaterial("MouseTrapSeam", "Orca/Mouse Trap Glow", m =>
        {
            m.SetColor("_Color", new Color(0.01f, 0.008f, 0.005f, 0.9f));
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        });
        MakeMaterial("SightCone", "Orca/Sight Cone", m => { });
        MakeMaterial("HexBeam", "Orca/Hex Beam", m => { });
        AssetDatabase.SaveAssets();
    }

    private static void MakeMaterial(string name, string shaderName, System.Action<Material> tune)
    {
        string path = ResourcesFolder + "/" + name + ".mat";
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("[MouseTrapSetup] Missing shader " + shaderName);
            return;
        }
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        tune(material);
        EditorUtility.SetDirty(material);
    }

    // Big meshes on the main island the game cuts into hexes but a build couldn't read: the
    // paved slabs (pCube86, Front Path, the plaza). Fence rails and the houses are never cut.
    private static void BakeReadableCopies(Scene scene, LighthouseMouseTrap trap)
    {
        GameObject ground = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == MouseTrapIsland.GroundName) ground = t.gameObject;
        if (ground == null || !ground.TryGetComponent(out Renderer groundRenderer)) return;
        float width = Mathf.Sqrt(3f) * trap.HexRadius;
        Bounds area = groundRenderer.bounds;
        area.Expand(new Vector3(width * 4f, 400f, width * 4f));
        var houses = new HashSet<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "building3") houses.Add(root.transform);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "world")
                    foreach (Transform child in t)
                        if (!child.name.StartsWith("fence", System.StringComparison.OrdinalIgnoreCase) &&
                            child.name != "Fence Picket" && child.name != "Picket Fence Rail" &&
                            child.name != "island_demo_map" && child.name != "ocean") houses.Add(child);
        }
        Renderer ocean = OceanHorizon.FindOcean(scene);
        Directory.CreateDirectory(GeneratedFolder);
        var originals = new List<Mesh>();
        var copies = new List<Mesh>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Lighthouse island") continue;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == ocean || !area.Intersects(r.bounds) || Mathf.Max(r.bounds.size.x, r.bounds.size.z) <= width) continue;
                if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || filter.sharedMesh.isReadable) continue;
                if (UnderAny(r.transform, houses) || IsFence(r.transform) || r.GetComponentInParent<PlayerController>() != null) continue;
                Mesh source = filter.sharedMesh;
                if (originals.Contains(source)) continue;
                originals.Add(source);
                copies.Add(SaveCopy(source));
            }
        }
        trap.SetReadableCopies(originals, copies);
        AssetDatabase.SaveAssets();
    }

    private static bool UnderAny(Transform t, HashSet<Transform> roots)
    {
        for (; t != null; t = t.parent)
            if (roots.Contains(t)) return true;
        return false;
    }

    private static bool IsFence(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.StartsWith("fence", System.StringComparison.OrdinalIgnoreCase) || t.name == "Fence Picket" || t.name == "Picket Fence Rail")
                return true;
        return false;
    }

    private static Mesh SaveCopy(Mesh source)
    {
        string name = Safe(source.name) + " " + source.vertexCount + " (readable)";
        string path = GeneratedFolder + "/" + name + ".asset";
        var copy = new Mesh { name = name };
        copy.indexFormat = source.indexFormat;
        copy.vertices = source.vertices;
        if (source.normals.Length > 0) copy.normals = source.normals;
        if (source.tangents.Length > 0) copy.tangents = source.tangents;
        if (source.colors.Length > 0) copy.colors = source.colors;
        if (source.uv.Length > 0) copy.uv = source.uv;
        if (source.uv2.Length > 0) copy.uv2 = source.uv2;
        copy.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++) copy.SetTriangles(source.GetTriangles(s), s);
        copy.RecalculateBounds();
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(copy, existing);
            Object.DestroyImmediate(copy);
            return existing;
        }
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }

    private static string Safe(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Replace(':', '_');
    }
}
