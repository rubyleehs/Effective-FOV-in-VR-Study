using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AlwaysFaceTowards : MonoBehaviour
{
    public Vector3 directionThatFaces;

    public Transform targetToFace;

    private void OnEnable()
    {
        if (targetToFace == null) targetToFace = Camera.main.transform;
        Application.onBeforeRender += OnBeforeRender;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
    }

    void Update() { DoUpdate(); }
    void LateUpdate() { DoUpdate(); }
    void FixedUpdate() { DoUpdate(); }
    void OnBeforeRender() { DoUpdate(); }

    void DoUpdate()
    {
        Vector3 _delta = targetToFace.position - transform.position;
        Vector3 _projectedForward = Vector3.ProjectOnPlane(directionThatFaces, _delta).normalized;
        if (_projectedForward == Vector3.zero) _projectedForward = Vector3.forward;
        transform.rotation = Quaternion.LookRotation(_projectedForward, _delta);
    }
}
