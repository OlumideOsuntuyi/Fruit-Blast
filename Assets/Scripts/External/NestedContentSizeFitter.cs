using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// An improved ContentSizeFitter that works properly with nested layouts.
/// This component ensures layout updates propagate correctly from child to parent.
/// 
/// Performance fix: OnRectTransformDimensionsChange is guarded by an actual size
/// comparison to break the feedback loop where MarkLayoutForRebuild causes another
/// dimension-change callback even when size hasn't changed. Parent notification is
/// consolidated into LateUpdate to avoid double-marking per frame.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class NestedContentSizeFitter : UIBehaviour, ILayoutSelfController, ILayoutElement
{
    [SerializeField] private FitMode m_HorizontalFit = FitMode.Unconstrained;
    [SerializeField] private FitMode m_VerticalFit = FitMode.Unconstrained;

    public enum FitMode
    {
        Unconstrained,
        MinSize,
        PreferredSize
    }

    private RectTransform m_Rect;
    private DrivenRectTransformTracker m_Tracker;
    private int m_ChildCount = -1;
    private Vector2 m_LastSize = new Vector2(-1f, -1f);

    protected RectTransform rectTransform
    {
        get
        {
            if (m_Rect == null)
                m_Rect = GetComponent<RectTransform>();
            return m_Rect;
        }
    }

    public FitMode horizontalFit
    {
        get { return m_HorizontalFit; }
        set
        {
            if (m_HorizontalFit != value)
            {
                m_HorizontalFit = value;
                SetDirty();
            }
        }
    }

    public FitMode verticalFit
    {
        get { return m_VerticalFit; }
        set
        {
            if (m_VerticalFit != value)
            {
                m_VerticalFit = value;
                SetDirty();
            }
        }
    }

    // ILayoutElement implementation - allows parent layouts to query our size
    public virtual float minWidth { get { return -1; } }
    public virtual float preferredWidth { get { return -1; } }
    public virtual float flexibleWidth { get { return -1; } }
    public virtual float maxWidth { get { return LayoutUtility.DefaultMaxSize; } }
    public virtual float minHeight { get { return -1; } }
    public virtual float preferredHeight { get { return -1; } }
    public virtual float flexibleHeight { get { return -1; } }
    public virtual float maxHeight { get { return LayoutUtility.DefaultMaxSize; } }
    public virtual int layoutPriority { get { return 0; } }

    public virtual void CalculateLayoutInputHorizontal() { }
    public virtual void CalculateLayoutInputVertical() { }

    protected override void OnEnable()
    {
        base.OnEnable();
        m_ChildCount = rectTransform.childCount;
        m_LastSize = rectTransform.rect.size;
        SetDirty();
    }

    protected override void OnDisable()
    {
        m_Tracker.Clear();
        LayoutRebuilder.MarkLayoutForRebuild(rectTransform);
        base.OnDisable();
    }

    protected override void OnRectTransformDimensionsChange()
    {
        // Guard against the feedback loop:
        // MarkLayoutForRebuild → layout pass → rect resized to same value → this fires again.
        // Only propagate if the size has genuinely changed.
        Vector2 currentSize = rectTransform.rect.size;
        if (currentSize == m_LastSize)
            return;

        m_LastSize = currentSize;
        SetDirty();
    }

    protected override void OnDidApplyAnimationProperties()
    {
        SetDirty();
    }

    protected override void OnTransformParentChanged()
    {
        base.OnTransformParentChanged();
        SetDirty();
    }

    private void LateUpdate()
    {
        // Check if child count has changed.
        int currentChildCount = rectTransform.childCount;
        if (currentChildCount != m_ChildCount)
        {
            m_ChildCount = currentChildCount;
            SetDirty();
        }

        // Notify parent if our size changed this frame.
        // This is the single, authoritative place for parent notification —
        // SetLayoutVertical no longer does this to avoid double-marking.
        Vector2 currentSize = rectTransform.rect.size;
        if (m_LastSize != currentSize)
        {
            m_LastSize = currentSize;
            NotifyParentOfSizeChange();
        }
    }

    private void HandleSelfFittingAlongAxis(int axis)
    {
        FitMode fitting = (axis == 0 ? horizontalFit : verticalFit);

        if (fitting == FitMode.Unconstrained)
            return;

        m_Tracker.Add(this, rectTransform,
            (axis == 0 ? DrivenTransformProperties.SizeDeltaX : DrivenTransformProperties.SizeDeltaY));

        float size = fitting == FitMode.MinSize
            ? LayoutUtility.GetMinSize(rectTransform, axis)
            : LayoutUtility.GetPreferredSize(rectTransform, axis);

        rectTransform.SetSizeWithCurrentAnchors((RectTransform.Axis)axis, size);
    }

    public virtual void SetLayoutHorizontal()
    {
        m_Tracker.Clear();
        HandleSelfFittingAlongAxis(0);
    }

    public virtual void SetLayoutVertical()
    {
        HandleSelfFittingAlongAxis(1);
        // Parent notification intentionally removed here.
        // LateUpdate owns this responsibility with a proper size-change guard,
        // preventing the double-mark that previously occurred every frame.
    }

    protected void SetDirty()
    {
        if (!IsActive())
            return;

        LayoutRebuilder.MarkLayoutForRebuild(rectTransform);
    }

    private void NotifyParentOfSizeChange()
    {
        if (!IsActive())
            return;

        Transform current = rectTransform.parent;
        while (current != null)
        {
            RectTransform parentRect = current as RectTransform;
            if (parentRect != null)
            {
                if (parentRect.GetComponent<ILayoutGroup>() != null ||
                    parentRect.GetComponent<ILayoutController>() != null ||
                    parentRect.GetComponent<ContentSizeFitter>() != null ||
                    parentRect.GetComponent<NestedContentSizeFitter>() != null)
                {
                    LayoutRebuilder.MarkLayoutForRebuild(parentRect);
                }
            }
            current = current.parent;
        }
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        SetDirty();
    }
#endif
}