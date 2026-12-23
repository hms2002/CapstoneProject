using System;
using TMPro;
using UnityEngine;

/// <summary>Projects one authored creature card; the tab owns selection and progression data.</summary>
[DisallowMultipleComponent]
public sealed class EncyclopediaCharacterEntryView : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button button;
    [SerializeField] private UnityEngine.UI.Image portraitImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private GameObject selectedMarker;
    [SerializeField] private GameObject affectionRoot;
    [SerializeField] private GameObject gradientRoot;
    [SerializeField] private UnityEngine.UI.Image[] affectionFillImages = Array.Empty<UnityEngine.UI.Image>();

    private int entryIndex = -1;
    private bool interactionEnabled = true;
    public event Action<int> Selected;

    private void Awake()
    {
        if (button != null)
            button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }

    public void Bind(int index, string title, Sprite portrait, bool character, int affection, bool selected,
        bool discovered = true, bool bossStyle = true, NPCData npc = null)
    {
        entryIndex = index;
        gameObject.SetActive(true);
        if (titleText != null)
        {
            titleText.text = discovered ? title ?? string.Empty : "???";
            titleText.color = character && bossStyle ? new Color32(255, 240, 201, 255) : new Color32(65, 43, 34, 255);
        }
        EncyclopediaPortraitUtility.SetSprite(portraitImage, portrait);
        if (portraitImage != null) portraitImage.color = discovered ? Color.white : Color.black;
        if (gradientRoot != null) gradientRoot.SetActive(character && bossStyle);
        SetSelected(selected);
        int heartCount = character && discovered ? NpcAffectionDialogue.GetMaximumAffection(npc) : 0;
        if (affectionRoot != null)
            affectionRoot.SetActive(heartCount > 0);
        EncyclopediaAffectionHearts.Bind(affectionFillImages, heartCount, affection);
        SetInteractionEnabled(interactionEnabled);
    }

    public void SetPortrait(Sprite portrait) => EncyclopediaPortraitUtility.SetSprite(portraitImage, portrait);

    public void SetSelected(bool selected)
    {
        if (selectedMarker != null)
            selectedMarker.SetActive(selected);
    }

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (button != null)
            button.interactable = enabled && entryIndex >= 0;
    }

    public void Clear()
    {
        entryIndex = -1;
        EncyclopediaPortraitUtility.SetSprite(portraitImage, null);
        SetSelected(false);
        gameObject.SetActive(false);
    }

    private void HandleClick()
    {
        if (interactionEnabled && entryIndex >= 0)
            Selected?.Invoke(entryIndex);
    }
}

internal static class EncyclopediaAffectionHearts
{
    public static void Bind(UnityEngine.UI.Image[] fills, int maximum, int affection)
    {
        int visibleCount = Mathf.Min(maximum, fills.Length);
        for (int i = 0; i < fills.Length; i++)
        {
            var fill = fills[i];
            if (fill == null) continue;
            fill.fillAmount = i < affection ? 1f : 0f;

            // Each heart owns Empty and Fill. The row's pivot centers cards and right-aligns details.
            if (fill.rectTransform.parent is not RectTransform heart) continue;
            heart.gameObject.SetActive(i < visibleCount);
            if (i == visibleCount - 1 && heart.parent is RectTransform row)
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, heart.anchoredPosition.x + heart.rect.xMax);
        }
    }
}
