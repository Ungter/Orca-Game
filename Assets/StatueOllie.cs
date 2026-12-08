using UnityEngine;
using UnityEngine.InputSystem;

// Ollie loitering beside the Orca statue (StoryDirector puts him there once the player has started
// talking to a second guardian, and takes him away for good once they open the statue to solve the
// anagram). E near him plays StoryScript.OllieAtStatue in the story's dialogue box, as often as the
// player likes; the player cannot move while he talks. During the potion hunt he waves them off.
// Runs before the player and pickups so the press that starts a talk moves and picks up nothing.
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(OllieFigure))]
public class StatueOllie : MonoBehaviour, IInteractable
{
    public const float TalkRadius = 2f;
    // How far out from the statue's middle he stands, past its widest side.
    public const float StatueGap = 2.6f;
    public const string BusyLine = "OLLIE: Looks like you've got your hands full, kid. I'll be here.";

    // The sides of the statue he tries, in degrees round from the way the player comes: off to one
    // side first, so he never takes Orca's waiting spot (DolphinWordPuzzle.OrcaWaitingSpot) on the
    // player's own side, nor the side they walk up to.
    private static readonly float[] Sides = { 90f, -90f, 135f, -135f, 45f, -45f, 180f };

    private Transform player;
    private OllieFigure figure;
    private float promptAlpha;

    public OllieFigure Figure => figure != null ? figure : figure = GetComponent<OllieFigure>();

    private void OnEnable() => Interactables.Add(this);

    private void OnDisable() => Interactables.Remove(this);

    private void Update()
    {
        if (PauseMenu.IsPaused || GameplayDebugMenu.BlocksInput) return;
        bool active = !Interactables.Busy && !InventoryInspection.IsOpen && !TitleScreen.IsOpen && Interactables.IsNearest(this);
        promptAlpha = Mathf.MoveTowards(promptAlpha, active ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        Keyboard keyboard = Keyboard.current;
        if (active && keyboard != null && keyboard.eKey.wasPressedThisFrame) Talk();
    }

    // Starts his lines; false (nothing played) while something else holds the player.
    public bool Talk()
    {
        if (Interactables.Busy || InventoryInspection.IsOpen || PauseMenu.IsPaused || TitleScreen.IsOpen) return false;
        if (ClueMinigame.HuntUnderway)
        {
            BusyNotice.Show(BusyLine);
            return false;
        }
        promptAlpha = 0f;
        return StoryDirector.TalkToOllie();
    }

    public float InteractDistanceSqr()
    {
        if (player == null) player = Interactables.FindPlayer();
        if (player == null || !isActiveAndEnabled) return float.MaxValue;
        Vector3 delta = player.position - Figure.Ground;
        if (Mathf.Abs(delta.y) > 3f) return float.MaxValue;
        float distance = delta.x * delta.x + delta.z * delta.z;
        return distance <= TalkRadius * TalkRadius ? distance : float.MaxValue;
    }

    // Where he stands: StatueGap out past the statue's widest side, on a side away from the way the
    // player comes (from), on open ground. Without any clear ground found, the first side tried.
    public static Vector3 SpotBesideStatue(Bounds statue, Vector3 from, Transform ignore)
    {
        Vector3 towards = from - statue.center;
        towards.y = 0f;
        if (towards.sqrMagnitude < 0.01f) towards = Vector3.back;
        towards.Normalize();
        float reach = Mathf.Max(statue.extents.x, statue.extents.z) + StatueGap;
        float floor = statue.min.y;
        Vector3 fallback = default;
        for (int i = 0; i < Sides.Length; i++)
        {
            Vector3 way = Quaternion.Euler(0f, Sides[i], 0f) * towards;
            Vector3 spot = new Vector3(statue.center.x, floor, statue.center.z) + way * reach;
            if (i == 0) fallback = spot;
            if (!GroundAt(spot, floor, ignore, out float ground)) continue;
            spot.y = ground;
            if (!Physics.CheckCapsule(spot + Vector3.up * 0.45f, spot + Vector3.up * 1.7f, 0.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return spot;
        }
        return fallback;
    }

    // The highest surface under spot no more than a step over the statue's foot: the ground, not a roof.
    private static bool GroundAt(Vector3 spot, float floor, Transform ignore, out float ground)
    {
        ground = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(spot.x, floor + 3f, spot.z), Vector3.down, 12f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (ignore != null && hit.collider.transform.IsChildOf(ignore)) continue;
            if (hit.point.y <= floor + 1.2f && hit.point.y > ground) ground = hit.point.y;
        }
        return !float.IsNegativeInfinity(ground);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        InteractPrompt.Draw(Figure.HeadTop, 10f, "E", "Talk", 3, promptAlpha);
    }
}
