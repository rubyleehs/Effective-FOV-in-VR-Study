public interface IHoverable
{
    [System.Serializable] public class HoveredEvent : UnityEngine.Events.UnityEvent { }
    [System.Serializable] public class UnhoveredEvent : UnityEngine.Events.UnityEvent { }
    [System.Serializable]
    public struct IHoverableEvents
    {
        public HoveredEvent OnHoveredTrigger;
        public UnhoveredEvent OnUnhoveredTrigger;
    }


    // Multiple items hovered over allowed (eg, overlapping), use IFocusable if only 1 allowed.
    bool IsHovered { get; }
    public abstract void Hover();
    public abstract void Unhover();
}
