using System;
using System.Collections.Generic;
using UnityEngine;

// A cell of the hex board, in axial coordinates. The hexes are "pointy-top" seen from above:
// flat sides face +x and -x, so direction 0 is +x and the rest follow anticlockwise (towards +z)
// every 60 degrees.
public readonly struct Hex : IEquatable<Hex>
{
    public readonly int Q;
    public readonly int R;

    public static readonly Hex[] Directions =
    {
        new Hex(1, 0), new Hex(0, 1), new Hex(-1, 1), new Hex(-1, 0), new Hex(0, -1), new Hex(1, -1)
    };

    public Hex(int q, int r)
    {
        Q = q;
        R = r;
    }

    public Hex Neighbour(int direction)
    {
        Hex step = Directions[((direction % 6) + 6) % 6];
        return new Hex(Q + step.Q, R + step.R);
    }

    public static int Distance(Hex a, Hex b)
    {
        int dq = a.Q - b.Q, dr = a.R - b.R;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    public bool Equals(Hex other) => Q == other.Q && R == other.R;
    public override bool Equals(object obj) => obj is Hex other && Equals(other);
    public override int GetHashCode() => (Q * 73856093) ^ (R * 19349663);
    public static bool operator ==(Hex a, Hex b) => a.Equals(b);
    public static bool operator !=(Hex a, Hex b) => !a.Equals(b);
    public override string ToString() => "(" + Q + ", " + R + ")";
}

// Where the hexes sit in the world: centres, corners and which hex a point falls in. Radius is
// centre to corner; neighbouring centres are sqrt(3) x radius apart.
public readonly struct HexGrid
{
    public readonly Vector2 Origin;
    public readonly float Radius;

    public HexGrid(Vector2 origin, float radius)
    {
        Origin = origin;
        Radius = Mathf.Max(0.01f, radius);
    }

    public float Width => Mathf.Sqrt(3f) * Radius;

    public Vector2 Centre(Hex hex) =>
        Origin + new Vector2(Width * (hex.Q + hex.R * 0.5f), 1.5f * Radius * hex.R);

    public Vector3 Centre(Hex hex, float y)
    {
        Vector2 c = Centre(hex);
        return new Vector3(c.x, y, c.y);
    }

    // Corner i sits between edge i-1 and edge i; edge i (corner i to corner i+1) faces direction i.
    public Vector2 Corner(Hex hex, int corner)
    {
        float angle = (60f * corner - 30f) * Mathf.Deg2Rad;
        return Centre(hex) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Radius;
    }

    public Hex At(float x, float z)
    {
        float px = x - Origin.x, pz = z - Origin.y;
        float r = pz / (1.5f * Radius);
        float q = px / Width - r * 0.5f;
        // Round in cube coordinates so the nearest centre always wins.
        float s = -q - r;
        int rq = Mathf.RoundToInt(q), rr = Mathf.RoundToInt(r), rs = Mathf.RoundToInt(s);
        float dq = Mathf.Abs(rq - q), dr = Mathf.Abs(rr - r), ds = Mathf.Abs(rs - s);
        if (dq > dr && dq > ds) rq = -rr - rs;
        else if (dr > ds) rr = -rq - rs;
        return new Hex(rq, rr);
    }
}

// The rules of the lighthouse's final game, with nothing in the world: the island is a set of
// hexes, the houses are walls from the start, and each turn the player strikes one hex with the
// lighthouse's light (a wall of light rises round it) and then the villain takes one step towards the
// shore by the shortest way. Standing on a shore hex (one the board does not surround on every
// side) at his turn, he gets away into the sea; once no way to the shore is left he is trapped.
//
// He starts on the caller's start (or else a fixed hex in the heart of the island), and Reset puts
// the board back as it began, or with him on a new start, for another go. Now and then
// (BlunderChance, one step in three by default) he loses his head and steps onto an open neighbour
// off every shortest way to the shore instead; the dice are a System.Random the caller can seed or
// swap (Random). CanTrapWithin searches whether some strikes are sure to shut him in however he runs
// by the shortest way (LighthouseMouseTrap only starts him where it can).
//
// The second stage adds some rules, all off until used, so a board without them plays as before:
//  - Turn counts his turns this go. With StrikeLife above 0 a strike fades: made on turn T it blocks
//    his turns T+1 to T+StrikeLife and is raised again at the end of the last of them (a lasting
//    strike never fades), unless that turn shut him in: then every strike stays. Faded lists what
//    was raised at the end of his last turn.
//  - Sticky hexes (Splash, Spill): stepping onto one stops him, and his next turn is lost (a Stuck
//    step), even from the shore. A spill grows one ring wider at the end of each of its turns.
//  - A guarded shore (Guard): an orca patrols some shore hexes for some turns. He escapes only from
//    an exit, a shore hex that is not guarded, and runs for the nearest open exit. When only guarded
//    shore can be reached he goes to the nearest of it and waits there (a Waited step); he is trapped
//    only when no open shore hex at all can be reached.
//  - Push moves him back inland (an orca's breach) without taking a turn.
//  - With GustEvery above 0, every that many turns a gust makes him take two steps, the second by
//    the same rules (so from an exit it is his escape), unless the first stuck him or ended the game.
//  - Foresee gives a hint: his next turn takes no blunder and breaks ties by the first hex in the
//    board's order, which PredictStep and SuggestStrike then rely on.
//  - Glare (the third stage's lighthouse beam): hexes he fears and never steps onto while he has
//    another way to an exit. When every way out runs through the glare (or a wall) he is caught in
//    the light where he stands (a Snared step, the board Trapped); pushed into it, likewise.
//  - Holding his course (HoldsCourse, the third stage): between equally short steps he takes the one
//    that turns him least from the way his last step went (Course, StartCourse after a reset), then
//    the first in the board's order, so where he goes next can be read.
//  - Shut in while stuck in a sticky hex, he is trapped on the turn he loses, not a turn later.
// The search (CanTrapWithin) knows only guards, treated as lasting for as long as it looks; it
// ignores stickiness, fading strikes and gusts, so it is a proof only on boards without them.
public sealed class MouseTrapBoard
{
    public enum Outcome { Playing, Trapped, Escaped }

    // Snared: caught in the light (every way out ran through the glare), where he stood.
    public enum StepKind { None, Moved, Escaped, Trapped, Stuck, Waited, Snared }

    public const double DefaultBlunderChance = 1.0 / 3.0;

    public readonly struct Step
    {
        public readonly StepKind Kind;
        public readonly Hex From;
        public readonly Hex To;
        // Escaped: the direction he leaves the board in (towards the sea).
        public readonly int Direction;
        // Moved: he stepped off every shortest way to the shore (a blunder).
        public readonly bool Blunder;
        // Where his turn began, and where the first step of a gust ended (the start again when there
        // was no gust). From, To, Direction and Blunder describe the last step he took.
        public readonly Hex Start;
        public readonly Hex Via;
        public readonly bool Gusted;

        public Step(StepKind kind, Hex from, Hex to, int direction, bool blunder = false)
            : this(kind, from, from, from, to, direction, blunder, false)
        {
        }

        public Step(StepKind kind, Hex start, Hex via, Hex from, Hex to, int direction, bool blunder, bool gusted)
        {
            Kind = kind;
            Start = start;
            Via = via;
            From = from;
            To = to;
            Direction = direction;
            Blunder = blunder;
            Gusted = gusted;
        }
    }

    // A spill of the potion: the hexes it covers and how many more rings it will grow.
    private sealed class Puddle
    {
        public readonly HashSet<Hex> Cells = new HashSet<Hex>();
        public int Left;
    }

    private enum Plan { Escape, Trap, Wait, Step, Forced }

    private readonly HashSet<Hex> cells;
    private readonly HashSet<Hex> walls;
    private readonly HashSet<Hex> sunk = new HashSet<Hex>();
    // Fading strikes: the turn at the end of which each one is raised again.
    private readonly Dictionary<Hex, int> expiry = new Dictionary<Hex, int>();
    private readonly HashSet<Hex> sticky = new HashSet<Hex>();
    private readonly List<Puddle> puddles = new List<Puddle>();
    // Guarded shore hexes: the turn at the end of which each guard leaves.
    private readonly Dictionary<Hex, int> guards = new Dictionary<Hex, int>();
    private readonly List<Hex> faded = new List<Hex>();
    private readonly List<Hex> spread = new List<Hex>();
    private readonly List<Hex> pushed = new List<Hex>();
    // Scratch lists, reused to keep a turn free of garbage.
    private readonly List<Hex> planned = new List<Hex>();
    private readonly List<Hex> scratch = new List<Hex>();
    private bool stuck;
    private System.Random random;

    public Hex Mouse { get; private set; }
    // Where he starts: every retry, unless Reset is given a new start.
    public Hex Start { get; private set; }
    public Outcome State { get; private set; } = Outcome.Playing;
    public int Strikes { get; private set; }
    public IReadOnlyCollection<Hex> Cells => cells;
    public IReadOnlyCollection<Hex> Walls => walls;
    public IReadOnlyCollection<Hex> Sunk => sunk;
    // His turns taken this go (a turn spent stuck or waiting counts).
    public int Turn { get; private set; }
    // How many of his turns a strike lasts (0: for ever). Lasting strikes never fade.
    public int StrikeLife { get; set; }
    // Every this many turns a gust gives him a second step (0: never).
    public int GustEvery { get; set; }
    public bool GustNext => GustEvery > 0 && (Turn + 1) % GustEvery == 0;
    public IReadOnlyCollection<Hex> Sticky => sticky;
    public IReadOnlyCollection<Hex> Guarded => guards.Keys;
    // What faded, what a spill grew onto (new sticky hexes), and where he was pushed, last time.
    public IReadOnlyList<Hex> Faded => faded;
    public IReadOnlyList<Hex> Spread => spread;
    public IReadOnlyList<Hex> Pushed => pushed;
    // His next turn is lost: he stepped onto a sticky hex.
    public bool IsStuck => stuck;
    // The hint is on: his next turn takes no blunder and breaks ties by the board's order.
    public bool Foreseen { get; private set; }
    // The hexes of light he shuns (the lighthouse's beam); the game moves them as the beam turns.
    // Reset keeps them.
    public IReadOnlyCollection<Hex> Glare
    {
        get => glare;
        set => glare = value != null ? new HashSet<Hex>(value) : new HashSet<Hex>();
    }
    public bool IsGlare(Hex hex) => glare.Contains(hex);
    private HashSet<Hex> glare = new HashSet<Hex>();
    // Ties between equally short steps go to the one nearest his course (settings; Course is the
    // direction, 0 to 5, his last step went, -1 for none yet).
    public bool HoldsCourse { get; set; }
    public int StartCourse
    {
        get => startCourse;
        set
        {
            startCourse = value;
            Course = value;
        }
    }
    public int Course { get; private set; } = -1;
    private int startCourse = -1;
    // The share of his steps (0 to 1) that are blunders off the shortest way.
    public double BlunderChance { get; set; } = DefaultBlunderChance;
    // The villain's dice (blunders, ties between equally short ways, which way he swims off).
    public System.Random Random
    {
        get => random;
        set => random = value ?? new System.Random(0);
    }

    // start: his fixed start; when it is missing or not open he starts on DefaultStart instead.
    public MouseTrapBoard(IEnumerable<Hex> cells, IEnumerable<Hex> walls, int seed, Hex? start = null)
    {
        this.cells = new HashSet<Hex>(cells);
        this.walls = new HashSet<Hex>();
        if (walls != null)
            foreach (Hex wall in walls)
                if (this.cells.Contains(wall)) this.walls.Add(wall);
        random = new System.Random(seed);
        Start = start.HasValue && IsOpen(start.Value) ? start.Value : DefaultStart();
        Mouse = Start;
    }

    // A fixed hex in the heart of the island: of the central hexes, the one nearest their middle
    // (ties to the lowest q, then r), so the same board always gives the same start.
    public Hex DefaultStart()
    {
        List<Hex> central = CentralCells();
        if (central.Count == 0) return default;
        float q = 0f, r = 0f;
        foreach (Hex hex in central) { q += hex.Q; r += hex.R; }
        var middle = new Hex(Mathf.RoundToInt(q / central.Count), Mathf.RoundToInt(r / central.Count));
        Hex best = central[0];
        foreach (Hex hex in central)
            if (Hex.Distance(hex, middle) < Hex.Distance(best, middle)) best = hex;
        return best;
    }

    // Back to how the game began: every sunk hex raised, no strikes, no sticky hexes, spills or
    // guards, him free and on his start (or on a new start, if one is given and open), the turn
    // clock at 0. StrikeLife and GustEvery are settings and stay.
    public void Reset(Hex? start = null)
    {
        sunk.Clear();
        expiry.Clear();
        sticky.Clear();
        puddles.Clear();
        guards.Clear();
        faded.Clear();
        spread.Clear();
        pushed.Clear();
        stuck = false;
        Foreseen = false;
        Course = startCourse;
        Turn = 0;
        Strikes = 0;
        State = Outcome.Playing;
        if (start.HasValue && IsOpen(start.Value)) Start = start.Value;
        Mouse = Start;
    }

    public bool Contains(Hex hex) => cells.Contains(hex);
    public bool IsWall(Hex hex) => walls.Contains(hex);
    public bool IsSunk(Hex hex) => sunk.Contains(hex);
    public bool IsOpen(Hex hex) => IsOpen(hex, sunk);
    private bool IsOpen(Hex hex, HashSet<Hex> gone) => cells.Contains(hex) && !walls.Contains(hex) && !gone.Contains(hex);

    // A shore hex: the board does not surround it, so from it the villain can reach the sea.
    public bool IsShore(Hex hex)
    {
        if (!cells.Contains(hex)) return false;
        for (int d = 0; d < 6; d++)
            if (!cells.Contains(hex.Neighbour(d))) return true;
        return false;
    }

    public bool CanStrike(Hex hex) => State == Outcome.Playing && IsOpen(hex) && hex != Mouse;

    // Strikes a hex. With StrikeLife above 0 the strike fades after that many of his turns, unless
    // it is lasting.
    public bool Strike(Hex hex, bool lasting = false)
    {
        if (!CanStrike(hex)) return false;
        sunk.Add(hex);
        if (StrikeLife > 0 && !lasting) expiry[hex] = Turn + StrikeLife;
        else expiry.Remove(hex);
        Strikes++;
        return true;
    }

    // How many of his turns a sunk hex still blocks, or -1 if it is not sunk or never fades.
    public int TurnsLeft(Hex hex) => sunk.Contains(hex) && expiry.TryGetValue(hex, out int last) ? last - Turn : -1;

    // ---- The potion, the orca and the hint ----------------------------------------------------

    // Makes every hex within radius of the centre (houses excepted) sticky.
    public bool Splash(Hex centre, int radius = 1)
    {
        if (State != Outcome.Playing || !cells.Contains(centre)) return false;
        foreach (Hex cell in cells)
            if (!walls.Contains(cell) && Hex.Distance(cell, centre) <= radius) sticky.Add(cell);
        return true;
    }

    // Makes the centre sticky; at the end of each of his next growTurns turns the spill grows one
    // ring, onto every hex beside it that is not a house. Each spill grows on its own.
    public bool Spill(Hex centre, int growTurns = 3)
    {
        if (State != Outcome.Playing || !cells.Contains(centre)) return false;
        if (walls.Contains(centre)) return true;
        sticky.Add(centre);
        if (growTurns > 0)
        {
            var puddle = new Puddle { Left = growTurns };
            puddle.Cells.Add(centre);
            puddles.Add(puddle);
        }
        return true;
    }

    // The orca guards a shore hex and the shore hexes beside it through his next turns turns
    // (a later guard of the same hex lasts as long as the longer of the two).
    public bool Guard(Hex hex, int turns = 3)
    {
        if (State != Outcome.Playing || !IsShore(hex)) return false;
        int last = Turn + Mathf.Max(1, turns);
        GuardHex(hex, last);
        for (int d = 0; d < 6; d++)
        {
            Hex next = hex.Neighbour(d);
            if (IsShore(next)) GuardHex(next, last);
        }
        return true;
    }

    private void GuardHex(Hex hex, int last)
    {
        if (!guards.TryGetValue(hex, out int old) || old < last) guards[hex] = last;
    }

    public bool IsGuarded(Hex hex) => guards.ContainsKey(hex);

    // A shore hex he can escape from: shore the orca is not guarding.
    public bool IsExit(Hex hex) => IsShore(hex) && !IsGuarded(hex);

    // The orca's breach throws him back: up to steps times he is moved to the open neighbour furthest
    // from the nearest open shore hex (guarded or not), if that is further than where he stands
    // (ties by the dice). It takes no turn. Returns the steps taken; Pushed lists where he landed.
    public int Push(int steps = 2)
    {
        pushed.Clear();
        if (State != Outcome.Playing) return 0;
        Dictionary<Hex, int> toShore = ShoreDistances();
        for (int n = 0; n < steps; n++)
        {
            if (!toShore.TryGetValue(Mouse, out int here)) break;
            int far = here;
            planned.Clear();
            for (int d = 0; d < 6; d++)
            {
                Hex next = Mouse.Neighbour(d);
                if (!IsOpen(next) || !toShore.TryGetValue(next, out int distance) || distance <= here) continue;
                if (distance > far)
                {
                    far = distance;
                    planned.Clear();
                }
                if (distance == far) planned.Add(next);
            }
            if (planned.Count == 0) break;
            Mouse = planned[random.Next(planned.Count)];
            pushed.Add(Mouse);
            if (!IsGlare(Mouse)) continue;
            // Thrown into the light: caught.
            State = Outcome.Trapped;
            break;
        }
        return pushed.Count;
    }

    // The hint: his next turn takes no blunder (the dice are still rolled) and, between equally
    // short steps, takes the first in the board's order (lowest q, then r).
    public void Foresee() => Foreseen = true;

    // Where he would step on his next turn under the foreseen rule (the first step of a gust), if
    // the hex extraStrike were struck as well; Mouse if he would escape, be trapped, be stuck or
    // wait. Changes nothing and rolls no dice.
    public Hex PredictStep(Hex? extraStrike = null)
    {
        if (State != Outcome.Playing || stuck) return Mouse;
        HashSet<Hex> gone = sunk;
        if (extraStrike.HasValue && extraStrike.Value != Mouse)
        {
            gone = new HashSet<Hex>(sunk);
            gone.Add(extraStrike.Value);
        }
        if (PlanStep(gone, planned) != Plan.Step) return Mouse;
        if (HoldsCourse) return ByCourse(planned);
        planned.Sort(Compare);
        return planned[0];
    }

    // Of equally short steps, the one turning him least from his course, then the first in the
    // board's order.
    private Hex ByCourse(List<Hex> options)
    {
        Hex best = options[0];
        int bestTurn = int.MaxValue;
        foreach (Hex hex in options)
        {
            int turn = Turning(DirectionTo(Mouse, hex));
            if (turn > bestTurn || turn == bestTurn && Compare(hex, best) >= 0) continue;
            best = hex;
            bestTurn = turn;
        }
        return best;
    }

    // How far (0 to 3 sixths of a turn) a step in a direction turns him from his course.
    private int Turning(int direction)
    {
        if (Course < 0 || direction < 0) return 0;
        int turn = Math.Abs(direction - Course) % 6;
        return Math.Min(turn, 6 - turn);
    }

    // The direction (0 to 5) from a hex to its neighbour, or -1 if they aren't neighbours.
    public static int DirectionTo(Hex from, Hex to)
    {
        for (int d = 0; d < 6; d++)
            if (from.Neighbour(d) == to) return d;
        return -1;
    }

    // How his next turn would end as the board stands: Trapped with no open shore left to reach,
    // Escaped from an exit, else Playing (he steps or waits, or he is stuck and loses the turn, or
    // the game is already over). Only a gust's second step can still end it otherwise. Changes
    // nothing and rolls no dice.
    public Outcome NextTurn()
    {
        if (State != Outcome.Playing) return Outcome.Playing;
        Plan plan = PlanStep(sunk, planned);
        // Stuck, he loses the turn: only being shut in (or cornered in the light) ends it.
        if (stuck) return plan == Plan.Trap || plan == Plan.Forced ? Outcome.Trapped : Outcome.Playing;
        switch (plan)
        {
            case Plan.Trap:
            case Plan.Forced: return Outcome.Trapped;
            case Plan.Escape: return Outcome.Escaped;
            default: return Outcome.Playing;
        }
    }

    // A strike worth making: when CanTrapWithin finds a sure run, its first strike (true).
    // Otherwise (false) the likeliest open hex within reach of him: the one that puts the nearest
    // exit furthest from him, then leaves him the fewest equally short first steps, then is nearest
    // him, then comes first in the board's order. Mouse if there is no such hex.
    public bool SuggestStrike(out Hex strike, int strikes = 8, int reach = 3, int breadth = 10, int budget = 8000)
    {
        strike = Mouse;
        if (State != Outcome.Playing) return false;
        if (CanTrapWithin(strikes, out Hex first, reach, breadth, budget))
        {
            strike = first;
            return true;
        }
        // The search has just laid out the board by number (hexes are in the board's order).
        int mouse = index[Mouse];
        int best = -1, bestFar = 0, bestWays = 0, bestNear = 0;
        for (int i = 0; i < hexes.Length; i++)
        {
            int near = Hex.Distance(hexes[i], Mouse);
            if (closed[i] || i == mouse || near > searchReach) continue;
            closed[i] = true;
            FillDistances(trial);
            closed[i] = false;
            int far = trial[mouse] < 0 ? int.MaxValue : trial[mouse];
            int ways = 0;
            if (far != int.MaxValue)
                for (int d = 0; d < 6; d++)
                {
                    int next = neighbours[mouse * 6 + d];
                    if (next >= 0 && next != i && !closed[next] && trial[next] == far - 1) ways++;
                }
            if (best < 0 || far > bestFar || (far == bestFar && (ways < bestWays || (ways == bestWays && near < bestNear))))
            {
                best = i;
                bestFar = far;
                bestWays = ways;
                bestNear = near;
            }
        }
        if (best >= 0) strike = hexes[best];
        return false;
    }

    // Puts the villain on a hex of the caller's choosing (tests, a fixed start).
    public void PlaceMouse(Hex hex)
    {
        if (IsOpen(hex)) Mouse = hex;
    }

    // His turn: the turn clock ticks, then he takes his step (or two in a gust), or loses the turn
    // if he is stuck; at the end of it strikes fade, spills grow and guards leave.
    public Step MouseTurn()
    {
        if (State != Outcome.Playing) return new Step(StepKind.None, Mouse, Mouse, -1);
        Turn++;
        faded.Clear();
        spread.Clear();
        Hex start = Mouse;
        Step result;
        if (stuck)
        {
            stuck = false;
            // Shut in (or cornered in the light) while stuck: caught now, not after the turn he loses.
            Plan plan = PlanStep(sunk, planned);
            if (plan == Plan.Trap || plan == Plan.Forced)
            {
                State = Outcome.Trapped;
                result = new Step(plan == Plan.Forced ? StepKind.Snared : StepKind.Trapped, start, start, -1);
            }
            else result = new Step(StepKind.Stuck, start, start, -1);
        }
        else
        {
            result = Advance();
            if (GustEvery > 0 && Turn % GustEvery == 0 && result.Kind == StepKind.Moved && !stuck)
            {
                Step second = Advance();
                result = new Step(second.Kind, start, result.To, second.From, second.To, second.Direction, second.Blunder, true);
            }
        }
        Foreseen = false;
        EndTurn();
        return result;
    }

    // His turn taken the caller's way (the third stage's lurking in the fog): the turn clock ticks; if
    // he is stuck the turn is lost, if no exit at all can be reached he is trapped, else he steps to
    // next when it is an open neighbour (or waits); then, as after any turn, strikes fade, spills
    // grow and guards leave.
    public Step SneakTo(Hex next)
    {
        if (State != Outcome.Playing) return new Step(StepKind.None, Mouse, Mouse, -1);
        Turn++;
        faded.Clear();
        spread.Clear();
        Hex start = Mouse;
        Step result;
        if (!ShoreDistances().ContainsKey(Mouse))
        {
            stuck = false;
            State = Outcome.Trapped;
            result = new Step(StepKind.Trapped, start, start, -1);
        }
        else if (stuck)
        {
            stuck = false;
            result = new Step(StepKind.Stuck, start, start, -1);
        }
        else if (next != Mouse && IsOpen(next) && Hex.Distance(next, Mouse) == 1)
        {
            Course = DirectionTo(start, next);
            Mouse = next;
            if (sticky.Contains(Mouse)) stuck = true;
            result = new Step(StepKind.Moved, start, Mouse, -1);
        }
        else result = new Step(StepKind.Waited, start, start, -1);
        Foreseen = false;
        EndTurn();
        return result;
    }

    // One step by the rules: escape from an exit, else a step along a shortest way to the nearest
    // open exit (or, with only guarded shore in reach, to the nearest open shore), a wait on
    // such shore, or the end of the game with no shore to reach.
    private Step Advance()
    {
        Hex from = Mouse;
        Plan plan = PlanStep(sunk, planned);
        if (plan == Plan.Escape)
        {
            var ways = new List<int>();
            for (int d = 0; d < 6; d++)
                if (!cells.Contains(Mouse.Neighbour(d))) ways.Add(d);
            int direction = ways[random.Next(ways.Count)];
            State = Outcome.Escaped;
            return new Step(StepKind.Escaped, Mouse, Mouse.Neighbour(direction), direction);
        }
        if (plan == Plan.Trap)
        {
            State = Outcome.Trapped;
            return new Step(StepKind.Trapped, Mouse, Mouse, -1);
        }
        if (plan == Plan.Forced)
        {
            State = Outcome.Trapped;
            return new Step(StepKind.Snared, Mouse, Mouse, -1);
        }
        if (plan == Plan.Wait) return new Step(StepKind.Waited, from, from, -1);
        // Now and then a blunder: an open neighbour off every shortest way (always rolled, so a
        // seed gives the same game whatever the board). Foreseen, he rolls but never blunders.
        bool blunder = random.NextDouble() < BlunderChance && !Foreseen;
        if (blunder)
        {
            var astray = new List<Hex>();
            for (int d = 0; d < 6; d++)
            {
                Hex next = Mouse.Neighbour(d);
                if (IsOpen(next) && !planned.Contains(next)) astray.Add(next);
            }
            if (astray.Count > 0)
            {
                Mouse = astray[random.Next(astray.Count)];
                Course = DirectionTo(from, Mouse);
                if (sticky.Contains(Mouse)) stuck = true;
                return new Step(StepKind.Moved, from, Mouse, -1, true);
            }
        }
        if (HoldsCourse) Mouse = ByCourse(planned);
        else if (Foreseen)
        {
            planned.Sort(Compare);
            Mouse = planned[0];
        }
        else Mouse = planned[random.Next(planned.Count)];
        Course = DirectionTo(from, Mouse);
        if (sticky.Contains(Mouse)) stuck = true;
        return new Step(StepKind.Moved, from, Mouse, -1);
    }

    // What he would do from where he stands, with the hexes in gone shut: Escape from an exit, Trap
    // with no open shore to reach, Forced when every way out runs through the glare, Wait when he
    // already stands on the nearest guarded shore, else Step, with the open neighbours one nearer
    // the target in best (in direction order). He keeps out of the glare while he can.
    private Plan PlanStep(HashSet<Hex> gone, List<Hex> best)
    {
        best.Clear();
        if (IsExit(Mouse)) return Plan.Escape;
        HashSet<Hex> shunned = gone;
        if (glare.Count > 0)
        {
            shunned = new HashSet<Hex>(gone);
            foreach (Hex lit in glare)
                if (lit != Mouse) shunned.Add(lit);
        }
        Dictionary<Hex, int> toShore = ShoreDistances(shunned, true);
        if (!toShore.ContainsKey(Mouse))
        {
            // Every way out runs through the light: cornered in it.
            if (shunned != gone && ShoreDistances(gone, true).ContainsKey(Mouse)) return Plan.Forced;
            // No open exit in reach: make for the guarded shore, and wait there.
            if (guards.Count == 0) return Plan.Trap;
            shunned = gone;
            toShore = ShoreDistances(gone);
            if (!toShore.ContainsKey(Mouse)) return Plan.Trap;
        }
        int here = toShore[Mouse];
        for (int d = 0; d < 6; d++)
        {
            Hex next = Mouse.Neighbour(d);
            if (IsOpen(next, shunned) && toShore.TryGetValue(next, out int distance) && distance == here - 1) best.Add(next);
        }
        return best.Count > 0 ? Plan.Step : Plan.Wait;
    }

    // The end of his turn: strikes whose time is up are raised, each spill grows a ring, and guards
    // whose time is up leave. Shut in this turn, he is caught by the walls standing round him, so
    // none is raised: they stay on the board.
    private void EndTurn()
    {
        if (expiry.Count > 0 && State != Outcome.Trapped)
        {
            scratch.Clear();
            foreach (var pair in expiry)
                if (pair.Value <= Turn) scratch.Add(pair.Key);
            scratch.Sort(Compare);
            foreach (Hex hex in scratch)
            {
                expiry.Remove(hex);
                if (sunk.Remove(hex)) faded.Add(hex);
            }
        }
        if (puddles.Count > 0)
        {
            foreach (Puddle puddle in puddles)
            {
                scratch.Clear();
                foreach (Hex cell in puddle.Cells)
                    for (int d = 0; d < 6; d++)
                    {
                        Hex next = cell.Neighbour(d);
                        if (cells.Contains(next) && !walls.Contains(next) && !puddle.Cells.Contains(next) && !scratch.Contains(next))
                            scratch.Add(next);
                    }
                foreach (Hex hex in scratch)
                {
                    puddle.Cells.Add(hex);
                    if (sticky.Add(hex)) spread.Add(hex);
                }
                puddle.Left--;
            }
            puddles.RemoveAll(puddle => puddle.Left <= 0);
            spread.Sort(Compare);
        }
        if (guards.Count > 0)
        {
            scratch.Clear();
            foreach (var pair in guards)
                if (pair.Value <= Turn) scratch.Add(pair.Key);
            foreach (Hex hex in scratch) guards.Remove(hex);
        }
    }

    // Whether the villain could still reach the shore (he is not yet shut in).
    public bool CanReachShore() => ShoreDistances().ContainsKey(Mouse);

    // Steps from each open hex to the nearest open shore hex, over open hexes. The villain's own
    // hex counts as open.
    public Dictionary<Hex, int> ShoreDistances() => ShoreDistances(sunk);

    // With exitsOnly the distances are to the nearest open exit (shore that is not guarded).
    private Dictionary<Hex, int> ShoreDistances(HashSet<Hex> gone, bool exitsOnly = false)
    {
        var distance = new Dictionary<Hex, int>();
        var queue = new Queue<Hex>();
        foreach (Hex cell in ShoreCells())
        {
            if (IsOpen(cell, gone) && !(exitsOnly && guards.ContainsKey(cell)))
            {
                distance[cell] = 0;
                queue.Enqueue(cell);
            }
        }
        while (queue.Count > 0)
        {
            Hex cell = queue.Dequeue();
            for (int d = 0; d < 6; d++)
            {
                Hex next = cell.Neighbour(d);
                if (IsOpen(next, gone) && !distance.ContainsKey(next))
                {
                    distance[next] = distance[cell] + 1;
                    queue.Enqueue(next);
                }
            }
        }
        return distance;
    }

    private List<Hex> shoreCells;

    // The board's shore hexes, sorted (the board's hexes never change).
    private List<Hex> ShoreCells()
    {
        if (shoreCells != null) return shoreCells;
        shoreCells = new List<Hex>();
        foreach (Hex cell in cells)
            if (IsShore(cell)) shoreCells.Add(cell);
        shoreCells.Sort(Compare);
        return shoreCells;
    }

    private static int Compare(Hex a, Hex b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R);

    // ---- Can he surely be caught? ------------------------------------------------------------

    // Whether, from the board as it is now, some run of at most strikes strikes is sure to shut
    // him in however he runs by the shortest way (every tie tried; no blunders, which only lose him
    // time). Strikes are looked for within reach hexes of him, the most promising first: those that
    // put the shore furthest from him, then leave him the fewest ways on. Limiting breadth (strikes
    // tried each turn) or budget (positions looked at) makes it quick but it may then miss a run:
    // true is still sure, false only means none was found. firstStrike opens the run.
    // The first waits strikes of the run are made without him moving in between (free strikes, like
    // an instant bolt). The search takes the guards as they are now to last for good: an exit is a
    // shore hex that is not guarded, and he is caught once none can be reached. It ignores sticky
    // hexes, fading strikes and gusts, so it is a proof only on a board without them. It changes
    // neither the board nor its dice.
    public bool CanTrapWithin(int strikes, out Hex firstStrike, int reach = 3, int breadth = int.MaxValue, int budget = int.MaxValue, int waits = 0)
    {
        firstStrike = default;
        if (State != Outcome.Playing) return State == Outcome.Trapped;
        BuildIndex();
        for (int i = 0; i < hexes.Length; i++)
        {
            closed[i] = !IsOpen(hexes[i]);
            exit[i] = shore[i] && !IsGuarded(hexes[i]);
        }
        searchReach = Mathf.Max(1, reach);
        searchBreadth = Mathf.Max(1, breadth);
        searchBudget = Mathf.Max(1, budget);
        searched = 0;
        positionKey = 0;
        known.Clear();
        bool caught = Catches(index[Mouse], strikes, 0, Mathf.Max(0, waits), out int first);
        known.Clear();
        if (caught && first >= 0) firstStrike = hexes[first];
        return caught;
    }

    // The fewest strikes (up to most) found sure to shut him in from here, or -1.
    public int StrikesToTrap(int most, int reach = 3, int breadth = int.MaxValue, int budget = int.MaxValue, int waits = 0)
    {
        for (int strikes = 1; strikes <= most; strikes++)
            if (CanTrapWithin(strikes, out _, reach, breadth, budget, waits)) return strikes;
        return -1;
    }

    // The search's own copy of the board, by number: each hex, its six neighbours (-1 off the
    // board), whether it is shore, and whether it is shut (a house or sunk) as the search goes.
    private Hex[] hexes;
    private Dictionary<Hex, int> index;
    private int[] neighbours;
    private bool[] shore;
    // Where he can escape from in this search: shore that is not guarded.
    private bool[] exit;
    private bool[] closed;
    private int[] queue;
    private int[] trial;
    private readonly List<int[]> distances = new List<int[]>();
    // Positions already settled, by the sunk hexes, him and the strikes left.
    private readonly Dictionary<ulong, bool> known = new Dictionary<ulong, bool>();
    private ulong[] keys;
    private ulong positionKey;
    private int searchReach, searchBreadth, searchBudget, searched;

    private void BuildIndex()
    {
        if (hexes != null) return;
        hexes = new List<Hex>(cells).ToArray();
        Array.Sort(hexes, Compare);
        int count = hexes.Length;
        index = new Dictionary<Hex, int>(count);
        for (int i = 0; i < count; i++) index[hexes[i]] = i;
        neighbours = new int[count * 6];
        shore = new bool[count];
        exit = new bool[count];
        closed = new bool[count];
        queue = new int[count];
        trial = new int[count];
        keys = new ulong[count];
        var dice = new System.Random(count);
        for (int i = 0; i < count; i++)
        {
            shore[i] = IsShore(hexes[i]);
            keys[i] = ((ulong)(uint)dice.Next() << 32) | (uint)dice.Next();
            for (int d = 0; d < 6; d++)
                neighbours[i * 6 + d] = index.TryGetValue(hexes[i].Neighbour(d), out int next) ? next : -1;
        }
    }

    // Steps from each hex to the nearest open exit over open hexes (-1: no way there).
    private void FillDistances(int[] distance)
    {
        int head = 0, tail = 0;
        for (int i = 0; i < hexes.Length; i++)
        {
            distance[i] = -1;
            if (exit[i] && !closed[i])
            {
                distance[i] = 0;
                queue[tail++] = i;
            }
        }
        while (head < tail)
        {
            int cell = queue[head++];
            for (int d = 0; d < 6; d++)
            {
                int next = neighbours[cell * 6 + d];
                if (next < 0 || closed[next] || distance[next] >= 0) continue;
                distance[next] = distance[cell] + 1;
                queue[tail++] = next;
            }
        }
    }

    // The player's turn: some strike after which every way he can run still loses for him. The
    // next free strikes of the run are made with no move of his in between.
    private bool Catches(int mouse, int strikes, int depth, int free, out int strike)
    {
        strike = -1;
        if (strikes <= 0 || searched >= searchBudget) return false;
        searched++;
        ulong position = positionKey ^ ((ulong)(mouse + 1) * 0x9E3779B97F4A7C15UL) ^ ((ulong)strikes << 58)
            ^ ((ulong)free * 0xC2B2AE3D27D4EB4FUL);
        if (depth > 0 && known.TryGetValue(position, out bool settled)) return settled;
        Hex at = hexes[mouse];
        var tries = new List<(int score, int cell)>();
        for (int i = 0; i < hexes.Length; i++)
        {
            if (closed[i] || i == mouse || Hex.Distance(hexes[i], at) > searchReach) continue;
            closed[i] = true;
            FillDistances(trial);
            closed[i] = false;
            int far = trial[mouse];
            if (far < 0)
            {
                strike = i;
                known[position] = true;
                return true;
            }
            int ways = 0;
            for (int d = 0; d < 6; d++)
            {
                int next = neighbours[mouse * 6 + d];
                if (next >= 0 && next != i && !closed[next] && trial[next] == far - 1) ways++;
            }
            tries.Add((far * 1000 - ways * 50 - Hex.Distance(hexes[i], at), i));
        }
        tries.Sort((a, b) => a.score != b.score ? b.score.CompareTo(a.score) : a.cell.CompareTo(b.cell));
        bool caught = false;
        for (int n = 0; n < tries.Count && n < searchBreadth && !caught; n++)
        {
            int cell = tries[n].cell;
            closed[cell] = true;
            positionKey ^= keys[cell];
            caught = free > 0 ? Catches(mouse, strikes - 1, depth + 1, free - 1, out _) : Runs(mouse, strikes - 1, depth + 1);
            closed[cell] = false;
            positionKey ^= keys[cell];
            if (caught) strike = cell;
        }
        if (caught || searched < searchBudget) known[position] = caught;
        return caught;
    }

    // His turn: caught with no way to the shore, escaped from the shore, else every shortest step
    // he could take must still lose for him.
    private bool Runs(int mouse, int strikesLeft, int depth)
    {
        while (distances.Count <= depth) distances.Add(new int[hexes.Length]);
        int[] distance = distances[depth];
        FillDistances(distance);
        int here = distance[mouse];
        if (here < 0) return true;
        if (strikesLeft <= 0 || exit[mouse]) return false;
        for (int d = 0; d < 6; d++)
        {
            int next = neighbours[mouse * 6 + d];
            if (next < 0 || closed[next] || distance[next] != here - 1) continue;
            if (!Catches(next, strikesLeft, depth, 0, out _)) return false;
        }
        return true;
    }

    // Steps from each hex of the board to the edge of the board, ignoring walls and sunk hexes:
    // how deep inland a hex is.
    public Dictionary<Hex, int> Depths()
    {
        var depth = new Dictionary<Hex, int>();
        var queue = new Queue<Hex>();
        foreach (Hex cell in cells)
        {
            if (IsShore(cell))
            {
                depth[cell] = 0;
                queue.Enqueue(cell);
            }
        }
        while (queue.Count > 0)
        {
            Hex cell = queue.Dequeue();
            for (int d = 0; d < 6; d++)
            {
                Hex next = cell.Neighbour(d);
                if (cells.Contains(next) && !depth.ContainsKey(next))
                {
                    depth[next] = depth[cell] + 1;
                    queue.Enqueue(next);
                }
            }
        }
        return depth;
    }

    // Where the villain may start: open hexes in the heart of the island, as deep inland as any
    // open hex less one, and not shut in by the houses.
    public List<Hex> CentralCells()
    {
        Dictionary<Hex, int> depth = Depths();
        Dictionary<Hex, int> toShore = ShoreDistances();
        int deepest = -1;
        foreach (var pair in depth)
            if (IsOpen(pair.Key) && toShore.ContainsKey(pair.Key)) deepest = Mathf.Max(deepest, pair.Value);
        var central = new List<Hex>();
        foreach (var pair in depth)
            if (IsOpen(pair.Key) && toShore.ContainsKey(pair.Key) && pair.Value >= deepest - 1) central.Add(pair.Key);
        // Hash sets don't keep an order; sort so a seed always gives the same start.
        central.Sort((a, b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R));
        return central;
    }
}
