using UnityEngine;

// Ollie standing in the world, a flat billboard like the other characters: his dialogue sprite
// (DialoguePortraitSet: Speaker.OllieWithOrb holding the orb, Speaker.Ollie without it), Height
// metres tall with his feet on the ground, turned square to the camera every frame. He waits by the
// Orca statue (StatueOllie) and on the lighthouse island (StoryDirector.Confront).
[DisallowMultipleComponent]
public class OllieFigure : MonoBehaviour
{
    // A quarter taller than the 2 m he started at, so he doesn't look small beside the player.
    public const float Height = 2.5f;

    private SpriteRenderer figure;

    // Which of his sprites he shows.
    public Speaker Look { get; private set; }
    // Where his feet are.
    public Vector3 Ground { get; private set; }
    public Vector3 HeadTop => Ground + Vector3.up * Height;
    public SpriteRenderer Renderer => figure;

    // His sprite for look, or null without the portrait set or the art.
    public static Sprite SpriteFor(Speaker look)
    {
        DialoguePortraitSet set = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource);
        DialoguePortraitSet.Entry entry = set != null ? set.Find(look) : null;
        return entry != null ? entry.sprite : null;
    }

    // Stands him on ground under parent (his world position is kept); null without his sprite.
    public static OllieFigure Create(Transform parent, Vector3 ground, Speaker look, string name)
    {
        Sprite sprite = SpriteFor(look);
        if (sprite == null) return null;
        var holder = new GameObject(name);
        if (parent != null) holder.transform.SetParent(parent, false);
        OllieFigure ollie = holder.AddComponent<OllieFigure>();
        ollie.figure = holder.AddComponent<SpriteRenderer>();
        ollie.Ground = ground;
        ollie.Show(look, sprite);
        return ollie;
    }

    // Swaps his sprite (the orb in his hands or not), feet still on the same spot.
    public bool SetLook(Speaker look)
    {
        Sprite sprite = SpriteFor(look);
        if (sprite == null) return false;
        Show(look, sprite);
        return true;
    }

    private void Show(Speaker look, Sprite sprite)
    {
        if (figure == null) figure = GetComponent<SpriteRenderer>();
        Look = look;
        figure.sprite = sprite;
        Bounds size = sprite.bounds;
        float scale = Height / Mathf.Max(size.size.y, 0.01f);
        transform.localScale = Vector3.one * scale;
        transform.position = Ground + Vector3.up * (-size.min.y * scale);
        FaceCamera();
    }

    private void LateUpdate() => FaceCamera();

    // Square to the view, as Orca's spirit turns.
    public void FaceCamera()
    {
        Camera view = Camera.main;
        if (view != null) transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
    }
}
