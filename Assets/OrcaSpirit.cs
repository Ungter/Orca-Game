using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Orca's spirit in the world: the title screen's orca sprite, floating and bobbing a little above
// the ground with a soft blue glow, always facing the camera. It waits where it is put, leads the
// player to a destination, trails the player when there is nowhere to lead, or fades away.
// Leading, he goes a little faster than the player walks (LeadPace), hurries to catch up when they
// have gone on ahead, eases off and then waits whenever they fall behind. His way runs over the
// island's walkable survey (ClueMap) along the sidewalks (SidewalkRoute): the cheapest walk is
// pulled taut into straight runs that never cut a blocked corner (SidewalkRoute.Steer), and making
// no headway for StuckTime, or finding himself well off the walkable ground, he hops back onto it.
// Trailing, he keeps off the camera's side of the player; in conversations he stands beside the
// player, and he is never drawn bigger on screen than he would be level with the player (nor
// more than MaxScreenShare of it), fading if the lens comes right up to him. On a ferry crossing
// he never teleports: he glides beside the boat (StepEscort) and, after landing or a cancel,
// glides back to the player's side (rejoining) instead of snapping.
[DisallowMultipleComponent]
public class OrcaSpirit : MonoBehaviour
{
    public enum Mode { Waiting, Following, Leading, Vanishing }

    public const string SpriteResource = "TitleScreen/Orca Sprite";
    private const float Length = 1.6f;
    // Each frame of the sheet is square, Length a side; the pivot is a quarter of the way up.
    private const float FrameHeight = Length;
    private const float Hover = 0.75f;
    private const float FollowDistance = 2.2f;
    private const float FollowSmoothTime = 0.3f;
    private const float TeleportDistance = 30f;
    // Crossing by ferry he never teleports: he glides beside the boat in EscortGlide seconds (at
    // least; no faster than EscortGlideSpeed m/s) and keeps its heading eased at EscortTurnRate.
    private const float EscortGlide = 0.5f;
    private const float EscortGlideSpeed = 25f;
    private const float EscortTurnRate = 6f;
    private const float FrameTime = 0.5f;
    // Leading: this many times as fast as the player walks (PlayerController.WalkSpeed), so he
    // stays out in front; LeadSpeed without a PlayerController.
    public const float LeadPace = 1.35f;
    private const float FallbackWalkSpeed = 5f;
    public const float LeadSpeed = FallbackWalkSpeed * LeadPace;
    // With the player gone on ahead he hurries: HurryPace times his lead speed, up to CatchUpPace
    // once they are CatchUpGap metres further along the way than he is.
    public const float HurryPace = 1.2f;
    public const float CatchUpPace = 2.2f;
    private const float CatchUpGap = 12f;
    // Further behind than this and Orca stops for the player; closer than ResumeDistance he goes
    // on. In between he eases down towards StragglerPace of his speed instead of stopping dead.
    public const float WaitDistance = 8f;
    public const float ResumeDistance = 4.5f;
    private const float StragglerPace = 0.4f;
    // This close to the destination he has arrived and hovers there.
    public const float ArriveRadius = 2.5f;
    // A goal this far past the island's nearest walkable spot (the boat off the dock) is crossed to straight.
    private const float BeyondIsland = 6f;
    // How many survey spots along the way he looks for the furthest one he can walk straight to.
    private const int Lookahead = 24;
    // Room kept from walls and corners either side of a straight run.
    private const float Clearance = 0.4f;
    // Making no headway along the way for this long, he hops HopSpots spots further along it.
    public const float StuckTime = 2f;
    private const int HopSpots = 6;
    // Further than this off the walkable ground (over a roof, out over the sea) he hops back onto it.
    private const float OffWayHop = 4f;
    // On screen: never taller than this share of the view, never bigger than level with the player.
    public const float MaxScreenShare = 0.3f;
    private const float MinScale = 0.3f;
    private const float ScaleRate = 3f;
    // Nearer the lens than FadeFar he fades, gone at FadeNear.
    private const float FadeNear = 0.8f;
    private const float FadeFar = 2f;
    // How fast the drawn height follows the ground (curbs and steps without a jolt).
    private const float GroundRate = 6f;

    private static Sprite[] frames;

    private Transform player;
    private PlayerController walker;
    private SpriteRenderer body;
    private Light glow;
    private Vector3 anchor;
    private Vector3 velocity;
    private float alpha;
    private float time;
    private bool facingRight;
    private Vector3 goal;
    private int[] field;
    private int[] steps;
    private int fieldGoal = -1;
    private ClueMap fieldMap;
    private bool fieldAlongSidewalks;
    private readonly List<int> way = new List<int>();
    // Metres left to walk along the survey for Orca and the player; -1 when not both known.
    private float orcaRemaining = -1f;
    private float playerRemaining = -1f;
    private float stuckTime;
    private float bestProgress = float.MaxValue;
    private bool progressOnField;
    private float sideSign = 1f;
    private bool steppingAside;
    private float scale = 1f;
    private float fade = 1f;
    private float shownGround = float.NaN;
    private float stepDelta = 0.016f;
    // Ferry escort: see StepEscort. Plain values only (a script reload must not lose them as arrays would).
    private bool escorting;
    private bool rejoining;
    private float escortSide = 1f;
    private float escortBlend;
    private float escortDuration = EscortGlide;
    private Vector3 escortFrom;
    private Vector3 escortForward = Vector3.right;

    public Mode CurrentMode { get; private set; }
    public Vector3 Anchor => anchor;
    public Vector3 Goal => goal;
    // Travelling beside the ferry's boat, or gliding back to the player after the crossing.
    public bool IsEscorting => escorting;
    public bool IsRejoining => rejoining;
    // Leading, but stopped until the player catches up.
    public bool IsWaitingForPlayer { get; private set; }
    // Leading, and at the destination.
    public bool HasArrived { get; private set; }
    // The survey he finds his way over; the potion hunt's (ClueMinigame) when not set.
    public ClueMap Map { get; set; }
    // How much he is drawn shrunk to keep a sensible size on screen (1 = full size).
    public float Scale => scale;

    public static OrcaSpirit Create(Scene scene, Vector3 at, Transform player)
    {
        var spirit = new GameObject("Orca spirit");
        if (scene.IsValid()) SceneManager.MoveGameObjectToScene(spirit, scene);
        OrcaSpirit orca = spirit.AddComponent<OrcaSpirit>();
        orca.player = player;
        orca.WaitAt(at);
        return orca;
    }

    private void Awake()
    {
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = Frames()?[0];
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        body.receiveShadows = false;
        Transform found = Interactables.FindPlayer();
        if (found != null && found.TryGetComponent(out SpriteRenderer playerSprite) && playerSprite.sharedMaterial != null)
            body.sharedMaterial = playerSprite.sharedMaterial;
        var light = new GameObject("Spirit glow");
        light.transform.SetParent(transform, false);
        light.transform.localPosition = new Vector3(0f, 0.6f, -0.3f);
        glow = light.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.55f, 0.82f, 1f);
        glow.range = 4f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
    }

    private static Sprite[] Frames()
    {
        if (frames != null && frames[0] != null) return frames;
        Texture2D texture = Resources.Load<Texture2D>(SpriteResource);
        if (texture == null) return null;
        texture.filterMode = FilterMode.Point;
        float half = texture.height * 0.5f;
        float ppu = texture.width / Length;
        frames = new[]
        {
            Sprite.Create(texture, new Rect(0f, half, texture.width, half), new Vector2(0.5f, 0.25f), ppu),
            Sprite.Create(texture, new Rect(0f, 0f, texture.width, half), new Vector2(0.5f, 0.25f), ppu),
        };
        foreach (Sprite frame in frames) frame.hideFlags = HideFlags.HideAndDontSave;
        return frames;
    }

    public void WaitAt(Vector3 at)
    {
        gameObject.SetActive(true);
        escorting = false;
        rejoining = false;
        anchor = at;
        velocity = Vector3.zero;
        CurrentMode = Mode.Waiting;
        Place(true);
    }

    public void Follow()
    {
        gameObject.SetActive(true);
        CurrentMode = Mode.Following;
    }

    // Shows the player the way to destination; the player follows.
    public void Lead(Vector3 destination)
    {
        gameObject.SetActive(true);
        if (CurrentMode != Mode.Leading)
        {
            CurrentMode = Mode.Leading;
            IsWaitingForPlayer = false;
            ResetProgress();
        }
        if ((destination - goal).sqrMagnitude > 0.01f)
        {
            HasArrived = false;
            ResetProgress();
        }
        goal = destination;
    }

    public void Vanish() => CurrentMode = Mode.Vanishing;

    private void Update() => Step(Time.deltaTime);

    // One frame of his life. Public so tests can drive it.
    public void Step(float dt)
    {
        stepDelta = dt;
        time += dt;
        if (player == null) player = Interactables.FindPlayer();
        alpha = Mathf.MoveTowards(alpha, CurrentMode == Mode.Vanishing ? 0f : 1f, dt / 0.8f);
        if (CurrentMode == Mode.Vanishing && alpha <= 0f)
        {
            gameObject.SetActive(false);
            return;
        }

        if (player != null)
        {
            // On a ferry crossing he travels beside the boat instead of following (and never teleports).
            Transform boat = LighthouseFerry.CrossingBoat;
            if (boat != null && (escorting || CurrentMode == Mode.Following || CurrentMode == Mode.Leading))
                StepEscort(boat, dt);
            else
            {
                if (escorting) EndEscort();
                if (CurrentMode == Mode.Leading) StepLead(dt);
                if (CurrentMode == Mode.Following) StepFollow(dt);
                else if (Interactables.Busy) StepAside(dt);
                else steppingAside = false;
            }
        }
        float ground = Place(false);
        // Leading over hills, the anchor rides the ground so the next ray still finds it.
        if (CurrentMode == Mode.Leading) anchor.y = ground;
    }

    // Crossing by ferry: glides (EscortGlide, longer from far off) to a slot beside the boat, then
    // keeps it, its side fixed and its heading eased so the boat's turns and its snap to the dock
    // never swing him.
    private void StepEscort(Transform boat, float dt)
    {
        Vector3 forward = Flat(boat.forward);
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.right;
        if (!escorting)
        {
            escorting = true;
            rejoining = false;
            steppingAside = false;
            IsWaitingForPlayer = false;
            escortFrom = anchor;
            escortBlend = 0f;
            escortForward = forward;
            Vector3 off = Flat(anchor - boat.position);
            escortSide = Vector3.Dot(off, Vector3.Cross(Vector3.up, forward)) < 0f ? -1f : 1f;
            escortDuration = Mathf.Max(EscortGlide, off.magnitude / EscortGlideSpeed);
        }
        escortForward = Vector3.Slerp(escortForward, forward, 1f - Mathf.Exp(-EscortTurnRate * dt)).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, escortForward);
        LighthouseFerry ferry = LighthouseFerry.Crossing;
        float beside = ferry != null ? ferry.EscortDistance : FollowDistance + 1f;
        Vector3 slot = boat.position + right * (escortSide * beside) + escortForward * (beside * 0.3f);
        escortBlend = Mathf.MoveTowards(escortBlend, 1f, dt / escortDuration);
        float eased = escortBlend * escortBlend * (3f - 2f * escortBlend);
        Vector3 before = anchor;
        anchor = Vector3.Lerp(escortFrom, slot, eased);
        velocity = dt > 0f ? (anchor - before) / dt : Vector3.zero;
        Face(anchor - before);
    }

    // The crossing is over (landed, cancelled or the boat gone): he carries on following from where
    // he is, gliding to the player's side rather than snapping if the crossing left him far off.
    public void EndEscort()
    {
        if (!escorting) return;
        escorting = false;
        rejoining = true;
        if (CurrentMode == Mode.Leading) CurrentMode = Mode.Following;
    }

    // Trailing the player: FollowDistance from them on the side he is on, but never hanging
    // between the camera and the player, and beside them while they talk.
    private void StepFollow(float dt)
    {
        Vector3 away = Flat(anchor - player.position);
        Camera view = Camera.main;
        if (rejoining && away.magnitude < FollowDistance * 3f) rejoining = false;
        if (!rejoining && away.magnitude > TeleportDistance)
        {
            Vector3 behind = view != null ? -Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized : Vector3.back;
            anchor = player.position + behind * FollowDistance;
            velocity = Vector3.zero;
            return;
        }
        if (away.sqrMagnitude < 0.01f) away = Vector3.back;
        Vector3 target = player.position + away.normalized * FollowDistance;
        if (view != null)
        {
            Vector3 toCamera = Flat(view.transform.position - player.position);
            if (toCamera.sqrMagnitude > 0.01f &&
                (Interactables.Busy || Vector3.Dot(away.normalized, toCamera.normalized) > 0.5f))
                target = BesideSpot(view);
        }
        Vector3 before = anchor;
        float maxSpeed = Pace() * CatchUpPace;
        if (rejoining) maxSpeed = Mathf.Max(maxSpeed, away.magnitude * 0.5f);
        anchor = Vector3.SmoothDamp(anchor, target, ref velocity, FollowSmoothTime, maxSpeed, dt);
        Face(anchor - before);
    }

    // In a conversation, waiting or leading: out of the lens's way when he is between the
    // camera and the player (a statue's front, a close conversation shot), over to their side.
    private void StepAside(float dt)
    {
        Camera view = Camera.main;
        if (view == null) return;
        if (!steppingAside)
        {
            Vector3 lens = view.transform.position, forward = view.transform.forward;
            float depth = Vector3.Dot(anchor + Vector3.up * Hover - lens, forward);
            float playerDepth = Vector3.Dot(player.position - lens, forward);
            steppingAside = depth < playerDepth - 0.3f;
            if (!steppingAside) return;
        }
        Vector3 target = BesideSpot(view);
        Vector3 before = anchor;
        anchor = Vector3.SmoothDamp(anchor, target, ref velocity, FollowSmoothTime, Pace() * CatchUpPace, dt);
        Face(anchor - before);
        if (Flat(target - anchor).magnitude < 0.3f) steppingAside = false;
    }

    // Beside the player as the camera sees them, a little further from the lens, on the side he is on.
    private Vector3 BesideSpot(Camera view)
    {
        Vector3 toCamera = Flat(view.transform.position - player.position);
        if (toCamera.sqrMagnitude < 0.01f) toCamera = -Flat(view.transform.forward);
        if (toCamera.sqrMagnitude < 0.0001f) toCamera = Vector3.back;
        toCamera.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, toCamera);
        float side = Vector3.Dot(Flat(anchor - player.position), right);
        if (Mathf.Abs(side) > 0.2f) sideSign = Mathf.Sign(side);
        return player.position + (right * sideSign - toCamera * 0.4f).normalized * FollowDistance;
    }

    // His lead speed: LeadPace times the player's walk.
    private float Pace()
    {
        if (player != null && (walker == null || walker.transform != player)) walker = player.GetComponent<PlayerController>();
        return walker != null ? Mathf.Max(walker.WalkSpeed, FallbackWalkSpeed) * LeadPace : LeadSpeed;
    }

    // One step of leading the player towards the goal. Public so tests can drive it.
    public void StepLead(float deltaTime)
    {
        if (player == null) return;
        Vector3 toPlayer = Flat(player.position - anchor);
        if (toPlayer.magnitude > TeleportDistance)
        {
            // Lost the player (a ride, a rescue): back to their side, on the way to the goal.
            Vector3 toGoal = Flat(goal - player.position);
            anchor = player.position + (toGoal.sqrMagnitude > 0.01f ? toGoal.normalized : Vector3.forward) * FollowDistance;
            IsWaitingForPlayer = false;
            ResetProgress();
            return;
        }
        // Conversations and games hold him where he is.
        if (Interactables.Busy)
        {
            ResetProgress();
            return;
        }

        float orcaToGoal = Flat(goal - anchor).magnitude;
        Vector3 next = Waypoint(out bool there, out bool offWay);
        // There: close enough, or as close as walking gets (a door in a wall, a statue's plinth).
        if (orcaToGoal <= ArriveRadius || there)
        {
            HasArrived = true;
            IsWaitingForPlayer = false;
            Face(toPlayer);
            ResetProgress();
            return;
        }
        HasArrived = false;
        // How far each still has to go: along the survey's way when both are on it, else as the crow flies.
        bool alongWay = orcaRemaining >= 0f && playerRemaining >= 0f;
        float orcaLeft = alongWay ? orcaRemaining : orcaToGoal;
        float playerLeft = alongWay ? playerRemaining : Flat(goal - player.position).magnitude;
        bool behind = playerLeft > orcaLeft;
        float gapAhead = orcaLeft - playerLeft;
        float gap = toPlayer.magnitude;
        if (IsWaitingForPlayer) IsWaitingForPlayer = behind && gap > ResumeDistance;
        else IsWaitingForPlayer = behind && gap >= WaitDistance;
        if (IsWaitingForPlayer)
        {
            Face(toPlayer);
            ResetProgress();
            return;
        }

        float pace = Pace();
        float speed = pace;
        if (gapAhead > 1f) speed *= Mathf.Lerp(HurryPace, CatchUpPace, Mathf.InverseLerp(1f, CatchUpGap, gapAhead));
        else if (behind) speed *= Mathf.Lerp(1f, StragglerPace, Mathf.InverseLerp(ResumeDistance, WaitDistance, gap));
        if (offWay) speed = Mathf.Max(speed, pace * HurryPace);
        Vector3 step = Flat(next - anchor);
        float move = speed * Mathf.Max(0f, deltaTime);
        Vector3 before = anchor;
        anchor += step.magnitude <= move ? step : step.normalized * move;
        Face(anchor - before);
        TrackProgress(deltaTime);
    }

    private void ResetProgress()
    {
        stuckTime = 0f;
        bestProgress = float.MaxValue;
    }

    // Watches for headway along the way (the cost field falling, or the goal getting nearer off
    // it); none for StuckTime and he hops on along the way.
    private void TrackProgress(float deltaTime)
    {
        ClueMap map = fieldMap;
        int s = map != null && map == CurrentMap() && field != null ? map.SampleAt(anchor) : -1;
        bool onField = s >= 0 && s < field.Length && field[s] != ClueMap.Unreachable;
        float progress = onField ? field[s] : Flat(goal - anchor).magnitude;
        if (onField != progressOnField)
        {
            progressOnField = onField;
            ResetProgress();
        }
        if (progress < bestProgress - (onField ? 0f : 0.25f))
        {
            bestProgress = progress;
            stuckTime = 0f;
            return;
        }
        stuckTime += Mathf.Max(0f, deltaTime);
        if (stuckTime >= StuckTime) Hop();
    }

    // Unstuck: a few spots further along the way, or a few metres on towards the goal without one.
    private void Hop()
    {
        ClueMap map = CurrentMap();
        if (map != null && way.Count >= 2)
        {
            Vector3 spot = map.SamplePosition(way[Mathf.Min(HopSpots, way.Count - 1)]);
            anchor = new Vector3(spot.x, anchor.y, spot.z);
        }
        else
        {
            Vector3 toGoal = Flat(goal - anchor);
            anchor += Vector3.ClampMagnitude(toGoal, HopSpots * (map != null ? map.SampleSize : 1f));
        }
        velocity = Vector3.zero;
        ResetProgress();
    }

    private ClueMap CurrentMap() => Map != null ? Map : ClueMinigame.Current != null ? ClueMinigame.Current.Map : null;

    // Where to head next: the furthest point he can walk straight to along the cheapest walk to
    // the goal over the island's survey, which keeps to the sidewalks (SidewalkRoute); the plain
    // shortest walk until the sidewalks have been found; straight at the goal with no survey (yet)
    // or no way over it. offWay: off the survey's walkable ground, on his way back onto it.
    private Vector3 Waypoint(out bool there, out bool offWay)
    {
        there = false;
        offWay = false;
        orcaRemaining = -1f;
        playerRemaining = -1f;
        ClueMap map = CurrentMap();
        if (map == null || !map.IsReady)
        {
            way.Clear();
            return goal;
        }
        SidewalkRoute route = SidewalkRoute.For(map);
        int target = route.NearestOnIsland(goal, 25);
        if (target < 0)
        {
            way.Clear();
            return goal;
        }
        bool alongSidewalks = route.Advance(2500);
        if (fieldMap != map || fieldGoal != target || field == null || field.Length != map.SampleCount ||
            fieldAlongSidewalks != alongSidewalks)
        {
            if (fieldMap != map || fieldGoal != target) ResetProgress();
            if (field == null || field.Length != map.SampleCount) field = new int[map.SampleCount];
            if (steps == null || steps.Length != map.SampleCount) steps = new int[map.SampleCount];
            map.StepDistances(target, steps);
            if (alongSidewalks) route.Distances(target, field);
            else System.Array.Copy(steps, field, steps.Length);
            fieldMap = map;
            fieldGoal = target;
            fieldAlongSidewalks = alongSidewalks;
        }
        Vector3 targetSpot = map.SamplePosition(target);
        bool beyond = Flat(goal - targetSpot).magnitude > BeyondIsland;
        int s = map.SampleAt(anchor);
        if (s < 0 || field[s] == ClueMap.Unreachable)
        {
            way.Clear();
            // Past the island's last spot on the way out to a goal beyond it: straight on.
            if (Flat(goal - anchor).magnitude < Flat(goal - targetSpot).magnitude) return goal;
            // Off the way (not yet on the island, or nudged off it): back to the nearest spot
            // from which the goal can be walked to, hopping there when it is more than a step away.
            int near = NearestReachable(map, anchor, 15);
            if (near < 0) return goal;
            offWay = true;
            Vector3 back = map.SamplePosition(near);
            if (Flat(back - anchor).magnitude > OffWayHop)
            {
                anchor = new Vector3(back.x, anchor.y, back.z);
                velocity = Vector3.zero;
            }
            return back;
        }
        int ps = map.SampleAt(player.position);
        if (ps >= 0 && steps[s] != ClueMap.Unreachable && steps[ps] != ClueMap.Unreachable)
        {
            orcaRemaining = steps[s] * map.SampleSize;
            playerRemaining = steps[ps] * map.SampleSize;
        }
        // One step from the goal's spot: there, unless the goal lies well beyond the island's
        // walkable ground (the boat at the end of the dock), which he crosses straight to.
        if (steps[s] <= 1)
        {
            way.Clear();
            if (beyond) return goal;
            there = true;
            return anchor;
        }
        int aim = route.Steer(anchor, field, target, Lookahead, Clearance, alongSidewalks, way);
        return aim < 0 ? goal : map.SamplePosition(aim);
    }

    private int NearestReachable(ClueMap map, Vector3 at, int reach)
    {
        int sx = Mathf.FloorToInt((at.x - map.Origin.x) / map.SampleSize);
        int sz = Mathf.FloorToInt((at.z - map.Origin.y) / map.SampleSize);
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            int x = sx + dx, z = sz + dz;
            if (x < 0 || z < 0 || x >= map.SamplesX || z >= map.SamplesZ) continue;
            int sample = z * map.SamplesX + x;
            if (field[sample] == ClueMap.Unreachable) continue;
            float distance = dx * dx + dz * dz;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = sample;
        }
        return best;
    }

    // The sprite looks left; it turns while moving right across the screen.
    private void Face(Vector3 direction)
    {
        Camera view = Camera.main;
        if (view == null) return;
        float sideways = Vector3.Dot(direction, view.transform.right);
        if (Mathf.Abs(sideways) > 0.002f) facingRight = sideways > 0f;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // Floats over the ground under the anchor, bobbing. Returns the ground's height.
    private float Place(bool snap)
    {
        // The highest surface no more than a metre over the anchor: the ground, not a roof or a tree.
        float ground = float.NegativeInfinity;
        // Beside the boat the anchor already rides the water; the seabed below is not his ground.
        if (!escorting)
            foreach (RaycastHit hit in Physics.RaycastAll(anchor + Vector3.up * 3f, Vector3.down, 12f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (player != null && hit.collider.transform.IsChildOf(player)) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.point.y <= anchor.y + 1f && hit.point.y > ground) ground = hit.point.y;
            }
        if (float.IsNegativeInfinity(ground)) ground = anchor.y;
        if (snap || float.IsNaN(shownGround) || Mathf.Abs(ground - shownGround) > 3f) shownGround = ground;
        else shownGround = Mathf.MoveTowards(shownGround, ground, GroundRate * stepDelta);
        transform.position = new Vector3(anchor.x, shownGround + Hover * scale + Mathf.Sin(time * 2.2f) * 0.12f, anchor.z);
        return ground;
    }

    // How big to draw him: never taller than MaxScreenShare of the view and, nearer the camera
    // than the player, no bigger on screen than he would be level with them, so a conversation
    // shot or a camera swung round never fills the screen with him. Fades right at the lens.
    private void UpdateScale(Camera view, float dt)
    {
        float target = 1f;
        fade = 1f;
        if (view != null && !view.orthographic)
        {
            Vector3 lens = view.transform.position, forward = view.transform.forward;
            float depth = Vector3.Dot(transform.position + Vector3.up * (FrameHeight * 0.25f) - lens, forward);
            if (depth > 0.01f)
            {
                float screen = 2f * depth * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
                target = Mathf.Min(target, MaxScreenShare * screen / FrameHeight);
                if (player != null)
                {
                    float playerDepth = Vector3.Dot(player.position - lens, forward);
                    if (playerDepth > depth) target = Mathf.Min(target, depth / playerDepth);
                }
                fade = Mathf.InverseLerp(FadeNear, FadeFar, depth);
            }
        }
        target = Mathf.Clamp(target, MinScale, 1f);
        scale = Mathf.MoveTowards(scale, target, ScaleRate * dt);
        transform.localScale = new Vector3(scale, scale, scale);
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (view != null) transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
        UpdateScale(view, Time.deltaTime);
        if (body == null) return;
        Sprite[] sheet = Frames();
        if (sheet != null) body.sprite = sheet[Mathf.FloorToInt(time / FrameTime) % 2];
        // The sprite looks left; flipped while it drifts right across the screen.
        body.flipX = facingRight;
        body.color = new Color(0.9f, 0.97f, 1f, 0.88f * alpha * fade);
        glow.intensity = 1.4f * alpha * fade;
    }
}
