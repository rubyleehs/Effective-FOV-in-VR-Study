using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public partial class XRButtonInteractable : XRBaseInteractable
{
    [System.Serializable] public struct ButtonStyle { public Color color; public Vector3 position; }

    [Header("Button Configuration")]
    [SerializeField] private bool isBreakSelectionOnHoverExit;
    [SerializeField] private bool isBaseStyleModUseMaterial, isBaseStyleModUsePosition;
    [SerializeField] public ButtonStyle baseStyleMod, hoveredStyleMod, selectedStyleMod, disabledStyleMod;

    //no need override - logic should go into things using this button (eg. like normal unity ui buttons)
    //[SerializeField] private bool isOverrideColor, isOverridePosition;
    //[SerializeField] private ButtonStyle overrideStyle;
    private MeshRenderer meshRenderer;

    protected override void Awake()
    {
        base.Awake();
        meshRenderer = colliders[0].GetComponent<MeshRenderer>();
        if (meshRenderer == null) this.GetComponent<MeshRenderer>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        baseStyleMod = new ButtonStyle
        {
            color = isBaseStyleModUseMaterial ? meshRenderer.material.color : baseStyleMod.color,
            position = isBaseStyleModUsePosition ? this.transform.localPosition : baseStyleMod.position,
        };

        UpdateStyle();
    }
    void Update()
    {
        //UpdateStyle();
    }
    public virtual void UpdateStyle()
    {
        ApplyStyleMods(GetStyleMods());
    }

    protected virtual List<ButtonStyle> GetStyleMods()
    {
        List<ButtonStyle> _styleMods = new List<ButtonStyle>();

        if (!this.isActiveAndEnabled) _styleMods.Add(disabledStyleMod);
        if (isSelected) _styleMods.Add(selectedStyleMod);
        if (isHovered) _styleMods.Add(hoveredStyleMod);

        return _styleMods;
    }

    protected virtual void ApplyStyleMods(List<ButtonStyle> styleMods)
    {
        // TODO: I dont know enough about color. Prob make this better
        styleMods.Add(baseStyleMod);
        Color _colorResult = new Color();
        //float _colorAlpha = 0;
        Vector3 _positionResults = Vector3.zero;

        for (int i = 0; i < styleMods.Count; i++)
        {
            _colorResult += styleMods[i].color;// * styleMods[i].color.a;
            //_colorAlpha += styleMods[i].color.a;
            _positionResults += styleMods[i].position;
        }

        //_colorResult /= styleMods.Count;
        //_colorResult.a = _colorAlpha / styleMods.Count;

        SetColor(_colorResult);
        SetPosition(_positionResults);
    }

    /// <summary>
    /// NOT MADE TO BE FULLY GENERALIZABLE!
    /// This sets the current color of the button by changing the _Color parameter in the first material found in the renderer.
    /// </summary>
    public virtual void SetColor(Color color)
    {
        if (meshRenderer == null) return;
        meshRenderer.material.SetColor("_Color", color);
    }

    public virtual void SetPosition(Vector3 position)
    {
        this.transform.localPosition = position;
    }

    #region XR Events

    /// <inheritdoc />
    protected override void OnHoverEntering(HoverEnterEventArgs args)
    {
        base.OnHoverEntering(args);
        UpdateStyle();
    }

    /// <inheritdoc />
    protected override void OnHoverExiting(HoverExitEventArgs args)
    {
        base.OnHoverExiting(args);
        if (isBreakSelectionOnHoverExit && isSelected) args.manager.SelectCancel((IXRSelectInteractor)args.interactorObject, this);
        UpdateStyle();
    }

    /// <inheritdoc />
    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        base.OnSelectEntering(args);
        UpdateStyle();
    }

    /// <inheritdoc />
    protected override void OnSelectExiting(SelectExitEventArgs args)
    {
        base.OnSelectExiting(args);
        UpdateStyle();
    }


    #endregion
}
