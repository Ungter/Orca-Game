using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class InventoryHUDTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject player;
    private InventorySystem inventory;
    private PlayerLantern lantern;
    private InventoryHUD hud;

    [SetUp]
    public void SetUp()
    {
        player = new GameObject("Inventory HUD test player");
        inventory = player.AddComponent<InventorySystem>();
        Call(inventory, "Awake");
        lantern = player.AddComponent<PlayerLantern>();
        Call(lantern, "Awake");
        Call(lantern, "OnEnable");
        player.AddComponent<InventoryInspection>();
        hud = player.AddComponent<InventoryHUD>();
        Call(hud, "Awake");
        Call(hud, "OnEnable");
    }

    [TearDown]
    public void TearDown()
    {
        Call(hud, "OnDisable");
        Call(lantern, "OnDisable");
        Call(lantern, "OnDestroy");
        Object.DestroyImmediate(player);
    }

    [Test]
    public void TheBackpackPictureIsTrimmedOntoItsPixelGrid()
    {
        Texture2D texture = InventoryPixelArt.BackpackTexture;
        Assert.IsNotNull(texture, "Resources/Inventory/Backpack.png");
        Assert.AreEqual(FilterMode.Point, texture.filterMode);
        RectInt source = InventoryPixelArt.BackpackSource;
        Assert.AreEqual(0, source.x % InventoryPixelArt.BackpackTexel);
        Assert.AreEqual(0, source.y % InventoryPixelArt.BackpackTexel);
        Assert.AreEqual(0, source.width % InventoryPixelArt.BackpackTexel);
        Assert.AreEqual(0, source.height % InventoryPixelArt.BackpackTexel);
        Assert.Less(source.width, texture.width, "The empty margin is trimmed away.");
        Assert.AreEqual(new Vector2Int(source.width, source.height) / InventoryPixelArt.BackpackTexel, InventoryPixelArt.BackpackSize);
    }

    [Test]
    public void TheBackpackSitsInTheCornerAndTheSlotsComeOutBesideIt()
    {
        Assert.IsFalse(hud.IsExpanded, "Folded into the backpack until opened.");
        var bag = (Rect)typeof(InventoryHUD).GetMethod("BackpackRect", PrivateInstance).Invoke(hud, null);
        var panel = (Rect)typeof(InventoryHUD).GetMethod("PanelRect", PrivateInstance).Invoke(hud, null);
        Assert.LessOrEqual(bag.xMax, panel.xMin, "The slots open to the right of the backpack.");
        Assert.AreEqual(bag.yMax, panel.yMax, 0.01f, "Sharing its bottom edge.");
        Assert.IsTrue(hud.BackpackAt(bag.center));
        Assert.IsFalse(hud.BackpackAt(panel.center));

        hud.Toggle();
        Assert.IsTrue(hud.IsExpanded);
        hud.Toggle();
        Assert.IsFalse(hud.IsExpanded);

        inventory.TryAdd("Clue");
        Assert.IsTrue(hud.IsExpanded, "A pickup opens it to show the new item.");
    }

    [Test]
    public void AnItemInUseKeepsTheInventoryOpenUntilItIsPutAway()
    {
        inventory.TryAdd("Clue");
        inventory.TryAdd(PlayerLantern.ItemName);
        hud.Collapse();
        Assert.IsFalse(InventorySystem.IsInUse(PlayerLantern.ItemName));
        Assert.IsFalse(inventory.AnyInUse());

        Assert.IsTrue(lantern.Toggle());
        Assert.IsTrue(InventorySystem.IsInUse(PlayerLantern.ItemName));
        Assert.IsFalse(InventorySystem.IsInUse("Clue"));
        Assert.IsTrue(hud.IsExpanded);
        hud.Collapse();
        hud.Toggle();
        Assert.IsTrue(hud.IsExpanded, "It cannot be folded away while the lantern is held.");
        ExpireTimer();
        Call(hud, "Update");
        Assert.IsTrue(hud.IsExpanded, "Nor does it fold up by itself.");

        Assert.IsTrue(lantern.Toggle());
        Assert.IsFalse(inventory.AnyInUse());
        Call(hud, "Update");
        Assert.IsTrue(hud.IsExpanded, "It lingers a moment after the lantern is put away...");
        ExpireTimer();
        Call(hud, "Update");
        Assert.IsFalse(hud.IsExpanded, "...then folds back into the backpack.");
    }

    // Only as many slots show as there are items (at least one): the row grows with each pickup and
    // shrinks as items are handed in. No INVENTORY x/5 banner sits over it.
    [Test]
    public void TheRowShowsOneSlotPerItemAndGrowsWithEachPickup()
    {
        Assert.AreEqual(1, hud.VisibleSlots, "An empty bag still shows its first slot.");
        inventory.TryAdd(PlayerLantern.ItemName);
        Assert.AreEqual(1, hud.VisibleSlots, "The lantern alone: one slot.");
        float oneWide = PanelRect().width;
        inventory.TryAdd("Clue");
        Assert.AreEqual(2, hud.VisibleSlots);
        Rect panel = PanelRect();
        Assert.Greater(panel.width, oneWide, "The row grows.");
        Assert.AreEqual(1, hud.SlotAt(new Vector2(panel.xMax - 2f, panel.y + 2f)), "The new slot is at the end of the row.");
        for (int i = 0; i < 5; i++) inventory.TryAdd("Filler " + i);
        Assert.AreEqual(inventory.SlotCount(), hud.VisibleSlots, "Never more slots than the bag holds.");
        Assert.IsTrue(inventory.TryRemove("Clue"));
        Assert.AreEqual(inventory.SlotCount() - 1, hud.VisibleSlots, "It shrinks as items go.");
        Assert.IsNull(typeof(InventoryHUD).GetMethod("DrawHeader", PrivateInstance), "No INVENTORY x/5 banner.");
    }

    private Rect PanelRect() => (Rect)typeof(InventoryHUD).GetMethod("PanelRect", PrivateInstance).Invoke(hud, null);

    [Test]
    public void TheWandFlipBookLoopsThroughItsFrames()
    {
        Assert.AreEqual(0, WandMagic.FrameAt(0f, 4f, 2));
        Assert.AreEqual(0, WandMagic.FrameAt(0.24f, 4f, 2));
        Assert.AreEqual(1, WandMagic.FrameAt(0.26f, 4f, 2));
        Assert.AreEqual(0, WandMagic.FrameAt(0.5f, 4f, 2));
        Assert.AreEqual(-1, WandMagic.FrameAt(1f, 4f, 0));
    }

    private void ExpireTimer()
    {
        typeof(InventoryHUD).GetField("collapseAt", PrivateInstance).SetValue(hud, float.NegativeInfinity);
    }

    private static void Call(object target, string method)
    {
        target.GetType().GetMethod(method, PrivateInstance)?.Invoke(target, null);
    }
}
