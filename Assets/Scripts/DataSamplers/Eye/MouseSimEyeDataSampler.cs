using UnityEngine;
using UnityEngine.InputSystem;
using ViveSR.anipal.Eye;

[DefaultExecutionOrder(-1000)]
public class MouseSimEyeDataSampler : BaseDataSampler<RawEyeData>
{
    public override RawEyeData SampleCurrentData()
    {
        Vector2 _mousePos = Input.mousePosition;
        Quaternion _fauxGazeRotation = Quaternion.identity;

        // If mouse outside screen by some amount, associate it with gaze lost.
        // Current setup tracks mouse outside screen coz vr vew may be larger than what is seen on screen.
        if (_mousePos.x < -Screen.width || _mousePos.y < -Screen.height || _mousePos.x > 2 * Screen.width || _mousePos.y > 2 * Screen.height) _fauxGazeRotation = Quaternion.identity;
        else
        {
            Vector3 _cal = 2 * new Vector3(Input.mousePosition.x / Screen.width - 0.5f, Input.mousePosition.y / Screen.height - 0.5f);
            //if (_cal.sqrMagnitude > 1) _cal = _cal.normalized;
            _cal.z = 1;
            _fauxGazeRotation = Quaternion.LookRotation(_cal, Vector3.up);
        }

        RawEyeData _rawEyeData = new RawEyeData
        {
            isCombinedEyeDataValid = true,
            combinedEyeDirection = _fauxGazeRotation * Vector3.forward,
        };
        return _rawEyeData;
    }
}