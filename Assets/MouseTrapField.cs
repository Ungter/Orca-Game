using System.Collections.Generic;
using UnityEngine;

// The ground a stage of the lighthouse's final game lies on, whichever it is: the island cut into
// hexes (MouseTrapIsland, stage one) or the sea round it (MouseTrapSea, stage two). The game, its
// walls of light and the spirits' marks only need to know where the hexes are, which of them can
// never be crossed, where a hex's top is and how high light lands at a point.
public interface IHexField
{
    HexGrid Grid { get; }
    // Every hex of the board, and those that can never be crossed (the houses; the land).
    IReadOnlyCollection<Hex> Cells { get; }
    IReadOnlyCollection<Hex> Walls { get; }
    // A box round the whole board, for framing the eagle's view.
    Bounds BoardBounds { get; }
    float SeaLevel { get; }
    // Where the villain stands on a hex, now.
    Vector3 Surface(Hex hex);
    // Where the beam aims at a hex (as it stood before any sinking).
    Vector3 Top(Hex hex);
    // The height light lands at at a point, now: what marks are laid on.
    float LitHeight(float x, float z);
}
