using UnityEngine;
using ViveSR.anipal.Eye;

[DefaultExecutionOrder(-1000)]
public class SRanipalEyeDataSampler : BaseDataSampler<RawEyeData>
{
    private EyeData eyeData_v1;
    private EyeData_v2 eyeData_v2;

    private void OnEnable()
    {
        eyeData_v1 = new EyeData();
        eyeData_v2 = new EyeData_v2();
    }

    public override RawEyeData SampleCurrentData()
    {
        if (SRanipal_Eye_Framework.Instance == null || !SRanipal_Eye_Framework.Instance.EnableEye)
        {
            Debug.LogWarning("SRanipal_Eye_Framework EnableEye not enabled! Unable to get Eye Data!");
            return new RawEyeData();
        }

        RawEyeData _rawEyeData = new RawEyeData();
        if (SRanipal_Eye_Framework.Instance.EnableEyeVersion == SRanipal_Eye_Framework.SupportedEyeVersion.version1)
        {
            SRanipal_Eye_API.GetEyeData(ref eyeData_v1);
            _rawEyeData.isCombinedEyeDataValid = SRanipal_Eye.GetGazeRay(GazeIndex.COMBINE, out _rawEyeData.combinedEyePosition, out _rawEyeData.combinedEyeDirection, eyeData_v1);
            _rawEyeData.isLeftEyeDataValid = SRanipal_Eye.GetGazeRay(GazeIndex.LEFT, out _rawEyeData.leftEyePosition, out _rawEyeData.leftEyeDirection, eyeData_v1);
            _rawEyeData.isRightEyeDataValid = SRanipal_Eye.GetGazeRay(GazeIndex.RIGHT, out _rawEyeData.rightEyePosition, out _rawEyeData.rightEyeDirection, eyeData_v1);
        }
        else if (SRanipal_Eye_Framework.Instance.EnableEyeVersion == SRanipal_Eye_Framework.SupportedEyeVersion.version2)
        {
            SRanipal_Eye_API.GetEyeData_v2(ref eyeData_v2);
            _rawEyeData.isCombinedEyeDataValid = SRanipal_Eye_v2.GetGazeRay(GazeIndex.COMBINE, out _rawEyeData.combinedEyePosition, out _rawEyeData.combinedEyeDirection, eyeData_v2);
            _rawEyeData.isLeftEyeDataValid = SRanipal_Eye_v2.GetGazeRay(GazeIndex.LEFT, out _rawEyeData.leftEyePosition, out _rawEyeData.leftEyeDirection, eyeData_v2);
            _rawEyeData.isRightEyeDataValid = SRanipal_Eye_v2.GetGazeRay(GazeIndex.RIGHT, out _rawEyeData.rightEyePosition, out _rawEyeData.rightEyeDirection, eyeData_v2);
        }
        return _rawEyeData;
    }
}