using System.Collections.Generic;
using Unity.VisualScripting;

namespace UnityEngine.XR.Interaction.Toolkit
{
    /// <summary>
    /// Simple Interactable Visual component that demonstrates hover or selection state with outlines.
    /// Uses QuickOutline package by Chris Nolet
    /// </summary>
    [AddComponentMenu("XR/Visual/XR Outline Interactable Visual", 12)]
    [DisallowMultipleComponent]
    public class XROutlineInteractableVisual : MonoBehaviour
    {
        [System.Serializable] public struct OutlineStyle { public Outline.Mode mode; public Color color; public float width; }

        [SerializeField] private OutlineStyle defaultStyle;
        [SerializeField] private OutlineStyle hoveredStyle;
        [SerializeField] private OutlineStyle selectedStyle;

        private IXRInteractable baseInteractable;
        private IXRHoverInteractable hoverInteractable;
        private IXRSelectInteractable selectInteractable;
        private Outline outline;

        protected virtual void Awake()
        {
            outline = this.AddComponent<Outline>();

            baseInteractable = GetComponent<IXRInteractable>();
            if (baseInteractable is Object unityObject && unityObject != null)
            {
                hoverInteractable = baseInteractable as IXRHoverInteractable;
                selectInteractable = baseInteractable as IXRSelectInteractable;

                if (hoverInteractable != null)
                {
                    hoverInteractable.firstHoverEntered.AddListener(OnFirstHoverEntered);
                    hoverInteractable.lastHoverExited.AddListener(OnLastHoverExited);
                }

                if (selectInteractable != null)
                {
                    selectInteractable.firstSelectEntered.AddListener(OnFirstSelectEntered);
                    selectInteractable.lastSelectExited.AddListener(OnLastSelectExited);
                }
            }
            else
                Debug.LogWarning($"Could not find required interactable component on {gameObject} for outline visual." +
                    " Cannot respond to hover or selection.", this);

            UpdateOutlineStyle();
        }

        protected void OnDestroy()
        {
            if (baseInteractable is Object unityObject && unityObject != null)
            {
                if (hoverInteractable != null)
                {
                    hoverInteractable.firstHoverEntered.RemoveListener(OnFirstHoverEntered);
                    hoverInteractable.lastHoverExited.RemoveListener(OnLastHoverExited);
                }

                if (selectInteractable != null)
                {
                    selectInteractable.firstSelectEntered.RemoveListener(OnFirstSelectEntered);
                    selectInteractable.lastSelectExited.RemoveListener(OnLastSelectExited);
                }
            }
        }

        public virtual void SetOutlineStyle(OutlineStyle style)
        {
            outline.OutlineMode = style.mode;
            outline.OutlineColor = style.color;
            outline.OutlineWidth = style.width;
        }

        public virtual void UpdateOutlineStyle()
        {
            if (selectInteractable?.isSelected ?? false) { SetOutlineStyle(selectedStyle); return; }
            if (hoverInteractable?.isHovered ?? false) { SetOutlineStyle(hoveredStyle); return; }
            SetOutlineStyle(defaultStyle);
        }

        void OnFirstHoverEntered(HoverEnterEventArgs args)
        {
            UpdateOutlineStyle();
        }

        void OnLastHoverExited(HoverExitEventArgs args)
        {
            UpdateOutlineStyle();
        }

        void OnFirstSelectEntered(SelectEnterEventArgs args)
        {
            UpdateOutlineStyle();
        }

        void OnLastSelectExited(SelectExitEventArgs args)
        {
            UpdateOutlineStyle();
        }
    }
}
