using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Ollie getting away on the lighthouse island once he has had his say (StoryDirector.Confront), a
// short cutscene the player only watches: his sprite drops the orb (Speaker.Ollie), which floats up
// from his hands to over his head, spinning through its frames (OrbMagic) in a ring of blue sparks
// and a blue light, shaking harder and harder; at BurstTime it blows apart in a big blue blast
// (OrbMagic.Burst) with a flash of blue light, and Ollie and the orb are gone in that instant. Done
// at Length, once the flash has died. Plain values only, so a script reload loses nothing.
public sealed class OllieVanish : IDisposable
{
    // The orb's climb from his hands to over his head.
    public const float RiseTime = 0.5f;
    // When it bursts and he is gone; the whole cutscene's length.
    public const float BurstTime = 2.4f;
    public const float Length = 3.2f;
    // How long the blast's flash of light takes to die.
    public const float FlashTime = 0.45f;
    public const float FlashIntensity = 9f;
    // The orb's size (metres across) over his head, and how far over his head its middle floats.
    public const float OrbSize = 0.7f;
    public const float OrbLift = 0.5f;
    public const float BurstRadius = 2.6f;
    // How far (metres) the orb shakes either way as it starts and just before it bursts.
    public const float FirstShake = 0.01f;
    public const float LastShake = 0.17f;

    private readonly OllieFigure figure;
    private readonly Scene scene;
    private readonly Vector3 hand;
    private readonly Vector3 rest;
    private GameObject orb;
    private Transform orbArt;
    private SpriteRenderer orbSprite;
    private Light orbLight;
    private GameObject flash;
    private Light flashLight;

    public float Time { get; private set; }
    public bool HasBurst { get; private set; }
    public bool IsDone => Time >= Length;
    public GameObject Orb => orb;
    public SpriteRenderer OrbSprite => orbSprite;
    public GameObject Flash => flash;
    // Where the orb floats once risen, and how far it shakes either way right now.
    public Vector3 OrbRest => rest;
    public float Shake { get; private set; }

    // figure: Ollie (null without his sprite: the orb then rises from at). parent: what the orb
    // hangs under; scene: where the blast goes.
    public OllieVanish(OllieFigure figure, Vector3 at, Transform parent, Scene scene)
    {
        this.figure = figure;
        this.scene = scene;
        Vector3 ground = figure != null ? figure.Ground : at;
        if (figure != null) figure.SetLook(Speaker.Ollie);
        hand = ground + Vector3.up * (OllieFigure.Height * 0.5f);
        rest = ground + Vector3.up * (OllieFigure.Height + OrbLift);

        orb = new GameObject("Ollie's orb");
        if (parent != null) orb.transform.SetParent(parent, false);
        orb.transform.position = hand;
        var art = new GameObject("Orb art");
        art.transform.SetParent(orb.transform, false);
        orbArt = art.transform;
        orbSprite = art.AddComponent<SpriteRenderer>();
        orbSprite.sprite = OrbMagic.FrameAt(0f);
        orbSprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        orbSprite.receiveShadows = false;
        OrbMagic.Glow(orb.transform, 0.35f);
        orbLight = orb.AddComponent<Light>();
        orbLight.type = LightType.Point;
        orbLight.color = OrbMagic.Blues[2];
        orbLight.range = 5f;
        orbLight.intensity = 1f;
        orbLight.shadows = LightShadows.None;
        PlaceOrb(0f);
    }

    // One frame of the cutscene.
    public void Step(float deltaTime)
    {
        Time += Mathf.Max(0f, deltaTime);
        if (!HasBurst)
        {
            if (Time >= BurstTime) Burst();
            else PlaceOrb(Time);
        }
        if (flash == null) return;
        float left = 1f - (Time - BurstTime) / FlashTime;
        if (left <= 0f)
        {
            Discard(flash);
            flash = null;
            flashLight = null;
        }
        else flashLight.intensity = FlashIntensity * left * left;
    }

    // The orb at time: rising, then shaking harder and harder, its frames spinning faster.
    private void PlaceOrb(float time)
    {
        if (orb == null) return;
        float rise = Mathf.SmoothStep(0f, 1f, time / RiseTime);
        float build = Mathf.Clamp01((time - RiseTime) / (BurstTime - RiseTime));
        Shake = time < RiseTime ? 0f : Mathf.Lerp(FirstShake, LastShake, build * build);
        Camera view = Camera.main;
        Vector3 across = view != null ? view.transform.right : Vector3.right;
        float sideways = Mathf.PerlinNoise(time * 31f, 0.3f) * 2f - 1f;
        float upways = Mathf.PerlinNoise(0.7f, time * 29f) * 2f - 1f;
        orb.transform.position = Vector3.Lerp(hand, rest, rise) + (across * sideways + Vector3.up * upways) * Shake;
        float size = Mathf.Lerp(OrbSize * 0.5f, OrbSize, rise);
        orbArt.localScale = new Vector3(size, size, size);
        if (view != null) orbArt.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
        orbSprite.sprite = OrbMagic.FrameAt(time * (1f + 2f * build));
        orbLight.intensity = Mathf.Lerp(1f, 3.5f, build) * (0.85f + 0.15f * Mathf.PerlinNoise(time * 12f, 0.5f));
    }

    // The blast: sparks, a flash of light, and Ollie and the orb gone at once.
    private void Burst()
    {
        HasBurst = true;
        Shake = 0f;
        Vector3 at = orb != null ? orb.transform.position : rest;
        OrbMagic.Burst(scene, at, BurstRadius);
        flash = new GameObject("Orb flash");
        if (orb != null && orb.transform.parent != null) flash.transform.SetParent(orb.transform.parent, false);
        flash.transform.position = at;
        flashLight = flash.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = OrbMagic.Blues[2];
        flashLight.range = 14f;
        flashLight.intensity = FlashIntensity;
        flashLight.shadows = LightShadows.None;
        Discard(orb);
        orb = null;
        if (figure != null) Discard(figure.gameObject);
    }

    // Clears up whatever is left (Ollie too, if he had not gone yet).
    public void Dispose()
    {
        Discard(orb);
        orb = null;
        Discard(flash);
        flash = null;
        if (figure != null) Discard(figure.gameObject);
    }

    private static void Discard(Object thing)
    {
        if (thing == null) return;
        if (Application.isPlaying) Object.Destroy(thing);
        else Object.DestroyImmediate(thing);
    }
}
