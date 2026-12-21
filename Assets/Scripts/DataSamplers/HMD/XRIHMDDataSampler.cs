using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;

[DefaultExecutionOrder(-1000)]
public class XRIHMDDataSampler : BaseDataSampler<RawHMDData>
{
    public XRBaseController headCenterController, headFrontController;

    public override RawHMDData SampleCurrentData()
    {
        RawHMDData _rawControllerData = new RawHMDData
        {
            headPosition = headCenterController.currentControllerState.position,
            headRotation = headCenterController.currentControllerState.rotation,

            frontPosition = headFrontController.currentControllerState.position,
            frontRotation = headFrontController.currentControllerState.rotation,
        };
        return _rawControllerData;
    }
}