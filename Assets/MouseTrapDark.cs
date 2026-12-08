using System.Collections.Generic;
using UnityEngine;

// The rules of the final game's third stage (LighthouseMouseTrap): shut in on the sea, Ollie
// raises the shard of his broken orb, blinks out of his cage and hides in the fog, the orb's mana,
// over the sea ("the orb" and "his orb" below: its shard). The
// lighthouse is a sailor's night guide (the statue's riddle): its own beam turns through the fog and
// lifts it wherever it falls. The stage has two parts:
//
// - The hunt: he lurks unseen in the fog. Each turn he slinks one hex away from the light (to the
//   dark neighbour furthest from any lit hex, never nearer than LurkDepth steps to an exit), and his
//   orb's glow seeps through the fog at one hex within GlimmerReach of him (a glimmer). The player
//   fires flares (anywhere, lighting the hex and its neighbours for good, raising no wall) and the
//   beam turns a notch after each of his turns. He is found the moment light falls on his hex.
// - The chase: found, he makes a beeline for the nearest exit (one hex a turn, by the shortest way,
//   holding his course), but he fears the beam and never steps into it while he has another way
//   out. His orb now blazes, lighting OrbLight hexes round him. Walls of light go only where the
//   light falls; corner him so every way out runs through the beam, or shut him in, and he is caught.
//
// - The beam: a wedge BeamWidth degrees wide from the lantern, out over the whole board. It turns
//   one notch (its own width) clockwise, as seen from above, after each of his turns, so it comes
//   round every BeamNotches turns and its next place can always be read.
public static class MouseTrapDark
{
    // Where the orb takes him, the beam won't reach for this many of his turns.
    public const int HideTurns = 4;
    // How far a flare or wall lights; how far his orb lights once he is found; the beam's width
    // (degrees) and so its notches round the lantern.
    public const int BeaconLight = 1;
    public const int OrbLight = 2;
    public const float BeamWidth = 20f;
    public const int BeamNotches = 18;
    // While hiding he keeps at least this many steps from the exits; his orb glimmers this far from him.
    public const int LurkDepth = 6;
    public const int GlimmerReach = 3;
    // Where the orb takes him: this many hexes (or between) from his cage, and at least this far from
    // the light.
    public const int HideNear = 4;
    public const int HideFar = 8;
    public const int HideFromLight = 3;

    // A point's bearing from another on the ground (degrees, 0 towards +x, counterclockwise towards +z).
    public static float Bearing(Vector2 from, Vector2 to) => Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;

    // The bearing the beam points along at a notch.
    public static float NotchBearing(int notch) => Mathf.Repeat(notch, BeamNotches) * BeamWidth;

    // The notch after this one: a notch clockwise.
    public static int NextNotch(int notch) => ((notch - 1) % BeamNotches + BeamNotches) % BeamNotches;

    // The notch whose wedge a point lies in.
    public static int NotchOf(Vector2 lantern, Vector2 point) =>
        ((Mathf.RoundToInt(Mathf.Repeat(Bearing(lantern, point), 360f) / BeamWidth) % BeamNotches) + BeamNotches) % BeamNotches;

    // The board's hexes in the beam at a notch: their middles within half its width of its bearing.
    public static HashSet<Hex> Beam(MouseTrapBoard board, HexGrid grid, Vector2 lantern, int notch)
    {
        var beam = new HashSet<Hex>();
        if (board == null) return beam;
        float bearing = NotchBearing(notch);
        foreach (Hex hex in board.Cells)
        {
            Vector2 point = grid.Centre(hex);
            if ((point - lantern).sqrMagnitude > 1f && Mathf.Abs(Mathf.DeltaAngle(Bearing(lantern, point), bearing)) <= BeamWidth * 0.5f)
                beam.Add(hex);
        }
        return beam;
    }

    // The lit hexes: the beam's, each flare or wall with its neighbours, and (found) the hexes within
    // OrbLight of him.
    public static HashSet<Hex> Lit(MouseTrapBoard board, IEnumerable<Hex> beam, IEnumerable<Hex> lights, Hex? orb = null)
    {
        var lit = new HashSet<Hex>();
        if (board == null) return lit;
        if (beam != null)
            foreach (Hex hex in beam) lit.Add(hex);
        if (lights != null)
            foreach (Hex light in lights) Light(board, light, BeaconLight, lit);
        if (orb.HasValue) Light(board, orb.Value, OrbLight, lit);
        return lit;
    }

    private static void Light(MouseTrapBoard board, Hex centre, int reach, HashSet<Hex> lit)
    {
        if (!board.Contains(centre)) return;
        foreach (Hex hex in board.Cells)
            if (Hex.Distance(hex, centre) <= reach) lit.Add(hex);
    }

    // A wall of light can go there (in the chase): lit, open, not his.
    public static bool CanPlace(MouseTrapBoard board, ICollection<Hex> lit, Hex hex) =>
        board != null && lit != null && lit.Contains(hex) && board.CanStrike(hex);

    // The hex direction (0 to 5) nearest the way from one hex to another (-1 for the same hex).
    public static int CourseFrom(Hex from, Hex to)
    {
        if (from == to) return -1;
        float x = (to.Q - from.Q) + (to.R - from.R) * 0.5f, y = (to.R - from.R) * 0.8660254f;
        int best = 0;
        float bestDot = float.MinValue;
        for (int d = 0; d < 6; d++)
        {
            Hex step = Hex.Directions[d];
            float dot = (step.Q + step.R * 0.5f) * x + step.R * 0.8660254f * y;
            if (dot <= bestDot) continue;
            bestDot = dot;
            best = d;
        }
        return best;
    }

    // Steps from each board hex to the nearest lit one, through any hex (999 with no light at all).
    public static Dictionary<Hex, int> LightDistances(MouseTrapBoard board, ICollection<Hex> lit)
    {
        var distance = new Dictionary<Hex, int>();
        var queue = new Queue<Hex>();
        if (lit != null)
            foreach (Hex hex in lit)
                if (board.Contains(hex))
                {
                    distance[hex] = 0;
                    queue.Enqueue(hex);
                }
        while (queue.Count > 0)
        {
            Hex hex = queue.Dequeue();
            for (int d = 0; d < 6; d++)
            {
                Hex next = hex.Neighbour(d);
                if (!board.Contains(next) || distance.ContainsKey(next)) continue;
                distance[next] = distance[hex] + 1;
                queue.Enqueue(next);
            }
        }
        foreach (Hex hex in board.Cells)
            if (!distance.ContainsKey(hex)) distance[hex] = 999;
        return distance;
    }

    // Where the orb takes him from his cage: one of the open hexes HideNear to HideFar from it, at
    // least LurkDepth steps from the exits and HideFromLight from the light, and out of the hexes the
    // beam will sweep soon (soon, if given), by the dice (the nearest open hex at that depth if none
    // is). from itself when nowhere is that deep.
    public static Hex Hide(MouseTrapBoard board, Hex from, ICollection<Hex> lit, System.Random dice, ICollection<Hex> soon = null)
    {
        Dictionary<Hex, int> toExit = board.ShoreDistances();
        Dictionary<Hex, int> fromLight = LightDistances(board, lit);
        var fits = new List<Hex>();
        var deep = new List<Hex>();
        foreach (KeyValuePair<Hex, int> pair in toExit)
        {
            Hex hex = pair.Key;
            if (hex == from || !board.IsOpen(hex) || pair.Value < LurkDepth || (lit != null && lit.Contains(hex))) continue;
            deep.Add(hex);
            int away = Hex.Distance(hex, from);
            if (away >= HideNear && away <= HideFar && fromLight[hex] >= HideFromLight && (soon == null || !soon.Contains(hex))) fits.Add(hex);
        }
        Sort(fits);
        if (fits.Count > 0) return fits[dice.Next(fits.Count)];
        if (deep.Count == 0) return from;
        Sort(deep);
        Hex best = deep[0];
        foreach (Hex hex in deep)
            if (Hex.Distance(hex, from) < Hex.Distance(best, from)) best = hex;
        return best;
    }

    // His step while hiding: of his own hex and the open, unlit neighbours at least LurkDepth steps
    // from the exits, the one furthest from the light; a neighbour before staying put on a tie, and
    // among neighbours the one turning him least from his course, then the first in the board's order.
    // He watches the lighthouse too: the hexes its beam turns onto next (coming) count as light.
    public static Hex Lurk(MouseTrapBoard board, ICollection<Hex> lit, ICollection<Hex> coming = null)
    {
        if (coming != null && coming.Count > 0)
        {
            var dread = new HashSet<Hex>(coming);
            if (lit != null) dread.UnionWith(lit);
            dread.Remove(board.Mouse);
            lit = dread;
        }
        Hex mouse = board.Mouse;
        Dictionary<Hex, int> toExit = board.ShoreDistances();
        Dictionary<Hex, int> fromLight = LightDistances(board, lit);
        Hex best = mouse;
        int bestLight = fromLight.TryGetValue(mouse, out int here) ? here : 0;
        int bestTurn = int.MaxValue;
        bool moving = false;
        for (int d = 0; d < 6; d++)
        {
            Hex next = mouse.Neighbour(d);
            if (!board.IsOpen(next) || (lit != null && lit.Contains(next))) continue;
            if (!toExit.TryGetValue(next, out int depth) || depth < LurkDepth) continue;
            int away = fromLight[next];
            int turn = Turning(d, board.Course);
            bool better = away > bestLight || away == bestLight && (!moving || turn < bestTurn || turn == bestTurn && First(next, best));
            if (!better) continue;
            best = next;
            bestLight = away;
            bestTurn = turn;
            moving = true;
        }
        return best;
    }

    // Where his orb glimmers through the fog: an open hex of the board (water, as he is on) within
    // GlimmerReach of him, by the dice.
    public static Hex Glimmer(MouseTrapBoard board, Hex mouse, System.Random dice)
    {
        var near = new List<Hex>();
        foreach (Hex hex in board.Cells)
            if (Hex.Distance(hex, mouse) <= GlimmerReach && (board.IsOpen(hex) || hex == mouse)) near.Add(hex);
        if (near.Count == 0) return mouse;
        Sort(near);
        return near[dice.Next(near.Count)];
    }

    private static int Turning(int direction, int course)
    {
        if (course < 0) return 0;
        int turn = Mathf.Abs(direction - course) % 6;
        return Mathf.Min(turn, 6 - turn);
    }

    private static bool First(Hex a, Hex b) => a.Q != b.Q ? a.Q < b.Q : a.R < b.R;

    private static void Sort(List<Hex> hexes) => hexes.Sort((a, b) => a.Q != b.Q ? a.Q.CompareTo(b.Q) : a.R.CompareTo(b.R));
}
