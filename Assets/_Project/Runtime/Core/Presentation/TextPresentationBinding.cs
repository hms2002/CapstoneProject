using UnityEngine;

public interface ITextValueSink
{
    void SetText(string value);
}

public interface ITextPresentationBackend
{
    bool CanSetText(Component target);
    bool TrySetText(Component target, string value);
    bool TryGetText(Component target, out string value);
    bool TryGetPreferredWidth(Component target, out float preferredWidth);
    bool TryForceMeshUpdate(Component target);
}

/// <summary>Projects text through the presentation assembly without a Core dependency on TMP or uGUI.</summary>
public static class TextPresentationBinding
{
    private static ITextPresentationBackend backend;

    public static void RegisterBackend(ITextPresentationBackend value) => backend = value;

    public static bool TrySetText(Component target, string value)
    {
        if (target == null)
            return false;

        if (target is ITextValueSink textSink)
        {
            textSink.SetText(value);
            return true;
        }

        return backend != null && backend.TrySetText(target, value);
    }

    public static bool TryGetText(Component target, out string value)
    {
        value = null;
        return target != null && backend != null && backend.TryGetText(target, out value);
    }

    public static bool TryGetPreferredWidth(Component target, out float preferredWidth)
    {
        preferredWidth = 0f;
        return target != null && backend != null && backend.TryGetPreferredWidth(target, out preferredWidth);
    }

    public static bool TryForceMeshUpdate(Component target)
    {
        return target != null && backend != null && backend.TryForceMeshUpdate(target);
    }

    public static bool TryResolveInChildren(Transform root, out Component target)
    {
        target = null;
        if (root == null)
            return false;

        Component[] candidates = root.GetComponentsInChildren<Component>(true);
        for (int i = 0; i < candidates.Length; i++)
        {
            Component candidate = candidates[i];
            if (candidate == null || candidate.transform == root)
                continue;

            if (!(candidate is ITextValueSink) && (backend == null || !backend.CanSetText(candidate)))
                continue;

            target = candidate;
            return true;
        }

        return false;
    }
}
