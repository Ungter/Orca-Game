using UnityEngine;
using UnityEngine.Rendering;

// Makes the way to the lighthouse obvious once the Orca statue's riddle is read: a banner at the
// top of the screen (GO BACK TO THE DOCK, TAKE THE BOAT TO THE LIGHTHOUSE), a column of light rising
// from the main island's landing (the Door Beacon shader) with a marker and distance over it, or
// an arrow at the screen's edge pointing the way while it is off screen. Over on the lighthouse
// island it points the player up the lighthouse instead, until the final game starts. It stays
// out of the way while anything else holds the screen. Added to the story director.
[DisallowMultipleComponent]
public class DockGuide : MonoBehaviour
{
    public enum Goal { None, Dock, Lighthouse }

    public const float BeamWidth = 2.4f;
    public const float BeamHeight = 30f;
    public const float FadeTime = 0.6f;
    // The marker hides once the player is this close (the ferry's own [E] prompt takes over).
    public const float NearDistance = 5f;
    private const string ShaderPath = "DoorBeacon/DoorBeacon";

    private static readonly Color Frame = new Color32(26, 15, 10, 235);
    private static readonly Color Panel = new Color32(52, 34, 22, 225);
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color Paper = new Color32(233, 214, 168, 255);
    private static readonly Color Shadow = new Color32(26, 15, 10, 230);

    public Goal Current { get; private set; }
    public Vector3 Target { get; private set; }
    public float Opacity { get; private set; }

    private LighthouseFerry ferry;
    private LighthouseIsland island;
    private Transform player;
    private bool finaleSeen;
    private GameObject beam;
    private Material material;
    private Mesh mesh;

    private void Update()
    {
        if (LighthouseMouseTrap.IsOpen) finaleSeen = true;
        Current = Evaluate(out Vector3 target);
        Target = target;
        bool shown = Current != Goal.None && !Interactables.Busy && !PauseMenu.IsPaused;
        Opacity = Mathf.MoveTowards(Opacity, shown ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
        UpdateBeam();
    }

    // Where the player has to go next, if anywhere this guide shows.
    public Goal Evaluate(out Vector3 target)
    {
        target = default;
        StoryDirector story = StoryDirector.Current;
        if (story == null || !story.HasReadRiddle || finaleSeen || TitleScreen.IsOpen) return Goal.None;
        if (ferry == null) ferry = FindAnyObjectByType<LighthouseFerry>();
        if (island == null) island = FindAnyObjectByType<LighthouseIsland>();
        if (ferry == null || !ferry.IsReady || LighthouseFerry.IsSailing) return Goal.None;
        if (!ferry.AtLighthouse)
        {
            target = ferry.MainLanding;
            return Goal.Dock;
        }
        if (island == null) return Goal.None;
        target = island.Entrance;
        return Goal.Lighthouse;
    }

    private float PlayerDistance()
    {
        if (player == null) player = Interactables.FindPlayer();
        if (player == null) return float.MaxValue;
        Vector3 offset = player.position - Target;
        offset.y = 0f;
        return offset.magnitude;
    }

    private void UpdateBeam()
    {
        float brightness = Opacity * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NearDistance * 0.6f, NearDistance * 3f, PlayerDistance()));
        if (brightness <= 0f)
        {
            if (beam != null) beam.SetActive(false);
            return;
        }
        if (beam == null && !BuildBeam()) return;
        beam.SetActive(true);
        beam.transform.position = Target;
        material.SetFloat("_Opacity", brightness);
    }

    private bool BuildBeam()
    {
        Shader shader = Resources.Load<Shader>(ShaderPath);
        if (shader == null) shader = Shader.Find("Orca/Door Beacon");
        if (shader == null) return false;
        material = new Material(shader) { name = "Dock Guide Beam", hideFlags = HideFlags.DontSave };
        material.SetColor("_Color", new Color(1f, 0.86f, 0.5f, 1f));
        material.SetFloat("_Intensity", 1.1f);
        material.SetFloat("_TowardCamera", 0.6f);
        float half = BeamWidth * 0.5f;
        mesh = new Mesh { name = "Dock Guide Beam", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[]
        {
            new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f),
            new Vector3(half, BeamHeight, 0f), new Vector3(-half, BeamHeight, 0f),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.bounds = new Bounds(new Vector3(0f, BeamHeight * 0.5f, 0f), new Vector3(BeamWidth * 3f, BeamHeight, BeamWidth * 3f));
        beam = new GameObject("Dock Guide Beam");
        beam.transform.SetParent(transform, false);
        beam.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = beam.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return true;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || Opacity <= 0f || Current == Goal.None) return;
        int depth = GUI.depth;
        GUI.depth = -400;
        float a = Opacity * Opacity * (3f - 2f * Opacity);
        float scale = InteractPrompt.UIScale();
        DrawBanner(Current == Goal.Dock ? "GO BACK TO THE DOCK" : "CLIMB THE LIGHTHOUSE",
            Current == Goal.Dock ? "TAKE THE BOAT TO THE LIGHTHOUSE" : "PRESS [E] AT THE FOOT OF ITS STAIRS", scale, a);
        DrawMarker(scale, a);
        GUI.depth = depth;
    }

    private static void DrawBanner(string title, string detail, float scale, float a)
    {
        int big = Mathf.Max(2, Mathf.RoundToInt(3f * scale));
        int small = Mathf.Max(1, Mathf.RoundToInt(2f * scale));
        float width = Mathf.Max(PixelFont.Measure(title) * big, PixelFont.Measure(detail) * small) + 16f * small;
        float height = (PixelFont.CapHeight * big) + (PixelFont.CapHeight * small) + 14f * small;
        var box = new Rect(Mathf.Round((Screen.width - width) * 0.5f), Mathf.Round(18f * scale), Mathf.Round(width), Mathf.Round(height));
        Fill(box, Fade(Frame, a));
        Fill(new Rect(box.x + small, box.y + small, box.width - small * 2f, box.height - small * 2f), Fade(Gold, a));
        Fill(new Rect(box.x + small * 2f, box.y + small * 2f, box.width - small * 4f, box.height - small * 4f), Fade(Panel, a));
        float y = box.y + 5f * small;
        PixelFont.Draw(new Vector2(box.center.x - PixelFont.Measure(title) * big * 0.5f, y), title, big, Fade(Gold, a), Fade(Shadow, a));
        y += PixelFont.CapHeight * big + 4f * small;
        PixelFont.Draw(new Vector2(box.center.x - PixelFont.Measure(detail) * small * 0.5f, y), detail, small, Fade(Paper, a), Fade(Shadow, a));
    }

    // Over the goal while it is on screen (with how far it is); else an arrow at the screen's
    // edge, on the side it lies.
    private void DrawMarker(float scale, float a)
    {
        Camera view = Camera.main;
        float distance = PlayerDistance();
        if (view == null || distance < NearDistance) return;
        int p = Mathf.Max(2, Mathf.RoundToInt(3f * scale));
        Vector3 screen = view.WorldToScreenPoint(Target + Vector3.up * 2.5f);
        bool behind = screen.z <= 0f;
        Vector2 gui = new Vector2(screen.x, Screen.height - screen.y);
        if (behind) gui = new Vector2(Screen.width - gui.x, Screen.height - gui.y);
        float margin = 40f * scale;
        bool onScreen = !behind && gui.x > margin && gui.x < Screen.width - margin && gui.y > margin && gui.y < Screen.height - margin;
        string label = Mathf.RoundToInt(distance) + " M";
        if (onScreen)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 3f * scale;
            DrawArrow(new Vector2(gui.x, gui.y + bob), Vector2.down, p, a);
            PixelFont.Draw(new Vector2(gui.x - PixelFont.Measure(label) * p * 0.5f, gui.y - 12f * p + bob), label, p, Fade(Paper, a), Fade(Shadow, a));
            return;
        }
        Vector2 middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 direction = gui - middle;
        if (direction.sqrMagnitude < 1f) direction = Vector2.up;
        direction.Normalize();
        float reachX = (Screen.width * 0.5f - margin) / Mathf.Max(Mathf.Abs(direction.x), 1e-4f);
        float reachY = (Screen.height * 0.5f - margin) / Mathf.Max(Mathf.Abs(direction.y), 1e-4f);
        Vector2 edge = middle + direction * Mathf.Min(reachX, reachY);
        DrawArrow(edge, direction, p, a);
        Vector2 labelAt = edge - direction * 9f * p;
        PixelFont.Draw(new Vector2(labelAt.x - PixelFont.Measure(label) * p * 0.5f, labelAt.y - PixelFont.CapHeight * p * 0.5f), label, p, Fade(Paper, a), Fade(Shadow, a));
    }

    // A chunky pixel arrowhead with its tip at tip, pointing along direction (GUI space).
    private static void DrawArrow(Vector2 tip, Vector2 direction, int p, float a)
    {
        Vector2 side = new Vector2(-direction.y, direction.x);
        for (int row = 0; row < 6; row++)
        for (int column = -row; column <= row; column++)
        {
            Vector2 at = tip - direction * (row * p) + side * (column * p);
            var cell = new Rect(Mathf.Round(at.x - p * 0.5f), Mathf.Round(at.y - p * 0.5f), p, p);
            Fill(new Rect(cell.x + 1f, cell.y + 1f, p, p), Fade(Shadow, a));
            Fill(cell, Fade(Mathf.Abs(column) == row || row == 5 ? Frame : Gold, a));
        }
    }

    private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);

    private static void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
    }
}
