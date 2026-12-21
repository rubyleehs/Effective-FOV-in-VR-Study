using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public interface IFocusable
{
    [System.Serializable] public class FocusedEvent : UnityEngine.Events.UnityEvent { }
    [System.Serializable] public class UnfocusedEvent : UnityEngine.Events.UnityEvent { }

    [System.Serializable]
    public struct IFocusableEvents
    {
        public FocusedEvent OnFocusedTrigger;
        public UnfocusedEvent OnUnfocusedTrigger;
    }

    private static IFocusable currentFocus;
    public static IFocusable CurrentFocus
    {
        get { return currentFocus; }
        set
        {
            if (currentFocus != value)
            {
                if (currentFocus != null) currentFocus.OnUnfocus();
                if (value != null) value.OnFocus();
                currentFocus = value;
            }
        }
    }

    public virtual bool IsFocused()
    {
        return this == CurrentFocus;
    }

    // Ideally, this would be 'protected' in classes that implement this interface
    public abstract void OnFocus();
    public abstract void OnUnfocus();


}
