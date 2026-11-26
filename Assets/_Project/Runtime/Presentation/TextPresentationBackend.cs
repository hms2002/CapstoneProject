using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TextPresentationBackend : ITextPresentationBackend
{
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        TextPresentationBinding.RegisterBackend(new TextPresentationBackend());
    }

    public bool CanSetText(Component target) => target is TMP_Text || target is Text;

    public bool TrySetText(Component target, string value)
    {
        switch (target)
        {
            case TMP_Text tmp: tmp.text = value; return true;
            case Text text: text.text = value; return true;
            default: return false;
        }
    }

    public bool TryGetText(Component target, out string value)
    {
        switch (target)
        {
            case TMP_Text tmp: value = tmp.text; return true;
            case Text text: value = text.text; return true;
            default: value = null; return false;
        }
    }

    public bool TryGetPreferredWidth(Component target, out float preferredWidth)
    {
        switch (target)
        {
            case TMP_Text tmp: preferredWidth = tmp.preferredWidth; return true;
            case Text text: preferredWidth = text.preferredWidth; return true;
            default: preferredWidth = 0f; return false;
        }
    }

    public bool TryForceMeshUpdate(Component target)
    {
        if (!(target is TMP_Text tmp))
            return false;

        tmp.ForceMeshUpdate();
        return true;
    }
}
