using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Upgrades world-space character and pickup sprites to the custom HD-2D Orca/Lit Sprite material
// at runtime (without modifying gameplay scripts, colliders, or dialogue). Periodically checks for
// newly spawned world sprites (like Ollie appearing beside the Orca statue or on the lighthouse
// island) while leaving UI, Orca's ethereal glowing spirit, and custom-shader sprites untouched.
[DisallowMultipleComponent]
public sealed class SpriteLightingBootstrap : MonoBehaviour
{
    public const string ShaderResourcePath = "SpriteLighting/LitSprite";
    public const string ShaderName = SpriteLightTint.LitSpriteShaderName;
    private const float ScanInterval = 1.25f;

    private static Material characterMaterial;
    private static Material pickupMaterial;
    private static Material spiritMaterial;

    private readonly HashSet<int> upgraded = new HashSet<int>();
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        characterMaterial = null;
        pickupMaterial = null;
        spiritMaterial = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) Bootstrap();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<CameraFollow>() != null && FindAnyObjectByType<SpriteLightingBootstrap>() == null)
        {
            new GameObject("Sprite lighting", typeof(SpriteLightingBootstrap));
        }
    }

    public static Shader LoadShader()
    {
        Shader shader = Resources.Load<Shader>(ShaderResourcePath);
        return shader != null ? shader : Shader.Find(ShaderName);
    }

    public static Material CharacterMaterial()
    {
        if (characterMaterial != null) return characterMaterial;
        Material asset = Resources.Load<Material>("SpriteLighting/LitCharacterSprite");
        if (asset != null)
        {
            characterMaterial = asset;
            return characterMaterial;
        }
        Shader shader = LoadShader();
        if (shader == null) return null;
        characterMaterial = new Material(shader)
        {
            name = "Lit Character Sprite",
            hideFlags = HideFlags.DontSave,
        };
        characterMaterial.SetFloat("_MinAmbient", 0.14f);
        characterMaterial.SetFloat("_LightWrap", 0.55f);
        characterMaterial.SetFloat("_Exposure", 1.15f);
        characterMaterial.SetFloat("_RimStrength", 1.05f);
        characterMaterial.SetFloat("_RimWidth", 1.25f);
        characterMaterial.SetFloat("_NormalCurvature", 0.6f);
        characterMaterial.SetFloat("_WetSheen", 0.85f);
        characterMaterial.SetFloat("_ShadowOffset", 0.55f);
        characterMaterial.SetFloat("_SelfGlow", 0.02f);
        characterMaterial.SetColor("_SelfGlowColor", new Color(0.75f, 0.86f, 1f, 1f));
        return characterMaterial;
    }

    public static Material PickupMaterial()
    {
        if (pickupMaterial != null) return pickupMaterial;
        Shader shader = LoadShader();
        if (shader == null) return null;
        pickupMaterial = new Material(shader)
        {
            name = "Lit Pickup Sprite",
            hideFlags = HideFlags.DontSave,
        };
        pickupMaterial.SetFloat("_MinAmbient", 0.28f);
        pickupMaterial.SetFloat("_LightWrap", 0.65f);
        pickupMaterial.SetFloat("_Exposure", 1.45f);
        pickupMaterial.SetFloat("_RimStrength", 1.45f);
        pickupMaterial.SetFloat("_RimWidth", 1.5f);
        pickupMaterial.SetFloat("_NormalCurvature", 0.45f);
        pickupMaterial.SetFloat("_WetSheen", 0.7f);
        pickupMaterial.SetFloat("_ShadowOffset", 0.25f);
        // Subtle moonlit glint so clue items remain legible and inviting in the dark.
        pickupMaterial.SetFloat("_SelfGlow", 0.26f);
        pickupMaterial.SetColor("_SelfGlowColor", new Color(0.86f, 0.92f, 1f, 1f));
        return pickupMaterial;
    }

    public static Material SpiritMaterial()
    {
        if (spiritMaterial != null) return spiritMaterial;
        Shader shader = LoadShader();
        if (shader == null) return null;
        spiritMaterial = new Material(shader)
        {
            name = "Lit Spirit Sprite",
            hideFlags = HideFlags.DontSave,
        };
        spiritMaterial.SetFloat("_MinAmbient", 0.52f);
        spiritMaterial.SetFloat("_LightWrap", 0.8f);
        spiritMaterial.SetFloat("_Exposure", 1.1f);
        spiritMaterial.SetFloat("_RimStrength", 1.65f);
        spiritMaterial.SetFloat("_RimWidth", 1.5f);
        spiritMaterial.SetFloat("_NormalCurvature", 0.4f);
        spiritMaterial.SetFloat("_WetSheen", 0.35f);
        spiritMaterial.SetFloat("_ShadowOffset", 0.25f);
        spiritMaterial.SetFloat("_SelfGlow", 0.82f);
        spiritMaterial.SetColor("_SelfGlowColor", new Color(0.76f, 0.94f, 1f, 1f));
        return spiritMaterial;
    }

    private void Start()
    {
        ApplyToScene();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + ScanInterval;
        ApplyToScene();
    }

    // Applies HD-2D sprite lighting to world character, spirit & pickup SpriteRenderers.
    public int ApplyToScene()
    {
        Material charMat = CharacterMaterial();
        Material pickMat = PickupMaterial();
        Material spirMat = SpiritMaterial();
        if (charMat == null || pickMat == null || spirMat == null) return 0;

        int applied = 0;
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (sr == null) continue;
            int id = sr.GetInstanceID();
            if (upgraded.Contains(id)) continue;

            if (sr.GetComponentInParent<Canvas>() != null) continue;
            if (!IsDefaultSpriteMaterial(sr.sharedMaterial)) continue;

            bool isSpirit = sr.GetComponent<OrcaSpirit>() != null;
            bool isPickup = !isSpirit && sr.GetComponent<PickupItem>() != null;
            sr.sharedMaterial = isSpirit ? spirMat : isPickup ? pickMat : charMat;

            // Ensure dynamically spawned characters (like OllieFigure) also feed occlusion data.
            if (!isSpirit && !isPickup && sr.GetComponent<SpriteLightTint>() == null && sr.GetComponent<OllieFigure>() != null)
            {
                sr.gameObject.AddComponent<SpriteLightTint>();
            }

            upgraded.Add(id);
            applied++;
        }
        return applied;
    }

    private static bool IsDefaultSpriteMaterial(Material mat)
    {
        if (mat == null || mat.shader == null) return true;
        string s = mat.shader.name;
        return s == "Sprites/Default"
            || s == "Universal Render Pipeline/2D/Sprite-Unlit-Default"
            || s == ShaderName;
    }
}
