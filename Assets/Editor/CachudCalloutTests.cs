using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class CachudCalloutTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private CachudCallout callout;
    private Transform player;
    private Camera view;
    private CameraFollow follow;
    private InventorySystem inventory;
    private InventorySystem previousInventory;
    private Vector3 originalPosition;
    private Quaternion originalRotation;

    // No map here, so there is no door: knocking starts the conversation where he stands.
    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Cachud test");
        var actor = new GameObject("Actor");
        actor.transform.SetParent(root.transform);
        callout = actor.AddComponent<CachudCallout>();
        actor.transform.position = Vector3.up * 1000f;
        player = new GameObject("Test player").transform;
        player.SetParent(root.transform);
        player.position = callout.transform.position + Vector3.forward * 2f;
        previousInventory = InventorySystem.instance;
        inventory = player.gameObject.AddComponent<InventorySystem>();
        Call(inventory, "Awake");
        var cameraObject = new GameObject("Test camera");
        cameraObject.transform.SetParent(root.transform);
        view = cameraObject.AddComponent<Camera>();
        follow = cameraObject.AddComponent<CameraFollow>();
        Set(follow, "target", player);
        Call(follow, "Awake");
        Call(follow, "LateUpdate");
        originalPosition = view.transform.position;
        originalRotation = view.transform.rotation;
        Set(callout, "player", player);
        Set(callout, "view", view);
    }

    [TearDown]
    public void TearDown()
    {
        callout.Cancel();
        StoryDirector.SetFollowing(false);
        Object.DestroyImmediate(root);
        InventorySystem.instance = previousInventory;
    }

    [Test]
    public void KnockingNeedsThePlayerCloseByAndOnTheSameLevel()
    {
        player.position = callout.transform.position + Vector3.forward * 3.1f;
        Assert.IsFalse(callout.TryKnock());
        player.position = callout.transform.position + Vector3.up * 4f;
        Assert.IsFalse(callout.TryKnock());
        player.position = callout.transform.position + Vector3.forward * 2.9f;
        Assert.IsTrue(callout.TryKnock());
    }

    [Test]
    public void DuringThePotionHuntHeOnlySaysTheyAreBusy()
    {
        var hunt = new GameObject("Hunt test");
        try
        {
            ClueMinigame clue = hunt.AddComponent<ClueMinigame>();
            typeof(ClueMinigame).GetProperty("Current").SetValue(null, clue);
            typeof(ClueMinigame).GetProperty("State").SetValue(clue, ClueMinigame.HuntState.Playing);
            Assert.IsFalse(callout.TryKnock(), "No knocking while the hunt is on.");
            Assert.IsFalse(callout.TryTalk());
            Assert.IsFalse(CachudCallout.IsOpen);
            Assert.IsFalse(callout.HasComeOut, "He stays in.");
            Assert.AreEqual(CachudCallout.BusyLine, BusyNotice.Showing);
            Assert.AreEqual(originalPosition, view.transform.position, "The camera doesn't move.");

            typeof(ClueMinigame).GetProperty("State").SetValue(clue, ClueMinigame.HuntState.Idle);
            Assert.IsTrue(callout.TryKnock(), "Once the hunt is off he answers.");
        }
        finally
        {
            typeof(ClueMinigame).GetProperty("Current").SetValue(null, null);
            Object.DestroyImmediate(hunt);
            BusyNotice.Clear();
        }
    }

    [Test]
    public void AnotherConversationDefersTheMeeting()
    {
        var talk = root.AddComponent<TalkInteractable>();
        try
        {
            talk.Begin();
            Assert.IsFalse(callout.TryKnock());
        }
        finally { talk.Cancel(); }
        Assert.IsTrue(callout.TryKnock());
    }

    [Test]
    public void MovementAndInteractionsStayLockedUntilCameraHasReturned()
    {
        Assert.IsTrue(callout.TryKnock());
        Assert.IsTrue(Interactables.Busy);
        Assert.IsTrue(Interactables.BlocksMovement);
        Assert.IsFalse(follow.enabled);
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        Assert.AreEqual(CachudCallout.Phase.Typing, callout.CurrentPhase);
        Assert.AreEqual(1f, callout.BarsAmount);
        Assert.IsTrue(Interactables.BlocksMovement);
        ReadThrough();
        Assert.AreEqual(CachudCallout.Phase.Returning, callout.CurrentPhase);
        Assert.IsTrue(follow.enabled);
        Assert.IsTrue(Interactables.BlocksMovement);
        callout.Tick(CachudCallout.ReturnDuration * 0.5f);
        Assert.IsTrue(Interactables.BlocksMovement);
        Assert.AreEqual(0.5f, callout.BarsAmount, 0.001f);
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.AreEqual(CachudCallout.Phase.Complete, callout.CurrentPhase);
        Assert.IsFalse(CachudCallout.IsOpen);
        Assert.IsFalse(Interactables.Busy);
        Assert.IsFalse(Interactables.BlocksMovement);
        Assert.IsTrue(callout.HasComeOut);
        Assert.IsFalse(callout.TryKnock(), "He only comes out once.");
    }

    [Test]
    public void PanStartsContinuouslyAndFramesTheCharacter()
    {
        Assert.IsTrue(callout.TryKnock());
        Call(callout, "LateUpdate");
        Assert.Less(Vector3.Distance(originalPosition, view.transform.position), 0.001f);
        Assert.Less(Quaternion.Angle(originalRotation, view.transform.rotation), 0.001f);
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        Vector3 head = view.WorldToViewportPoint(callout.transform.position + Vector3.up * 2f);
        Vector3 feet = view.WorldToViewportPoint(callout.transform.position);
        Assert.Greater(head.z, 0f);
        Assert.That(head.x, Is.InRange(0.2f, 0.8f));
        Assert.That(head.y, Is.InRange(0.15f, 0.85f));
        Assert.That(feet.y, Is.InRange(0.15f, 0.85f));
    }

    [Test]
    public void CloseConversationKeepsTheSpeakerInFrontOfThePlayer()
    {
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        Vector3 speaker = view.WorldToViewportPoint(callout.transform.position + Vector3.up * 1.1f);
        Vector3 visitor = view.WorldToViewportPoint(player.position + Vector3.up * 1.1f);
        Assert.Greater(visitor.z, speaker.z + 0.2f, "The nearby player's sprite must not hide the speaker.");
        Assert.That(speaker.x, Is.InRange(0.2f, 0.8f));
        Assert.That(speaker.y, Is.InRange(0.2f, 0.8f));
    }

    [Test]
    public void ABlockedPreferredAngleChoosesAClearShotInsteadOfAnExtremeCloseup()
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(root.transform);
        wall.transform.position = callout.transform.position + new Vector3(3f, 1.5f, -1.25f);
        wall.transform.localScale = new Vector3(1f, 5f, 4f);
        Physics.SyncTransforms();
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        Assert.Greater(Vector3.Distance(view.transform.position, callout.transform.position), 5f);
        Vector3 focus = callout.transform.position + Vector3.up;
        Assert.IsFalse(Physics.SphereCast(focus, 0.2f, (view.transform.position - focus).normalized,
            out _, Vector3.Distance(focus, view.transform.position), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
        Vector3 head = view.WorldToViewportPoint(callout.transform.position + Vector3.up * 2f);
        Vector3 feet = view.WorldToViewportPoint(callout.transform.position);
        Assert.That(head.y, Is.InRange(0.15f, 0.85f));
        Assert.That(feet.y, Is.InRange(0.15f, 0.85f));
    }

    [Test]
    public void ReturnBlendsToTheLiveFollowViewWithoutASnap()
    {
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        Vector3 shot = view.transform.position;
        ReadThrough();
        Call(follow, "LateUpdate");
        Call(callout, "LateUpdate");
        Assert.Less(Vector3.Distance(shot, view.transform.position), 0.001f);
        callout.Tick(CachudCallout.ReturnDuration * 0.999f);
        Call(follow, "LateUpdate");
        Vector3 destination = view.transform.position;
        Call(callout, "LateUpdate");
        Assert.Less(Vector3.Distance(destination, view.transform.position), 0.001f);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void CancellationRestoresTheOriginalCameraAndEnabledState(bool wasEnabled)
    {
        follow.enabled = wasEnabled;
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Call(callout, "LateUpdate");
        callout.Cancel();
        Assert.AreEqual(wasEnabled, follow.enabled);
        Assert.IsFalse(Interactables.BlocksMovement);
        Assert.Less(Vector3.Distance(originalPosition, view.transform.position), 0.001f);
        Assert.Less(Quaternion.Angle(originalRotation, view.transform.rotation), 0.001f);
    }

    [Test]
    public void SceneCharacterUsesRequestedArtworkAndWaitsIndoorsUntilTheDoorIsKnockedOn()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            CachudCallout actor = null;
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
                if (sceneRoot.TryGetComponent(out CachudCallout found)) actor = found;
            Assert.IsNotNull(actor);
            SpriteRenderer sprite = actor.GetComponent<SpriteRenderer>();
            Assert.AreEqual("Assets/Sprites/Antelope_Sprite.png", AssetDatabase.GetAssetPath(sprite.sprite), "Antelope's spirit, not Ollie.");
            Assert.AreEqual("Antelope_Sprite_0", sprite.sprite.name, "The upper of the sheet's two frames.");
            Assert.AreEqual(0f, sprite.sprite.pivot.y, "Standing on his hooves.");
            DialoguePortraitSet.Entry portrait = Resources.Load<DialoguePortraitSet>(DialoguePortraits.SetResource).Find(Speaker.Antelope);
            Assert.AreEqual("Assets/Sprites/Ghost_antelope_head.png", AssetDatabase.GetAssetPath(portrait.ghostHead),
                "In the dialogue box he talks with his ghost head, like the other guardians.");
            Assert.AreSame(portrait.ghostHead, DialoguePortraits.Get(Speaker.Antelope).Texture, "The ghost head wins over his world sprite.");
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Sprites/Antelope_Sprite.png");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsTrue(importer.alphaIsTransparency);
            Call(actor, "Start");
            Assert.IsFalse(sprite.enabled, "He keeps out of sight until the player knocks.");
            foreach (Collider body in actor.GetComponentsInChildren<Collider>(true))
                Assert.IsFalse(body.enabled, "Nor is he in the way while he is indoors.");
            Assert.IsFalse(actor.HasComeOut);
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void TheMeetingSetsTwoTasksAndAsksForTheHiddenDiceThenHeWaitsForThem()
    {
        int games = 0;
        callout.GameRequested += () => games++;
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeMeeting[0].Text, callout.CurrentLine);
        Assert.AreEqual(Speaker.Antelope, callout.Runner.Npc);
        Assert.AreEqual(0, callout.VisibleCharacters);
        int index = 0;
        while (callout.CurrentPhase == CachudCallout.Phase.Typing || callout.CurrentPhase == CachudCallout.Phase.Waiting)
        {
            Assert.AreEqual(StoryScript.AntelopeMeeting[index++].Text, callout.CurrentLine);
            ReadAndAdvance();
        }
        Assert.AreEqual(StoryScript.AntelopeMeeting.Length, index);
        StringAssert.Contains("two tasks", StoryScript.AntelopeMeeting[StoryScript.AntelopeMeeting.Length - 2].Text);
        string request = StoryScript.AntelopeMeeting[StoryScript.AntelopeMeeting.Length - 1].Text;
        StringAssert.Contains("hidden a dice", request, "His first task: the dice he hid.");
        StringAssert.Contains("around this island", request);
        StringAssert.Contains("next task", request);
        Assert.IsTrue(callout.HasRequestedDice);
        Assert.AreEqual(CachudCallout.Phase.Returning, callout.CurrentPhase);
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.IsFalse(callout.IsReadyForGame);
        Assert.AreEqual(0, games);
        Assert.IsFalse(Interactables.Busy);
    }

    [Test]
    public void OrcaSpeaksUpInTheMeeting()
    {
        StoryDirector.SetFollowing(true);
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual("Who are you?", callout.CurrentLine);
        for (int i = 0; i < 3; i++) ReadAndAdvance();
        Assert.AreEqual(Speaker.Orca, callout.Runner.CurrentSpeaker);
        Assert.AreEqual("Antelope.", callout.CurrentLine);
    }

    [Test]
    public void FirstPressFinishesTypingWithoutSkippingALine()
    {
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration, true);
        Assert.AreEqual(CachudCallout.Phase.Typing, callout.CurrentPhase);
        Assert.AreEqual(0, callout.VisibleCharacters);
        callout.Tick(0f, true);
        Assert.AreEqual(CachudCallout.Phase.Waiting, callout.CurrentPhase);
        Assert.AreEqual(0, callout.Runner.Index);
        callout.Tick(0f, true);
        Assert.AreEqual(1, callout.Runner.Index);
    }

    [Test]
    public void LeavingMidMeetingReplaysItAndAfterwardsHeAsksAfterTheHiddenDice()
    {
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        ReadAndAdvance();
        callout.Tick(0f, false, true);
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.IsFalse(callout.HasRequestedDice);
        Assert.IsFalse(callout.TryKnock());
        player.position = callout.transform.position + Vector3.forward * 8f;
        Assert.IsFalse(callout.TryTalk(), "A remote E must not start the conversation.");
        player.position = callout.transform.position + Vector3.forward * 2f;
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeMeeting[0].Text, callout.CurrentLine);
        ReadThrough();
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeWaiting[0].Text, callout.CurrentLine);
        StringAssert.Contains("hidden somewhere around this island", callout.CurrentLine);
    }

    [Test]
    public void ReturningTheDiceConsumesOnlyTheDiceAndRequestsTheFutureGameAfterCameraReturn()
    {
        VisitWithoutDice();
        inventory.TryAdd("Other clue");
        inventory.TryAdd(CachudCallout.DiceItemName, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/dice/diceWorldSprite.png"));
        inventory.TryAdd("Another clue");
        int games = 0;
        callout.GameRequested += () =>
        {
            games++;
            Assert.IsFalse(CachudCallout.IsOpen);
            Assert.IsTrue(follow.enabled);
        };
        player.position = callout.transform.position + Vector3.forward * 2f;
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeDiceReturned[0].Text, callout.CurrentLine);
        StringAssert.StartsWith("Well done. Now the real test begins", callout.CurrentLine);
        Assert.AreEqual(Speaker.Antelope, callout.Runner.CurrentSpeaker);
        Assert.IsTrue(inventory.Contains(CachudCallout.DiceItemName));
        ReadAndAdvance();
        Assert.AreEqual(StoryScript.AntelopeDiceReturned[1].Text, callout.CurrentLine);
        Assert.AreEqual(Speaker.Orca, callout.Runner.CurrentSpeaker, "Orca promises to help with the game.");
        StringAssert.Contains("Just trust ME", callout.CurrentLine);
        Assert.IsTrue(inventory.Contains(CachudCallout.DiceItemName));
        Assert.AreEqual(0, games, "No game until the last line is read.");
        ReadAndAdvance();
        Assert.IsFalse(inventory.Contains(CachudCallout.DiceItemName));
        Assert.AreEqual(2, inventory.ItemCount());
        Assert.AreEqual("Other clue", inventory.GetItem(0));
        Assert.AreEqual("Another clue", inventory.GetItem(1));
        Assert.IsTrue(callout.IsReadyForGame);
        Assert.AreEqual(CachudCallout.Phase.Returning, callout.CurrentPhase);
        Assert.AreEqual(0, games);
        callout.Tick(CachudCallout.ReturnDuration * 0.5f);
        Assert.AreEqual(0, games);
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.AreEqual(1, games);
        callout.Tick(10f);
        Assert.AreEqual(1, games, "The future game must be requested once, not every frame.");
    }

    [Test]
    public void DiceHandInUsesTheSharedInventoryEvenWhenItIsNotOnThePlayer()
    {
        Object.DestroyImmediate(inventory);
        var bag = new GameObject("Central inventory");
        bag.transform.SetParent(root.transform);
        inventory = bag.AddComponent<InventorySystem>();
        Call(inventory, "Awake");
        Assert.IsNull(player.GetComponent<InventorySystem>());
        inventory.TryAdd(CachudCallout.DiceItemName);
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeDiceReturned[0].Text, callout.CurrentLine);
        ReadThrough();
        Assert.IsTrue(callout.IsReadyForGame);
        Assert.IsFalse(inventory.Contains(CachudCallout.DiceItemName));
    }

    [Test]
    public void FindingDiceBeforeTheFirstMeetingStillWorks()
    {
        inventory.TryAdd(CachudCallout.DiceItemName);
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeDiceReturned[0].Text, callout.CurrentLine);
        ReadThrough();
        Assert.IsTrue(callout.HasDice);
        Assert.AreEqual(CachudCallout.Phase.Returning, callout.CurrentPhase);
    }

    [Test]
    public void EscapingBeforeAcknowledgingTheHandInKeepsDiceInInventory()
    {
        inventory.TryAdd(CachudCallout.DiceItemName);
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        callout.Tick(0f, false, true);
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.IsTrue(inventory.Contains(CachudCallout.DiceItemName));
        Assert.IsFalse(callout.IsReadyForGame);
    }

    [Test]
    public void CancellingTheGameHandoffKeepsReturnedDiceAndAllowsALaterRequest()
    {
        inventory.TryAdd(CachudCallout.DiceItemName);
        int games = 0;
        callout.GameRequested += () => games++;
        Assert.IsTrue(callout.TryKnock());
        callout.Tick(CachudCallout.PanDuration);
        ReadThrough();
        callout.Cancel();
        Assert.IsTrue(callout.IsReadyForGame);
        Assert.AreEqual(0, games);
        player.position = callout.transform.position + Vector3.forward * 2f;
        Assert.IsTrue(callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        Assert.AreEqual(StoryScript.AntelopeRematch[0].Text, callout.CurrentLine);
        ReadThrough();
        callout.Tick(CachudCallout.ReturnDuration);
        Assert.AreEqual(1, games);
        Assert.AreEqual(0, inventory.ItemCount(), "No duplicate dice or extra hand-in.");
    }

    [Test]
    public void FullInventoryDoesNotPretendTheDiceWereCollected()
    {
        for (int i = 0; i < inventory.SlotCount(); i++) Assert.IsTrue(inventory.TryAdd("Clue " + i));
        Assert.IsFalse(inventory.TryAdd(CachudCallout.DiceItemName));
        VisitWithoutDice();
        Assert.IsFalse(callout.IsReadyForGame);
        Assert.IsTrue(callout.HasRequestedDice);
    }

    [Test]
    public void SceneDiceUseTheirWorldSpriteAndSitInsideTheFountainWithinReachOfTheRim()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            PickupItem dice = null;
            FountainWater water = null;
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                if (sceneRoot.name == "Lost Dice") dice = sceneRoot.GetComponent<PickupItem>();
                FountainWater found = sceneRoot.GetComponentInChildren<FountainWater>();
                if (found != null) water = found;
            }
            Assert.IsNotNull(dice);
            Assert.IsNotNull(water);
            var data = new SerializedObject(dice);
            Assert.AreEqual(CachudCallout.DiceItemName, data.FindProperty("itemName").stringValue);
            const string art = "Assets/Sprites/dice/diceWorldSprite.png";
            Assert.AreEqual(art, AssetDatabase.GetAssetPath(dice.GetComponent<SpriteRenderer>().sprite));
            var importer = (TextureImporter)AssetImporter.GetAtPath(art);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(192f, importer.spritePixelsPerUnit);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.IsFalse(importer.mipmapEnabled);
            var waterData = new SerializedObject(water);
            float scale = water.transform.lossyScale.y;
            float waterY = water.transform.position.y - waterData.FindProperty("drop").floatValue * scale;
            float wall = waterData.FindProperty("wallRadius").floatValue * scale;
            float column = waterData.FindProperty("columnRadius").floatValue * scale;
            Vector3 offset = dice.transform.position - water.transform.position;
            offset.y = 0f;
            Assert.That(offset.magnitude, Is.InRange(column + 0.5f, wall - 0.2f));
            Assert.Greater(dice.transform.position.y - 0.5f - data.FindProperty("bobHeight").floatValue, waterY);
            Assert.Greater(data.FindProperty("pickupRadius").floatValue, wall + 1.5f - offset.magnitude);
            Assert.IsTrue(data.FindProperty("glow").boolValue);
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    private void VisitWithoutDice()
    {
        Assert.IsTrue(callout.TryKnock() || callout.TryTalk());
        callout.Tick(CachudCallout.PanDuration);
        ReadThrough();
        callout.Tick(CachudCallout.ReturnDuration);
    }

    private void ReadThrough()
    {
        for (int i = 0; i < 50 && (callout.CurrentPhase == CachudCallout.Phase.Typing ||
            callout.CurrentPhase == CachudCallout.Phase.Waiting); i++) ReadAndAdvance();
    }

    private void ReadAndAdvance()
    {
        if (callout.CurrentPhase == CachudCallout.Phase.Typing) callout.Tick(0f, true);
        Assert.AreEqual(CachudCallout.Phase.Waiting, callout.CurrentPhase);
        callout.Tick(0f, true);
    }

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, PrivateInstance).SetValue(target, value);

    private static void Call(object target, string method) =>
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
}
