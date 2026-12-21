using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR;

[DefaultExecutionOrder(-1000)]
public class XRIControllerDataSampler : BaseDataSampler<RawControllerData>
{
    public XRBaseController controller;

    public override RawControllerData SampleCurrentData()
    {
        RawControllerData _rawControllerData = new RawControllerData
        {
            controllerName = controller.name,
            controllerPosition = controller.currentControllerState.position,
            controllerRotation = controller.currentControllerState.rotation,
            isPositionValid = controller.currentControllerState.inputTrackingState.Equals(InputTrackingState.Position) || controller.currentControllerState.inputTrackingState.Equals(InputTrackingState.All),
            isRotationValid = controller.currentControllerState.inputTrackingState.Equals(InputTrackingState.Rotation) || controller.currentControllerState.inputTrackingState.Equals(InputTrackingState.All),
        };
        return _rawControllerData;
    }
}