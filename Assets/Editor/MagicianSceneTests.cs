using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MagicianSceneTests
{
    [Test]
    public void SceneConnectsTheBuildingOneDoorwayAndReplacesTheSecondLetterWithTheWand()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            Transform map = null;
            MagicianEncounter encounter = null;
            PickupItem wand = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "IslanddemoV3") map = root.transform;
                if (root.TryGetComponent(out MagicianEncounter found)) encounter = found;
                if (root.name == "MagicWand") wand = root.GetComponent<PickupItem>();
                Assert.AreNotEqual("ClueLetter2", root.name);
            }
            Assert.IsNotNull(map);
            Transform door = MagicianEncounter.FindDoor(map.Find("world/building1"));
            Assert.IsNotNull(door);
            Assert.IsNotNull(encounter);
            Bounds bounds = door.GetComponent<Renderer>().bounds;
            Vector3 offset = encounter.transform.position - bounds.center;
            Assert.Less(new Vector2(offset.x, offset.z).magnitude, 1.5f);
            Assert.AreEqual(bounds.min.y, encounter.transform.position.y, 0.1f);
            Assert.IsNotNull(new SerializedObject(encounter).FindProperty("rewardPaper").objectReferenceValue);
            // The player starts with the lantern, so its bag icon lives on the player's lantern.
            PlayerLantern lantern = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (lantern == null) lantern = root.GetComponentInChildren<PlayerLantern>(true);
            Assert.IsNotNull(lantern);
            var lanternSettings = new SerializedObject(lantern);
            Assert.IsNotNull(lanternSettings.FindProperty("itemSprite").objectReferenceValue);
            Assert.IsTrue(lanternSettings.FindProperty("startWithLantern").boolValue);
            Assert.IsNotNull(wand);
            Assert.AreEqual(MagicianEncounter.WandItemName,
                new SerializedObject(wand).FindProperty("itemName").stringValue);
            Assert.IsNotNull(wand.GetComponent<WandMagic>());
            Assert.IsNotNull(wand.GetComponent<GrassBillboard>());
            SpriteRenderer sprite = wand.GetComponent<SpriteRenderer>();
            // In the world the wand plays the two-frame sparkle; in the bag it is the still Idle Wand.
            Sprite[] sparkle = { null, null };
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/AnimatedWand.png"))
            {
                if (asset is Sprite frame && frame.name == "AnimatedWand_0") sparkle[0] = frame;
                if (asset is Sprite frame2 && frame2.name == "AnimatedWand_1") sparkle[1] = frame2;
            }
            Assert.IsNotNull(sparkle[0]);
            Assert.IsNotNull(sparkle[1]);
            Assert.Greater(sparkle[0].rect.y, sparkle[1].rect.y, "The top frame of the sheet plays first.");
            Assert.AreEqual(sparkle[0], sprite.sprite);
            CollectionAssert.AreEqual(sparkle, wand.GetComponent<WandMagic>().Frames);
            Assert.AreEqual(4f, wand.GetComponent<WandMagic>().FramesPerSecond, 0.5f);
            Sprite idle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/IdleWand.png");
            Assert.IsNotNull(idle);
            Assert.AreEqual(idle, new SerializedObject(wand).FindProperty("inventorySprite").objectReferenceValue);
            Assert.AreEqual(FilterMode.Point, sprite.sprite.texture.filterMode, "Pixel art stays crisp.");
            Assert.AreEqual(FilterMode.Point, idle.texture.filterMode, "Pixel art stays crisp.");
            Assert.IsNotNull(sprite.sharedMaterial);
            Assert.AreEqual("Sprites/Default", sprite.sharedMaterial.shader.name);
            Assert.IsTrue(new SerializedObject(wand).FindProperty("glow").boolValue);
            Assert.IsTrue(new SerializedObject(wand).FindProperty("bob").boolValue);
            var stageObject = new GameObject("Entrance placement test");
            try
            {
                ShellMinigame game = stageObject.AddComponent<ShellMinigame>();
                game.PlayInWorld(map.Find("world/building1"), encounter.transform.position);
                WorldHatStage stage = stageObject.GetComponent<WorldHatStage>();
                Vector3 front = encounter.transform.position - bounds.center;
                front.y = 0f;
                front.Normalize();
                Vector3 stageOffset = stage.Centre - encounter.transform.position;
                Vector3 viewerOffset = stage.ViewingPoint - encounter.transform.position;
                Assert.AreEqual(3f, Vector3.Dot(stageOffset, front), 0.01f);
                Assert.AreEqual(12f, Vector3.Dot(viewerOffset, front), 0.01f);
                Assert.That(stage.Centre.y, Is.InRange(bounds.min.y + 1f, bounds.max.y));
                Physics.SyncTransforms();
                Assert.IsFalse(Physics.CheckCapsule(stage.ViewingPoint + Vector3.up * 0.6f,
                    stage.ViewingPoint + Vector3.up * 1.5f, 0.45f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore), "The viewing spot must be clear of the house, lamps and fences.");
                game.Hide();
            }
            finally
            {
                Object.DestroyImmediate(stageObject);
            }
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
