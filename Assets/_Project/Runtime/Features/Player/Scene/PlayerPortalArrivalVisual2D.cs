using System.Collections.Generic;
using UnityEngine;

/// <summary>Temporarily hides authored player, weapon and shadow renderers until a portal opens. The shared Hub presentation owns fall poses.</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class PlayerPortalArrivalVisual2D : MonoBehaviour
{
    [SerializeField] private Transform[] liftedRoots;
    [SerializeField] private Transform shadow;
    private readonly Dictionary<Renderer, bool> visibility = new();
    private bool playing;
    private SpriteRenderer raisedBody;
    private int originalOrder;
    public bool IsConfigured => liftedRoots != null && liftedRoots.Length > 0 && liftedRoots[0] != null;

    public bool Begin()
    {
        if (playing || !IsConfigured) return false;
        visibility.Clear();
        foreach (Transform root in liftedRoots)
            if (root != null)
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                    visibility[renderer] = renderer.forceRenderingOff;
        if (shadow != null)
        {
            foreach (Renderer renderer in shadow.GetComponentsInChildren<Renderer>(true))
                visibility[renderer] = renderer.forceRenderingOff;
        }
        playing = true;
        return true;
    }

    public void SetVisible(bool value)
    {
        foreach (var pair in visibility)
            if (pair.Key != null) pair.Key.forceRenderingOff = !value || pair.Value;
    }

    // Only the body root should move above the blue arrival portal, not the shadow or HUD.
    public void RaiseAboveBossShortcut()
    {
        if (!playing || raisedBody != null || !IsConfigured) return;
        var body = liftedRoots[0].GetComponent<SpriteRenderer>();
        if (body == null || body.sortingLayerName != "Entity" || body.sortingOrder > 1) return;
        raisedBody = body;
        originalOrder = body.sortingOrder;
        body.sortingOrder = 2;
    }

    public void Restore()
    {
        if (!playing) return;
        if (raisedBody != null) raisedBody.sortingOrder = originalOrder;
        raisedBody = null;
        SetVisible(true);
        visibility.Clear();
        playing = false;
    }

    private void OnDisable() => Restore();
#if UNITY_EDITOR
    public void EditorConfigure(Transform[] roots, Transform shadowRoot) { liftedRoots = roots; shadow = shadowRoot; }
#endif
}
