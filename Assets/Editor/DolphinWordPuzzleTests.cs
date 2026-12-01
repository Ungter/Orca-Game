using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DolphinWordPuzzleTests
{
    private GameObject root;
    private DolphinWordPuzzle puzzle;
    private InventorySystem inventory;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Dolphin puzzle test");
        inventory = root.AddComponent<InventorySystem>();
        typeof(InventorySystem).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(inventory, null);
        puzzle = root.AddComponent<DolphinWordPuzzle>();
    }

    [TearDown]
    public void TearDown()
    {
        // Edit-mode destruction does not call the component's play-mode OnDisable.
        puzzle.Close();
        Object.DestroyImmediate(root);
        Assert.IsFalse(DolphinWordPuzzle.IsOpen);
    }

    // Bank (clue words in order): LOSS AIR THING ADEGUI. Answer: A SAILORS NIGHT GUIDE.
    private const string Bank = "LOSSAIRTHINGADEGUI";
    private const string Answer = "ASAILORSNIGHTGUIDE";
    private const string Empty = "__________________";

    [Test]
    public void PuzzleLocksControlsUntilClosedAndKeepsProgress()
    {
        RevealAll();
        Assert.IsFalse(DolphinWordPuzzle.IsOpen);
        puzzle.Begin();
        Assert.IsTrue(Interactables.Busy);
        Move(false, 4, true, 0); // A
        Assert.AreEqual('A', puzzle.ArrangedLetters[0]);
        Assert.IsFalse(puzzle.IsSolved);
        puzzle.Close();
        Assert.IsFalse(Interactables.Busy);
        puzzle.Begin();
        Assert.AreEqual('A', puzzle.ArrangedLetters[0]);
    }

    [Test]
    public void OnlyTheExactSentenceWins()
    {
        RevealAll();
        puzzle.Begin();
        Assert.AreEqual(Bank, puzzle.BankLetters);
        // Put each letter in a slot. Duplicates are tracked by position, not by type.
        bool[] used = new bool[Bank.Length];
        for (int slot = 0; slot < Answer.Length; slot++)
        {
            int index = -1;
            for (int i = 0; i < Bank.Length; i++)
            {
                if (!used[i] && Bank[i] == Answer[slot]) { index = i; break; }
            }
            Assert.GreaterOrEqual(index, 0);
            used[index] = true;
            Move(false, index, true, slot);
            Assert.AreEqual(slot == Answer.Length - 1, puzzle.IsSolved);
        }
        Assert.AreEqual(Answer, puzzle.ArrangedLetters);
        Assert.IsFalse(puzzle.BeginDrag(true, 0));
        Assert.IsFalse(puzzle.DropTile(true, 1));
        Assert.AreEqual(Answer, puzzle.ArrangedLetters, "Solved puzzles stay solved.");
    }

    [Test]
    public void ACorrectLetterLocksInItsSlot()
    {
        RevealAll();
        puzzle.Begin();
        Move(false, 4, true, 0); // A, right
        Assert.IsTrue(puzzle.IsLocked(0));
        Assert.AreEqual(1, puzzle.LockedCount);
        Assert.IsFalse(puzzle.BeginDrag(true, 0), "A locked letter can't be picked up again.");
        Assert.IsTrue(puzzle.BeginDrag(false, 12)); // the other A
        Assert.IsFalse(puzzle.DropTile(true, 0), "Nothing can be swapped onto it.");
        Assert.AreEqual('A', puzzle.ArrangedLetters[0]);
        Assert.AreEqual('A', puzzle.BankLetters[12]);

        Move(false, 0, true, 1); // L, wrong
        Assert.IsFalse(puzzle.IsLocked(1));
        Move(false, 2, true, 2); // S, wrong here
        Move(true, 2, true, 1); // swapped: S lands on its slot, L moves on
        Assert.AreEqual('S', puzzle.ArrangedLetters[1]);
        Assert.IsTrue(puzzle.IsLocked(1));
        Assert.AreEqual('L', puzzle.ArrangedLetters[2]);
        Assert.IsFalse(puzzle.IsLocked(2));
        Assert.AreEqual(2, puzzle.LockedCount);
    }

    [Test]
    public void DraggingAPlacedLetterBackToTheBankReturnsIt()
    {
        RevealAll();
        puzzle.Begin();
        Move(false, 0, true, 0);
        Move(true, 0, false, 0);
        Assert.AreEqual(Empty, puzzle.ArrangedLetters);
        Assert.IsFalse(puzzle.IsSolved);
    }

    [Test]
    public void UndiscoveredWordsNeverSupplyLetters()
    {
        puzzle.Begin();
        Assert.AreEqual(0, puzzle.AvailableLetterCount);
        Assert.AreEqual(Empty, puzzle.BankLetters);
        Assert.IsFalse(puzzle.BeginDrag(false, 4));
        Assert.IsFalse(puzzle.IsSolved);
    }

    [Test]
    public void OnlyRevealedWordLettersUnlockAndLaterWordsDoNotRefillUsedTiles()
    {
        inventory.RevealClueWords("Air");
        puzzle.Begin();
        Assert.AreEqual(3, puzzle.AvailableLetterCount);
        Assert.AreEqual("____AIR___________", puzzle.BankLetters);
        Assert.IsFalse(puzzle.BeginDrag(false, 0));
        Move(false, 4, true, 0);
        puzzle.Close();
        inventory.RevealClueWords("Loss, AIR, loss");
        puzzle.Begin();
        Assert.AreEqual(7, puzzle.AvailableLetterCount);
        Assert.AreEqual("LOSS_IR___________", puzzle.BankLetters);
        Assert.AreEqual('A', puzzle.ArrangedLetters[0]);
    }

    [Test]
    public void PointerMovesTheFloatingTileButCommitsOnlyOnRelease()
    {
        RevealAll();
        puzzle.Begin();
        Vector2 source = TileCentre(false, 4);
        Vector2 destination = TileCentre(true, 0);
        puzzle.HandlePointer(source, true, false);
        Assert.IsTrue(puzzle.IsDragging);
        puzzle.HandlePointer(destination, false, false);
        Assert.AreEqual(Empty, puzzle.ArrangedLetters);
        Assert.AreEqual('A', puzzle.BankLetters[4]);
        puzzle.HandlePointer(destination, false, true);
        Assert.IsFalse(puzzle.IsDragging);
        Assert.AreEqual('A', puzzle.ArrangedLetters[0]);
        Assert.AreEqual('_', puzzle.BankLetters[4]);
    }

    [Test]
    public void TilesDoNotOverlapAndFitThePanel()
    {
        for (int i = 0; i < Answer.Length; i++)
        foreach (bool slot in new[] { true, false })
        {
            Rect rect = TileRect(slot, i);
            Assert.GreaterOrEqual(rect.xMin, 4f);
            Assert.LessOrEqual(rect.xMax, 344f);
            if (i > 0) Assert.Greater(rect.xMin, TileRect(slot, i - 1).xMax);
        }
    }

    [Test]
    public void DroppingOutsideOrClosingDuringADragDoesNotLoseOrDuplicateLetters()
    {
        RevealAll();
        puzzle.Begin();
        string before = puzzle.BankLetters;
        puzzle.HandlePointer(TileCentre(false, 4), true, false);
        puzzle.HandlePointer(new Vector2(-50f, -50f), false, true);
        Assert.AreEqual(before, puzzle.BankLetters);
        Assert.IsFalse(puzzle.IsDragging);
        Assert.IsTrue(puzzle.BeginDrag(false, 4));
        puzzle.Close();
        puzzle.Begin();
        Assert.IsFalse(puzzle.IsDragging);
        Assert.AreEqual(before, puzzle.BankLetters);
        Assert.AreEqual(Empty, puzzle.ArrangedLetters);
    }

    [Test]
    public void DroppingOntoAnOccupiedTileSwapsTheLetters()
    {
        RevealAll();
        puzzle.Begin();
        Move(false, 0, true, 0);
        Move(false, 1, true, 1);
        Move(true, 0, true, 1);
        Assert.AreEqual("OL________________", puzzle.ArrangedLetters);
        Assert.AreEqual("__SSAIRTHINGADEGUI", puzzle.BankLetters);
    }

    [Test]
    public void LockedBankCellsAndInvalidIndicesRejectDropsWithoutChangingLetters()
    {
        inventory.RevealClueWords("Air");
        puzzle.Begin();
        Move(false, 5, true, 0); // I, wrong, so it stays movable
        Assert.IsTrue(puzzle.BeginDrag(true, 0));
        Assert.IsFalse(puzzle.DropTile(false, 0));
        Assert.AreEqual('I', puzzle.ArrangedLetters[0]);
        Assert.IsFalse(puzzle.IsDragging);
        Assert.IsFalse(puzzle.BeginDrag(false, -1));
        Assert.IsFalse(puzzle.BeginDrag(false, Answer.Length));
        Assert.IsTrue(puzzle.BeginDrag(true, 0));
        Assert.IsFalse(puzzle.DropTile(true, Answer.Length));
        Assert.AreEqual('I', puzzle.ArrangedLetters[0]);
    }

    [Test]
    public void UsingEveryLetterInTheWrongOrderDoesNotWin()
    {
        RevealAll();
        puzzle.Begin();
        for (int i = 0; i < Answer.Length; i++) Move(false, i, true, i);
        Assert.AreEqual(Bank, puzzle.ArrangedLetters);
        Assert.IsFalse(puzzle.IsSolved);
        Assert.AreEqual(2, puzzle.LockedCount, "R and I happen to land on their own slots.");
    }

    [Test]
    public void RevealedCluesAreCaseInsensitiveAndDeduplicated()
    {
        inventory.RevealClueWords(" Loss, loss, AIR, thing, , 123, two words ");
        inventory.RevealClueWords(null);
        Assert.AreEqual(3, inventory.RevealedWords.Count);
        Assert.IsTrue(inventory.HasRevealedWord(" loss "));
        Assert.IsFalse(inventory.HasRevealedWord("Unknown"));
        Assert.IsFalse(inventory.HasRevealedWord(null));
    }

    private void RevealAll() => inventory.RevealClueWords("Loss, Air, Thing, Adegui");

    private static Rect TileRect(bool isSlot, int index) =>
        (Rect)typeof(DolphinWordPuzzle).GetMethod("TileRect", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { index, isSlot });

    private void Move(bool sourceSlot, int source, bool targetSlot, int target)
    {
        Assert.IsTrue(puzzle.BeginDrag(sourceSlot, source));
        Assert.IsTrue(puzzle.DropTile(targetSlot, target));
    }

    private static Vector2 TileCentre(bool isSlot, int index) =>
        ((Rect)typeof(DolphinWordPuzzle).GetMethod("TileRect", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { index, isSlot })).center;

    [Test]
    public void TallStatuePromptStaysNearThePlayerAndBase()
    {
        var bounds = new Bounds(new Vector3(40f, 6.8f, 25f), new Vector3(6f, 13.7f, 9f));
        Vector3 player = new Vector3(36f, 1f, 25f);
        Vector3 anchor = DolphinWordPuzzle.GroundPromptAnchor(bounds, player);
        Assert.AreEqual(bounds.min.x, anchor.x, 0.001f);
        Assert.AreEqual(25f, anchor.z, 0.001f);
        Assert.AreEqual(bounds.min.y + 2.5f, anchor.y, 0.001f);
        Assert.Less(anchor.y, bounds.max.y - 8f);
    }

    [Test]
    public void SampleSceneHasPuzzleOnDolphinStatue()
    {
        string previousPath = SceneManager.GetActiveScene().path;
        try
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            DolphinWordPuzzle statue = Object.FindAnyObjectByType<DolphinWordPuzzle>();
            Assert.IsNotNull(statue);
            Assert.AreEqual("DolphinStatue", statue.name);
            Assert.AreEqual(scene, statue.gameObject.scene);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousPath))
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
