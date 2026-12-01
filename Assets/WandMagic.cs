using UnityEngine;

// The lost wand leaks rising glints once it lies above ground, until the pickup hides it
// and all its children. While it is buried under a dig site the magic (glints and light)
// stays dark, so the site only lights up through its own sparkles. Lying in the world its
// sprite plays the sparkling flip-book (Assets/Sprites/AnimatedWand.png, two frames at about
// 4 fps); the bag shows the still Idle Wand instead (the pickup's inventory sprite).
[RequireComponent(typeof(PickupItem), typeof(GrassBillboard))]
public class WandMagic : MonoBehaviour
{
    // Flip-book frames for the wand lying in the world, played in order on a loop.
    [SerializeField]
    private Sprite[] frames;

    [SerializeField]
    private float framesPerSecond = 4f;

    private PickupItem pickup;
    private DigSparkles sparkles;
    private SpriteRenderer spriteRenderer;

    public Sprite[] Frames => frames;
    public float FramesPerSecond => framesPerSecond;

    // Frame shown at a given time: a steady loop through the flip-book.
    public static int FrameAt(float time, float framesPerSecond, int frameCount)
    {
        if (frameCount <= 0) return -1;
        return (int)Mathf.Repeat(Mathf.Floor(time * Mathf.Max(0f, framesPerSecond)), frameCount);
    }

    private void Start()
    {
        pickup = GetComponent<PickupItem>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        var effect = new GameObject("Leaking magic");
        effect.transform.SetParent(transform, false);
        sparkles = effect.AddComponent<DigSparkles>();
        sparkles.Configure(transform.position + Vector3.up * 0.45f, 0.4f,
            new Color(0.6f, 0.85f, 1f), 0.6f, 3f);
    }

    // Every frame: the dig site buries the wand in its own Start, which may run after this one.
    private void Update()
    {
        if (sparkles != null) sparkles.Visible = pickup == null || !pickup.IsBuried;
        int frame = FrameAt(Time.time, framesPerSecond, frames != null ? frames.Length : 0);
        if (spriteRenderer != null && frame >= 0 && frames[frame] != null) spriteRenderer.sprite = frames[frame];
    }
}
