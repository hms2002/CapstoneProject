using UnityEngine;
using UnityEngine.UI;

public sealed partial class ChestFirstOpenRevealPresentation
{
    private readonly struct LayoutMetrics
    {
        public readonly float Width;
        public readonly float TopWidth;
        public readonly float MiddleWidth;
        public readonly float DownWidth;
        public readonly float TopHeight;
        public readonly float MiddleHeight;
        public readonly float DownHeight;
        public readonly Vector2 GridSize;

        public LayoutMetrics(
            float width,
            float topWidth,
            float middleWidth,
            float downWidth,
            float topHeight,
            float middleHeight,
            float downHeight,
            Vector2 gridSize)
        {
            Width = width;
            TopWidth = topWidth;
            MiddleWidth = middleWidth;
            DownWidth = downWidth;
            TopHeight = topHeight;
            MiddleHeight = middleHeight;
            DownHeight = downHeight;
            GridSize = gridSize;
        }
    }

    private void ApplyRevealPose(float t, float? resizePivotY = null)
    {
        t = Mathf.Clamp01(t);
        LayoutMetrics metrics = ResolveLayoutMetrics();
        float revealedMiddleHeight = metrics.MiddleHeight * t;
        float totalHeight = metrics.TopHeight + revealedMiddleHeight + metrics.DownHeight;

        SetChestPanelSize(metrics.Width, totalHeight, metrics.TopHeight + metrics.MiddleHeight + metrics.DownHeight, resizePivotY);

        if (chestPanel != null)
        {
            SetStackChild(middleRevealSlot, metrics.MiddleWidth, revealedMiddleHeight, totalHeight, metrics.TopHeight);
            SetStackChild(downFrame, metrics.DownWidth, metrics.DownHeight, totalHeight, metrics.TopHeight + revealedMiddleHeight);
            SetStackChild(topSlot, metrics.TopWidth, metrics.TopHeight, totalHeight, 0f);
        }

        SetStretch(topAnimRoot);
        SetStretch(middleViewport);
        SetTopStretch(middleContent, metrics.MiddleHeight);
        SetStretch(topFrame);
        SetStretch(middleFrame);

        SetSize(topFrame, metrics.TopWidth, metrics.TopHeight);
        SetSize(middleContent, metrics.MiddleWidth, metrics.MiddleHeight);
        SetSize(middleFrame, metrics.MiddleWidth, metrics.MiddleHeight);
        SetSize(downFrame, metrics.DownWidth, metrics.DownHeight);
        SetSize(gridRoot, metrics.GridSize.x, metrics.GridSize.y);
        ArrangeTopFrame(topFrame, metrics.TopWidth, metrics.TopHeight);
        ArrangeThreePartFrame(middleFrame, metrics.MiddleWidth, metrics.MiddleHeight, gridRoot, metrics.GridSize);
        ArrangeThreePartFrame(downFrame, metrics.DownWidth, metrics.DownHeight, null, Vector2.zero);

        if (topAnimRoot != null)
        {
            Vector2 openedTopFrameOffset = new Vector2(0f, topLiftDistance);
            topAnimRoot.anchoredPosition = Vector2.LerpUnclamped(
                closedTopFrameOffset,
                openedTopFrameOffset,
                t);
        }

        if (forceTopSlotAsLastSibling && topSlot != null)
            topSlot.SetAsLastSibling();
        if (forceOpenUiParticleRenderRootOnTop && openUiParticleRenderRoot != null)
            openUiParticleRenderRoot.SetAsLastSibling();

        ForceRebuild(gridRoot);
        ForceRebuild(middleFrame);
        ForceRebuild(topFrame);
        ForceRebuild(downFrame);
        ForceRebuild(chestPanel);
    }

    private LayoutMetrics ResolveLayoutMetrics()
    {
        if (initialLayoutMetrics.HasValue) return initialLayoutMetrics.Value;
        Vector2 gridSize = ResolveGridSize();
        float naturalMiddleWidth = ResolveHorizontalFrameWidth(middleFrame, gridRoot, gridSize.x);
        float middleHeight = ResolveHorizontalFrameHeight(middleFrame, gridRoot, gridSize.y);
        float middleWidth = Mathf.Max(1f, chestWidth, naturalMiddleWidth);
        float naturalTopHeight = ResolveFrameHeight(topSlot, topFrame, fallbackTopHeight);
        float naturalDownHeight = ResolveFrameHeight(downFrame, null, fallbackDownHeight);
        Vector2 resolvedTopSize = ResolveFrameSize(
            overrideTopFrameSize,
            topFrameHeight,
            middleWidth,
            naturalTopHeight);
        Vector2 resolvedDownSize = ResolveFrameSize(
            overrideDownFrameSize,
            downFrameHeight,
            middleWidth,
            naturalDownHeight);
        float width = middleWidth;

        return new LayoutMetrics(
            width,
            resolvedTopSize.x,
            middleWidth,
            resolvedDownSize.x,
            resolvedTopSize.y,
            middleHeight,
            resolvedDownSize.y,
            gridSize);
    }

    private Vector2 ResolveGridSize()
    {
        if (gridRoot == null)
            return Vector2.zero;

        GridLayoutGroup grid = gridRoot.GetComponent<GridLayoutGroup>();
        if (grid == null)
            return new Vector2(ResolveElementWidth(gridRoot), ResolveElementHeight(gridRoot));

        int count = CountLayoutChildren(gridRoot);
        if (count <= 0)
            count = previewSlotCount;

        int columns;
        int rows;
        int constraintCount = Mathf.Max(1, grid.constraintCount);

        switch (grid.constraint)
        {
            case GridLayoutGroup.Constraint.FixedColumnCount:
                columns = constraintCount;
                rows = Mathf.CeilToInt(count / (float)columns);
                break;
            case GridLayoutGroup.Constraint.FixedRowCount:
                rows = constraintCount;
                columns = Mathf.CeilToInt(count / (float)rows);
                break;
            default:
                columns = Mathf.CeilToInt(Mathf.Sqrt(count));
                rows = Mathf.CeilToInt(count / (float)columns);
                break;
        }

        columns = Mathf.Max(1, columns);
        rows = Mathf.Max(1, rows);

        RectOffset padding = grid.padding;
        float width = padding.left + padding.right
            + columns * grid.cellSize.x
            + Mathf.Max(0, columns - 1) * grid.spacing.x;
        float height = padding.top + padding.bottom
            + rows * grid.cellSize.y
            + Mathf.Max(0, rows - 1) * grid.spacing.y;

        return new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
    }

    private static float ResolveHorizontalFrameWidth(RectTransform frame, RectTransform measuredChild, float measuredChildWidth)
    {
        if (frame == null)
            return 0f;

        HorizontalOrVerticalLayoutGroup layout = frame.GetComponent<HorizontalOrVerticalLayoutGroup>();
        RectOffset padding = layout != null ? layout.padding : null;
        float width = padding != null ? padding.left + padding.right : 0f;
        int activeChildCount = 0;

        for (int i = 0; i < frame.childCount; i++)
        {
            RectTransform child = frame.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf || ShouldIgnoreLayoutChild(child))
                continue;

            activeChildCount++;
            width += child == measuredChild ? measuredChildWidth : ResolveElementWidth(child);
        }

        if (layout != null && activeChildCount > 1)
            width += layout.spacing * (activeChildCount - 1);

        return width;
    }

    private static float ResolveHorizontalFrameHeight(RectTransform frame, RectTransform measuredChild, float measuredChildHeight)
    {
        if (frame == null)
            return 0f;

        HorizontalOrVerticalLayoutGroup layout = frame.GetComponent<HorizontalOrVerticalLayoutGroup>();
        RectOffset padding = layout != null ? layout.padding : null;
        float height = padding != null ? padding.top + padding.bottom : 0f;
        // The center grid determines the chest body height. Side decorations stretch
        // to that height; their authored or previous reveal size must not constrain it.
        if (measuredChild != null)
            return Mathf.Max(1f, height + measuredChildHeight);

        float childHeight = 0f;

        for (int i = 0; i < frame.childCount; i++)
        {
            RectTransform child = frame.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf || ShouldIgnoreLayoutChild(child))
                continue;

            float resolvedHeight = ResolveElementHeight(child);
            childHeight = Mathf.Max(childHeight, resolvedHeight);
        }

        return Mathf.Max(1f, height + childHeight);
    }

    private static float ResolveFrameHeight(RectTransform slot, RectTransform frame, float fallback)
    {
        float slotHeight = ResolveElementHeight(slot);
        if (slotHeight > 0f)
            return slotHeight;

        float frameHeight = ResolveHorizontalFrameHeight(frame, null, 0f);
        if (frameHeight > 0f)
            return frameHeight;

        frameHeight = ResolveElementHeight(frame);
        if (frameHeight > 0f)
            return frameHeight;

        return Mathf.Max(1f, fallback);
    }

    private static Vector2 ResolveFrameSize(bool overrideHeight, float heightOverride, float width, float fallbackHeight)
    {
        float height = overrideHeight && heightOverride > 0f ? heightOverride : fallbackHeight;
        return new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
    }

    private static void ArrangeTopFrame(RectTransform frame, float width, float height)
    {
        if (!TryGetThreePartChildren(frame, out RectTransform left, out RectTransform topMiddle, out RectTransform right))
            return;

        float leftWidth = ResolveElementWidth(left);
        float rightWidth = ResolveElementWidth(right);
        float middleWidth = Mathf.Max(0f, width - leftWidth - rightWidth);

        SetLeftAnchored(left, 0f, leftWidth, height);
        SetLeftAnchored(topMiddle, leftWidth, middleWidth, height);
        SetLeftAnchored(right, Mathf.Max(0f, width - rightWidth), rightWidth, height);
        ArrangeEqualWidthChildren(topMiddle, middleWidth, height);
    }

    private static void ArrangeEqualWidthChildren(RectTransform frame, float width, float height)
    {
        if (frame == null)
            return;

        int count = CountLayoutChildren(frame);
        if (count <= 0)
            return;

        float childWidth = Mathf.Max(0f, width / count);
        int arrangedIndex = 0;
        for (int i = 0; i < frame.childCount; i++)
        {
            RectTransform child = frame.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf || ShouldIgnoreLayoutChild(child))
                continue;

            SetLeftAnchored(child, childWidth * arrangedIndex, childWidth, height);
            arrangedIndex++;
        }
    }

    private static void ArrangeThreePartFrame(RectTransform frame, float width, float height, RectTransform fixedCenter, Vector2 fixedCenterSize)
    {
        if (!TryGetThreePartChildren(frame, out RectTransform left, out RectTransform center, out RectTransform right))
            return;

        float leftWidth = ResolveElementWidth(left);
        float rightWidth = ResolveElementWidth(right);
        float centerWidth = center == fixedCenter
            ? fixedCenterSize.x
            : Mathf.Max(0f, width - leftWidth - rightWidth);
        float centerHeight = center == fixedCenter
            ? fixedCenterSize.y
            : height;
        float centerX = ResolveFrameCenterX(width, leftWidth, centerWidth, rightWidth, center == fixedCenter);

        SetLeftAnchored(left, 0f, leftWidth, height);
        SetLeftAnchored(center, centerX, centerWidth, centerHeight);
        SetLeftAnchored(right, Mathf.Max(0f, width - rightWidth), rightWidth, height);
    }

    private static float ResolveFrameCenterX(
        float width,
        float leftWidth,
        float centerWidth,
        float rightWidth,
        bool fixedCenter)
    {
        if (!fixedCenter)
            return leftWidth;

        float naturalWidth = leftWidth + centerWidth + rightWidth;
        if (width <= naturalWidth)
            return leftWidth;

        float maxX = width - rightWidth - centerWidth;
        if (maxX <= leftWidth)
            return leftWidth;

        return Mathf.Clamp((width - centerWidth) * 0.5f, leftWidth, maxX);
    }

    private static bool TryGetThreePartChildren(
        RectTransform frame,
        out RectTransform left,
        out RectTransform center,
        out RectTransform right)
    {
        left = null;
        center = null;
        right = null;

        if (frame == null)
            return false;

        for (int i = 0; i < frame.childCount; i++)
        {
            RectTransform child = frame.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf || ShouldIgnoreLayoutChild(child))
                continue;

            if (left == null)
                left = child;
            else if (center == null)
                center = child;
            else
            {
                right = child;
                return true;
            }
        }

        return false;
    }

    private static bool ShouldIgnoreLayoutChild(RectTransform child)
    {
        if (child == null)
            return false;

        LayoutElement layoutElement = child.GetComponent<LayoutElement>();
        if (layoutElement != null && layoutElement.ignoreLayout)
            return true;

        return child.GetComponent<UIParticleEmitter>() != null;
    }

    private static int CountLayoutChildren(RectTransform root)
    {
        if (root == null)
            return 0;

        int count = 0;
        for (int i = 0; i < root.childCount; i++)
        {
            RectTransform child = root.GetChild(i) as RectTransform;
            if (child != null && child.gameObject.activeSelf && !ShouldIgnoreLayoutChild(child))
                count++;
        }

        return count;
    }

    private static float ResolveElementWidth(RectTransform rect)
    {
        if (rect == null)
            return 0f;

        float preferredWidth = LayoutUtility.GetPreferredWidth(rect);
        // The first-open snapshot is taken under an inactive InventoryRoot.
        // LayoutUtility skips its components, but authored size constraints still
        // apply when the captured frame is subsequently displayed.
        if (!rect.gameObject.activeInHierarchy && rect.TryGetComponent(out LayoutElement layout) && layout.enabled)
            preferredWidth = Mathf.Max(preferredWidth, Mathf.Max(layout.minWidth, layout.preferredWidth));
        if (preferredWidth > 0f)
            return preferredWidth;

        if (rect.rect.width > 0f)
            return rect.rect.width;

        return rect.sizeDelta.x > 0f ? rect.sizeDelta.x : 0f;
    }

    private static float ResolveBoundsX(RectTransform source, RectTransform targetParent, float sourceLocalX)
    {
        if (source == null || targetParent == null)
            return sourceLocalX;

        Vector3 worldPoint = source.TransformPoint(new Vector3(sourceLocalX, source.rect.center.y, 0f));
        return targetParent.InverseTransformPoint(worldPoint).x;
    }

    private static float AnchoredXForRightEdge(
        RectTransform movingRect,
        RectTransform edgeSource,
        RectTransform targetBounds,
        float targetBoundsLocalX,
        float fallbackWidth)
    {
        if (movingRect == null)
            return 0f;

        if (TryResolveEdgeWorldX(edgeSource, useRightEdge: true, out float currentRightEdgeWorldX)
            && TryResolveTargetWorldX(targetBounds, targetBoundsLocalX, out float targetWorldX))
        {
            return ResolveAnchoredXAfterWorldDelta(movingRect, targetWorldX - currentRightEdgeWorldX);
        }

        RectTransform targetParent = movingRect.parent as RectTransform;
        float rightEdgeX = ResolveBoundsX(targetBounds, targetParent, targetBoundsLocalX);

        float pivotX = movingRect.pivot.x;
        return rightEdgeX - (1f - pivotX) * fallbackWidth;
    }

    private static float AnchoredXForLeftEdge(
        RectTransform movingRect,
        RectTransform edgeSource,
        RectTransform targetBounds,
        float targetBoundsLocalX,
        float fallbackWidth)
    {
        if (movingRect == null)
            return 0f;

        if (TryResolveEdgeWorldX(edgeSource, useRightEdge: false, out float currentLeftEdgeWorldX)
            && TryResolveTargetWorldX(targetBounds, targetBoundsLocalX, out float targetWorldX))
        {
            return ResolveAnchoredXAfterWorldDelta(movingRect, targetWorldX - currentLeftEdgeWorldX);
        }

        RectTransform targetParent = movingRect.parent as RectTransform;
        float leftEdgeX = ResolveBoundsX(targetBounds, targetParent, targetBoundsLocalX);

        float pivotX = movingRect.pivot.x;
        return leftEdgeX + pivotX * fallbackWidth;
    }

    private static bool TryResolveEdgeWorldX(RectTransform rect, bool useRightEdge, out float edgeX)
    {
        edgeX = 0f;

        if (rect == null)
            return false;

        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);

        float resolvedEdge = useRightEdge ? float.NegativeInfinity : float.PositiveInfinity;
        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        for (int i = 0; i < corners.Length; i++)
        {
            float worldX = corners[i].x;
            minX = Mathf.Min(minX, worldX);
            maxX = Mathf.Max(maxX, worldX);
            resolvedEdge = useRightEdge
                ? Mathf.Max(resolvedEdge, worldX)
                : Mathf.Min(resolvedEdge, worldX);
        }

        if (!float.IsInfinity(resolvedEdge) && Mathf.Abs(maxX - minX) > 0.01f)
        {
            edgeX = resolvedEdge;
            return true;
        }

        Bounds childBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rect);
        if (childBounds.size.x > 0.01f)
        {
            Vector3 localEdge = new Vector3(useRightEdge ? childBounds.max.x : childBounds.min.x, childBounds.center.y, childBounds.center.z);
            edgeX = rect.TransformPoint(localEdge).x;
            return true;
        }

        return false;
    }

    private static bool TryResolveTargetWorldX(RectTransform targetBounds, float targetBoundsLocalX, out float worldX)
    {
        worldX = 0f;

        if (targetBounds == null)
            return false;

        Vector3 worldPoint = targetBounds.TransformPoint(new Vector3(
            targetBoundsLocalX,
            targetBounds.rect.center.y,
            0f));
        worldX = worldPoint.x;
        return true;
    }

    private static float ResolveAnchoredXAfterWorldDelta(RectTransform movingRect, float deltaWorldX)
    {
        Vector2 previousAnchoredPosition = movingRect.anchoredPosition;
        Vector3 previousWorldPosition = movingRect.position;

        movingRect.position = new Vector3(
            previousWorldPosition.x + deltaWorldX,
            previousWorldPosition.y,
            previousWorldPosition.z);
        float resolvedX = movingRect.anchoredPosition.x;
        movingRect.anchoredPosition = previousAnchoredPosition;
        return resolvedX;
    }

    private static bool TranslatePanelEdgeToWorldX(
        RectTransform movingRect,
        RectTransform edgeSource,
        bool useRightEdge,
        float targetWorldX)
    {
        if (movingRect == null || edgeSource == null)
            return false;

        if (!TryResolveEdgeWorldX(edgeSource, useRightEdge, out float currentWorldX))
            return false;

        TranslateRectWorldX(movingRect, targetWorldX - currentWorldX);
        return true;
    }

    private static void TranslateRectWorldX(RectTransform rect, float deltaWorldX)
    {
        if (rect == null || Mathf.Abs(deltaWorldX) <= 0.0001f)
            return;

        Vector3 position = rect.position;
        rect.position = new Vector3(position.x + deltaWorldX, position.y, position.z);
    }

    private static RectTransform ResolveCollisionBounds(RectTransform movingRect, RectTransform preferredBounds)
    {
        if (IsUsableCollisionBounds(movingRect, preferredBounds) && HasUsableHorizontalBounds(preferredBounds))
            return preferredBounds;

        return movingRect;
    }

    private static bool IsUsableCollisionBounds(RectTransform movingRect, RectTransform preferredBounds)
    {
        if (preferredBounds == null || movingRect == null)
            return false;

        return preferredBounds == movingRect || preferredBounds.IsChildOf(movingRect);
    }

    private static bool HasUsableHorizontalBounds(RectTransform rect)
    {
        if (rect == null)
            return false;

        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;

        for (int i = 0; i < corners.Length; i++)
        {
            minX = Mathf.Min(minX, corners[i].x);
            maxX = Mathf.Max(maxX, corners[i].x);
        }

        if (Mathf.Abs(maxX - minX) > 0.01f)
            return true;

        Bounds childBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rect);
        return childBounds.size.x > 0.01f;
    }

    private static float ResolveElementHeight(RectTransform rect)
    {
        if (rect == null)
            return 0f;

        float preferredHeight = LayoutUtility.GetPreferredHeight(rect);
        if (preferredHeight > 0f)
            return preferredHeight;

        if (rect.rect.height > 0f)
            return rect.rect.height;

        return rect.sizeDelta.y > 0f ? rect.sizeDelta.y : 0f;
    }

    private static void SetStackChild(RectTransform rect, float width, float height, float totalHeight, float yFromTop)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, totalHeight * 0.5f - yFromTop);
        SetSize(rect, width, height);
    }

    private static void SetStretch(RectTransform rect)
    {
        if (rect == null)
            return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static void SetTopStretch(RectTransform rect, float height)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, height);
    }

    private static void SetLeftAnchored(RectTransform rect, float x, float width, float height)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        SetSize(rect, width, height);
    }

    private static void SetSize(RectTransform rect, float width, float height)
    {
        if (rect == null)
            return;

        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0f, width));
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0f, height));
    }

    private void SetChestPanelSize(float width, float height, float openHeight, float? resizePivotY)
    {
        if (chestPanel == null)
            return;

        SetSize(chestPanel, width, height);

        if (!resizePivotY.HasValue)
            return;

        float virtualPivotY = Mathf.Clamp01(resizePivotY.Value);
        float clampedOpenHeight = Mathf.Max(0f, openHeight);
        float clampedHeight = Mathf.Max(0f, height);
        float referenceY = chestPanelOpenPosition.y + (virtualPivotY - chestPanelOpenPivot.y) * clampedOpenHeight;
        Vector2 anchoredPosition = chestPanel.anchoredPosition;
        anchoredPosition.y = referenceY - (virtualPivotY - chestPanel.pivot.y) * clampedHeight;
        chestPanel.anchoredPosition = anchoredPosition;
    }

}
