using UnityEngine;

// The boat's square sail (gameboat's pPlane1, hanging from the top of the mast) rolls up to its top
// edge and down again: it hangs from a pivot along that edge and is squashed up towards it, to a
// tight roll RolledHeight of its height. The opening rolls it up as the boat comes in to the dock,
// so the jump ashore doesn't go through it; the ferry lets it down for the crossing and rolls it up
// again before each landing. Moored, it stays rolled.
[DisallowMultipleComponent]
public sealed class BoatSail : MonoBehaviour
{
    public const string SailName = "pPlane1";
    public const float RolledHeight = 0.08f;
    // How long rolling it all the way up (or down) takes.
    public const float RollSeconds = 1.2f;

    private Transform pivot;
    private bool searched;

    // 0 let down, 1 rolled up.
    public float Furl { get; private set; }
    // The sail itself, once found.
    public Transform Sail { get; private set; }
    // How tall it stands now, as a share of its full height.
    public float HeightShare => pivot != null ? pivot.localScale.y : 1f;

    public static BoatSail Of(GameObject boat)
    {
        if (boat == null) return null;
        BoatSail sail = boat.GetComponent<BoatSail>();
        return sail != null ? sail : boat.AddComponent<BoatSail>();
    }

    public void SetFurl(float amount)
    {
        Furl = Mathf.Clamp01(amount);
        if (!Hang()) return;
        float eased = Furl * Furl * (3f - 2f * Furl);
        pivot.localScale = new Vector3(1f, Mathf.Lerp(1f, RolledHeight, eased), 1f);
    }

    // Hangs the sail (once) from a pivot along its top edge, lined up with its parent, so the squash
    // pulls it straight up.
    private bool Hang()
    {
        if (pivot != null) return true;
        if (searched) return false;
        searched = true;
        Renderer sail = null;
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
        {
            if (part.name != SailName) continue;
            sail = part;
            break;
        }
        if (sail == null || sail.transform.parent == null) return false;
        Transform parent = sail.transform.parent;
        Bounds local = BoatFit.LocalBounds(parent, sail);
        pivot = new GameObject("Sail roll").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = new Vector3(local.center.x, local.max.y, local.center.z);
        pivot.localRotation = Quaternion.identity;
        pivot.localScale = Vector3.one;
        sail.transform.SetParent(pivot, true);
        Sail = sail.transform;
        return true;
    }
}
