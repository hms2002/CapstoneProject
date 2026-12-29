using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Responsibility: own only the minimap's local display size and shared keyboard/button cycle,
/// independently of dungeon discovery and the presenter's scene visibility.
/// </summary>
[DisallowMultipleComponent]
public sealed class DungeonMinimapSizeController : MonoBehaviour
{
    [SerializeField] private RectTransform mapBody;
    [UnityEngine.Serialization.FormerlySerializedAs("expandButton")]
    [SerializeField] private Button sizeButton;
    [SerializeField] private TMP_Text scaleLabel;
    [SerializeField, Min(1f)] private float expandedAreaMultiplier = 6f;

    private const int Collapsed = 0;
    private const int Normal = 1;
    private const int Expanded = 2;
    private int sizeLevel = Normal;
    private Vector3 normalScale;
    private CanvasGroup visibility;

    private void Awake()
    {
        normalScale = mapBody != null ? mapBody.localScale : Vector3.one;
        visibility = GetComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        if (sizeButton != null)
            sizeButton.onClick.AddListener(CycleSize);
        ApplySize();
    }

    private void OnDisable()
    {
        if (sizeButton != null)
            sizeButton.onClick.RemoveListener(CycleSize);
    }

    private void Update()
    {
        // Keep the original expansion binding for existing player profiles.
        if (InputActionQuery.WasPressedThisFrame(InputActionId.MinimapExpand))
            CycleSize();
    }

    private void CycleSize()
    {
        if (visibility != null && (!visibility.interactable || visibility.alpha <= 0f))
            return;
        if (UiInteractionStateQuery.HasBlockingUI()) return;

        sizeLevel = sizeLevel == Expanded ? Collapsed : sizeLevel + 1;
        ApplySize();
    }

    private void ApplySize()
    {
        float scale = sizeLevel == Expanded
            ? Mathf.Sqrt(Mathf.Max(1f, expandedAreaMultiplier))
            : 1f;
        if (mapBody != null)
        {
            mapBody.localScale = new Vector3(normalScale.x * scale, normalScale.y * scale, normalScale.z);
            mapBody.gameObject.SetActive(sizeLevel != Collapsed);
        }

        if (scaleLabel != null)
            scaleLabel.text = sizeLevel == Collapsed ? "OFF" : scale.ToString("0.##", CultureInfo.InvariantCulture) + "x";
    }
}
