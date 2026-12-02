using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// A spyglass on the stranger for the lighthouse's final game (LighthouseMouseTrap): from high over
// the island he is small, so a round lens in the top-right corner keeps him in close-up wherever he
// goes. A second camera hangs a little way off him on the eagle's heading, looking down at him at a
// lower angle (Pitch), renders into a small point-filtered texture, and the lens shows it inside a
// pixel-art brass ring with SPYGLASS under it. A copy of his sprite drawn over everything
// (Orca/Villain Figure, no depth test) shows only in the spyglass (on just while its camera draws),
// so a house or a tree between them never hides him there.
public sealed class MouseTrapSpyglass : IDisposable
{
    public const int Resolution = 256;
    // How far off him the spyglass hangs (metres), how steeply it looks down (degrees) and how wide.
    public const float Distance = 30f;
    public const float Pitch = 35f;
    public const float FieldOfView = 30f;
    // How quickly it catches up as he hops (1/s).
    private const float Follow = 6f;
    // The lens's size as a share of the screen's height, and its gap to the screen's edges in
    // reference pixels at 720p.
    public const float LensShare = 0.3f;
    private const float Margin = 14f;
    public const string Label = "SPYGLASS";
    private static readonly Color Gold = new Color32(242, 211, 107, 255);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 Ink = new Color32(38, 24, 12, 255);
    private static readonly Color32 Brass = new Color32(184, 140, 62, 255);
    private static readonly Color32 Shine = new Color32(236, 200, 112, 255);
    private static readonly Color32 Shade = new Color32(116, 82, 34, 255);
    private static readonly Color32 Sight = new Color32(20, 14, 10, 150);

    private readonly Camera main;
    private readonly GameObject owner;
    private readonly Camera camera;
    private readonly RenderTexture texture;
    private readonly SpriteRenderer figure;
    private readonly SpriteRenderer copy;
    private readonly Material copyMaterial;
    private readonly Material lensMaterial;
    private Texture2D ring;
    private int ringSize;
    private bool placed;

    public Camera Camera => camera;
    public RenderTexture Texture => texture;
    // His copy that only the spyglass draws, over everything.
    public SpriteRenderer Copy => copy;
    // Where the lens was last drawn on screen (GUI pixels).
    public Rect Lens { get; private set; }

    public MouseTrapSpyglass(Scene scene, Camera main, SpriteRenderer figure)
    {
        this.main = main;
        this.figure = figure;
        owner = new GameObject("Spyglass");
        if (scene.IsValid() && scene.isLoaded) SceneManager.MoveGameObjectToScene(owner, scene);
        texture = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32)
        {
            name = "Spyglass",
            filterMode = FilterMode.Point,
            antiAliasing = 1
        };
        texture.Create();
        camera = owner.AddComponent<Camera>();
        camera.targetTexture = texture;
        camera.fieldOfView = FieldOfView;
        camera.nearClipPlane = 0.5f;
        camera.farClipPlane = 800f;
        camera.allowMSAA = false;
        if (main != null)
        {
            camera.cullingMask = main.cullingMask;
            camera.clearFlags = main.clearFlags;
            camera.backgroundColor = main.backgroundColor;
            camera.allowHDR = main.allowHDR;
            camera.depth = main.depth - 1f;
        }
        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            UniversalAdditionalCameraData mainData = main != null ? main.GetUniversalAdditionalCameraData() : null;
            data.renderPostProcessing = mainData != null && mainData.renderPostProcessing;
            data.antialiasing = AntialiasingMode.None;
        }

        Shader lens = Resources.Load<Shader>("MouseTrap/SpyglassLens");
        if (lens != null) lensMaterial = new Material(lens) { name = "Spyglass lens" };
        Shader over = Resources.Load<Shader>("MouseTrap/VillainFigure");
        if (figure != null && over != null)
        {
            copyMaterial = new Material(over) { name = "Spyglass figure" };
            copyMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
            var copied = new GameObject("Spyglass copy");
            copied.transform.SetParent(figure.transform, false);
            copy = copied.AddComponent<SpriteRenderer>();
            copy.sprite = figure.sprite;
            copy.color = figure.color;
            copy.flipX = figure.flipX;
            copy.sharedMaterial = copyMaterial;
            copy.sortingOrder = figure.sortingOrder + 1;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
            copy.enabled = false;
        }
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera drawing)
    {
        if (copy != null) copy.enabled = drawing == camera;
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera drawing)
    {
        if (copy != null) copy.enabled = false;
    }

    // Where the spyglass hangs to look at focus: on the eagle's heading, Distance off, Pitch down.
    public Pose PoseFor(Vector3 focus)
    {
        Vector3 heading = main != null ? Vector3.ProjectOnPlane(main.transform.forward, Vector3.up) : Vector3.forward;
        if (heading.sqrMagnitude < 1e-4f) heading = Vector3.forward;
        heading.Normalize();
        float pitch = Pitch * Mathf.Deg2Rad;
        Vector3 at = focus - heading * (Distance * Mathf.Cos(pitch)) + Vector3.up * (Distance * Mathf.Sin(pitch));
        return new Pose(at, Quaternion.LookRotation(focus - at, Vector3.up));
    }

    // Follows focus (the middle of him), easing after his hops; snap jumps straight there.
    public void Tick(Vector3 focus, float deltaTime, bool snap = false)
    {
        if (camera == null) return;
        Pose want = PoseFor(focus);
        if (snap || !placed)
        {
            camera.transform.SetPositionAndRotation(want.position, want.rotation);
            placed = true;
            return;
        }
        float follow = 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) * Follow);
        camera.transform.position = Vector3.Lerp(camera.transform.position, want.position, follow);
        camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, want.rotation, follow);
    }

    // Turns the spyglass's camera on or off (off while nothing in it is worth seeing).
    public void SetShowing(bool on)
    {
        if (camera != null && camera.enabled != on) camera.enabled = on;
    }

    // The lens, top-right: the picture cut round, the brass ring over it and SPYGLASS under it.
    // p is the screen's pixels per art pixel.
    public void Draw(int p, float alpha)
    {
        if (texture == null || alpha <= 0f) return;
        float edge = Mathf.Round(Margin * InteractPrompt.UIScale());
        int texels = Mathf.Max(24, Mathf.RoundToInt(Screen.height * LensShare / p));
        float size = texels * p;
        Lens = new Rect(Screen.width - edge - size, edge, size, size);
        float inset = Mathf.Round(size * 0.06f / p) * p;
        var picture = new Rect(Lens.x + inset, Lens.y + inset, size - inset * 2f, size - inset * 2f);
        Color previous = GUI.color;
        if (lensMaterial != null)
            Graphics.DrawTexture(picture, texture, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, new Color(0.5f, 0.5f, 0.5f, 0.5f * alpha), lensMaterial);
        else
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(picture, texture);
        }
        if (ring == null || ringSize != texels) BuildRing(texels);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(Lens, ring);
        GUI.color = previous;
        float x = Lens.center.x - PixelFont.Measure(Label) * p * 0.5f;
        PixelFont.Draw(new Vector2(x, Lens.yMax + p * 3f), Label, p, new Color(Gold.r, Gold.g, Gold.b, alpha), new Color(0f, 0f, 0f, 0.9f * alpha));
    }

    // A pixel-art brass ring, size texels across: inked rims, lit at the top-left and shaded at the
    // bottom-right, with four sighting ticks inside; clear in the middle and outside.
    private void BuildRing(int size)
    {
        if (ring != null) Release(ring);
        ringSize = size;
        ring = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Spyglass ring",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        float texel = 1f / half;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                Color32 c = Clear;
                if (r <= 1f && r > 1f - 1.5f * texel) c = Ink;
                else if (r <= 1f && r > 0.9f) c = dx - dy < -0.45f ? Shine : dx - dy > 0.45f ? Shade : Brass;
                else if (r <= 0.9f && r > 0.9f - 1.5f * texel) c = Ink;
                else if (r <= 0.9f && r > 0.78f && (Mathf.Abs(dx) < texel || Mathf.Abs(dy) < texel)) c = Sight;
                pixels[y * size + x] = c;
            }
        ring.SetPixels32(pixels);
        ring.Apply();
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        if (camera != null) camera.targetTexture = null;
        if (texture != null) texture.Release();
        foreach (Object o in new Object[] { texture, copyMaterial, lensMaterial, ring, copy != null ? copy.gameObject : null, owner })
            if (o != null) Release(o);
    }

    private static void Release(Object owned)
    {
        if (Application.isPlaying) Object.Destroy(owned);
        else Object.DestroyImmediate(owned);
    }
}
