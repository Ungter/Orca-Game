using UnityEngine;

// The counting die's three faces (1 to 3 pips), from Resources/Dice (dice1, dice2, dice3): the
// game of twenty-one's die and the antelope's die in the final game. The textures are shared
// assets, so callers must never destroy them.
public static class TwentyOneDieArt
{
    public const string Folder = "Dice/dice";
    private static readonly Texture2D[] faces = new Texture2D[3];

    public static Texture2D Face(int face)
    {
        if (face < 1 || face > 3) throw new System.ArgumentOutOfRangeException(nameof(face));
        if (faces[face - 1] == null) faces[face - 1] = Resources.Load<Texture2D>(Folder + face);
        return faces[face - 1];
    }
}
