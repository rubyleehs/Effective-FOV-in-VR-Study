using System.Collections;
using System.Collections.Generic;
using OVR.OpenVR;
using TMPro;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

public enum HMDCursorType
{
    None, Head, Gaze, Combined
}

public class HMDCursors : XRBaseInteractor
{
    [Header("References")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] public Transform headCursor, gazeCursor;
    [SerializeField] public TextMeshProUGUI headTextMesh, gazeTextMesh;
    [SerializeField] private Transform debugCursor;
    [SerializeField] private CoyoteDwellFocusor focusor;
    [SerializeField] private InputActionReference toggleGazeCursorAction, toggleHeadCursorAction;


    [Header("Cursor Behavior")]
    [SerializeField] private LayerMask cursorHitLayerMask;
    [SerializeField] public HMDCursorType primaryCursorType = HMDCursorType.Head;
    [SerializeField] private float gazeCursorHitboxRadius = 0.2095f;    //> Visual size that takes up eye paracentral view of 8deg at 3 meters 
    [SerializeField] private float headCursorHitboxRadius = 0;
    [SerializeField] private float cursorVisualSize = 2f;      //> Head cursor don't need autoaim
    [SerializeField] private float maxCursorDistance = 10f;
    [SerializeField] private bool isHitInsideFaces = false;
    [SerializeField] private bool isDisableGazeCursorWhenGazeLost = false;
    [SerializeField] private bool isFocusingAllowedWhenGazeLost = false;

    public static float debugColorTime;

    private HMDDataManager hMDDataManager;
    private IHoverable currentHoverable;
    private IXRHoverInteractable currentHoverInteractable;

    private RaycastHit headCursorHit, gazeCursorHit, primaryCursorHit;

    public Vector3 headCursorDirection { get; protected set; }
    public Vector3 gazeCursorDirection { get; protected set; }
    public RaycastHit HeadCursorHit { get => headCursorHit; }
    public RaycastHit GazeCursorHit { get => gazeCursorHit; }
    public RaycastHit PrimaryCursorHit { get => primaryCursorHit; }


    protected override void OnEnable()
    {
        //base.OnEnable();

        hMDDataManager = HMDDataManager.GetInstance();
        if (focusor == null) focusor = this.GetComponent<CoyoteDwellFocusor>();
        if (toggleGazeCursorAction != null) toggleGazeCursorAction.action.performed += ctx => SetCursorVisibility(HMDCursorType.Gaze, !gazeCursor.gameObject.activeSelf);
        if (toggleHeadCursorAction != null) toggleHeadCursorAction.action.performed += ctx => SetCursorVisibility(HMDCursorType.Head, !headCursor.gameObject.activeSelf);

    }

    protected override void OnDisable()
    {
        //base.OnDisable();

        if (toggleGazeCursorAction != null) toggleGazeCursorAction.action.performed -= ctx => SetCursorVisibility(HMDCursorType.Gaze, !gazeCursor.gameObject.activeSelf);
        if (toggleHeadCursorAction != null) toggleHeadCursorAction.action.performed -= ctx => SetCursorVisibility(HMDCursorType.Head, !headCursor.gameObject.activeSelf);
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.time <= debugColorTime) gazeCursor.GetComponent<MeshRenderer>().material.color = new Color(1, 0.92f, 0.016f, 0.25f);
        else gazeCursor.GetComponent<MeshRenderer>().material.color = new Color(1, 0, 0, 0.25f);
        UpdateCursors();
    }

    void UpdateCursors()
    {
        VRInputData _curHMDData = hMDDataManager.latestHMDData;
        if (isDisableGazeCursorWhenGazeLost) gazeCursor.gameObject.SetActive(_curHMDData.IsGazeDetected);

        Transform _camTransform = targetCamera.transform;
        headCursorDirection = _camTransform.forward;
        gazeCursorDirection = hMDDataManager.GetEyeHeadTemporalRealignmentOffset() * _camTransform.rotation * hMDDataManager.previousValidGazeData.IdealEyeDirection;

        headCursor.position = _camTransform.position + headCursorDirection * maxCursorDistance;
        gazeCursor.position = _camTransform.position + gazeCursorDirection * maxCursorDistance;
        // rawGazeCursor.position = _camTransform.position + _camTransform.rotation * _curHMDData.GazeDirection * maxCursorDistance;
        // faceGainCursor.position = _camTransform.position + Quaternion.SlerpUnclamped(Quaternion.identity, _camTransform.rotation, faceGain) * Vector3.forward * maxCursorDistance;

        headCursorHit = CalCursorHit(_camTransform.position, headCursor.position, headCursorHitboxRadius);
        gazeCursorHit = CalCursorHit(_camTransform.position, gazeCursor.position, gazeCursorHitboxRadius);

        headCursor.position = headCursorHit.point;
        gazeCursor.position = gazeCursorHit.point;
        headCursor.localScale = VisualAngleToSize(cursorVisualSize, Vector3.Magnitude(_camTransform.position - headCursor.position)) * Vector3.one;
        gazeCursor.localScale = VisualAngleToSize(cursorVisualSize, Vector3.Magnitude(_camTransform.position - gazeCursor.position)) * Vector3.one;

        switch (primaryCursorType)
        {
            case HMDCursorType.Head: primaryCursorHit = headCursorHit; break;
            case HMDCursorType.Gaze: primaryCursorHit = gazeCursorHit; break;
            case HMDCursorType.Combined:
                if (headCursorHit.collider == gazeCursorHit.collider) primaryCursorHit = headCursorHit;
                else primaryCursorHit = new RaycastHit();
                break;
            default: primaryCursorHit = new RaycastHit(); break;
        }

        if (primaryCursorHit.collider == null)
        {

            SetHover(null);
            if (focusor != null) focusor.UpdateTargetedFocusable(null);

            if (currentHoverInteractable != null)
            {
                if (currentHoverInteractable.isHovered) interactionManager.HoverExit(this, currentHoverInteractable);
                currentHoverInteractable = null;
            }
        }
        else
        {
            SetHover(primaryCursorHit.collider.GetComponent<IHoverable>());
            if (focusor != null)
            {
                if (primaryCursorType == HMDCursorType.Gaze && (isFocusingAllowedWhenGazeLost || _curHMDData.IsGazeDetected)) focusor.UpdateTargetedFocusable(primaryCursorHit.collider.GetComponent<IFocusable>());
                else focusor.UpdateTargetedFocusable(null);
            }

            IXRHoverInteractable _currentHoverInteractable = primaryCursorHit.collider.GetComponent<IXRHoverInteractable>();
            if (_currentHoverInteractable != currentHoverInteractable)
            {
                if (currentHoverInteractable != null && currentHoverInteractable.isHovered) interactionManager.HoverExit(this, currentHoverInteractable);
                currentHoverInteractable = _currentHoverInteractable;
                if (currentHoverInteractable != null) interactionManager.HoverEnter(this, currentHoverInteractable);
            }

        }
    }

    RaycastHit CalCursorHit(Vector3 camPosition, Vector3 cursorPosition, float cursorRadius)
    {
        Vector3 _dir = cursorPosition - camPosition;
        float _dist = Vector3.Magnitude(_dir);
        RaycastHit _nearestHit;
        RaycastHit[] _hitsFrom = new RaycastHit[0];
        if (cursorRadius <= 0)
        {
            Physics.Raycast(camPosition, _dir, out _nearestHit, _dist, cursorHitLayerMask);
            if (isHitInsideFaces) _hitsFrom = Physics.RaycastAll(cursorPosition, -_dir, _dist, cursorHitLayerMask);
        }
        else
        {
            Physics.SphereCast(camPosition, cursorRadius, _dir, out _nearestHit, _dist, cursorHitLayerMask);
            if (isHitInsideFaces) _hitsFrom = Physics.SphereCastAll(cursorPosition, cursorRadius, -_dir, _dist, cursorHitLayerMask);
        }

        if (_nearestHit.collider == null)
        {
            _nearestHit.distance = _dist;
            _nearestHit.point = cursorPosition;
        }

        if (isHitInsideFaces)
        {
            float _nearestHitDist = Vector3.Magnitude(camPosition - _nearestHit.point);
            float _hitDist;
            foreach (RaycastHit _hit in _hitsFrom)
            {
                if (_hit.point == Vector3.zero && _hit.distance == 0) continue; // Handle edge case where object starts inside spherecast
                _hitDist = Vector3.Magnitude(camPosition - _hit.point);
                if (_hitDist < _nearestHitDist)
                {
                    _nearestHitDist = _hitDist;
                    _nearestHit = _hit;
                }
            }
        }

        return _nearestHit;
    }

    void SetHover(IHoverable hoverable)
    {
        if (currentHoverable != hoverable)
        {
            currentHoverable?.Unhover();
            hoverable?.Hover();
            currentHoverable = hoverable;
        }
    }

    public void SetPrimaryCursor(HMDCursorType cursorType)
    {
        primaryCursorType = cursorType;
    }

    public void SetCursorVisibility(HMDCursorType cursorType, bool isVisible)
    {
        switch (cursorType)
        {
            case HMDCursorType.Head: if (headCursor != null) headCursor.gameObject.SetActive(isVisible); break;
            case HMDCursorType.Gaze: if (gazeCursor != null) gazeCursor.gameObject.SetActive(isVisible); break;
            default: break;
        }
    }

    public void SetCursorHitboxRadius(HMDCursorType cursorType, float hitboxRadius)
    {
        switch (cursorType)
        {
            case HMDCursorType.Head: headCursorHitboxRadius = hitboxRadius; break;
            case HMDCursorType.Gaze: gazeCursorHitboxRadius = hitboxRadius; break;
            default: break;
        }
    }

    public float VisualAngleToSize(float _visualAngle, float _depth)
    {
        return Mathf.Tan(_visualAngle * Mathf.Deg2Rad) * _depth;
    }

}
