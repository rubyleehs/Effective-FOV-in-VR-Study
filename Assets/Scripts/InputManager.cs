using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;


// InputManager for inputs that want to be tracked
// though may be better to use it in whatever scripts that need them instead
// and have a logger grab data from many places
[DefaultExecutionOrder(-1000)]
public class InputManager : Singleton<InputManager>
{
    #region Variables
    [SerializeField] private bool isLimitHMDSamplingToFrame = true, isSampleEye = true;
    [SerializeField] private InputActionAsset actionAsset;
    [SerializeField] private BaseDataSampler<RawHMDData> hmdDataSampler;
    [SerializeField] private BaseDataSampler<RawEyeData> eyeDataSampler;
    [SerializeField] private List<BaseDataSampler<RawControllerData>> controllers; //See TrackedPoseControllerDataSampler if multiple types of controllers

    private int lastHMDSamplingFrameCount = 0;
    private RawVRInputData lastRawVRInputData;
    #endregion

    private Quaternion _lastHeadRot;
    private Vector3 _lastEyeDir;
    private int _changedSamplesHead = 0, _changedSamplesEye = 0;

    private void OnEnable()
    {
        if (actionAsset != null) actionAsset.Enable();
    }

    // Sampling Rate is tied to Unity various update cycles but it is SLOWER than the sampling rate of HMD sensors
    // However, this is OK for our use case as we cannot do anything* outside Unity various update cycles anyway
    // *Unity Tracked Pose Driver do by default accept predictions of where the HMDs will be in the future to partially render future frames

    public RawVRInputData SampleCurrentRawVRInputData()
    {

        if (isLimitHMDSamplingToFrame && Time.frameCount == lastHMDSamplingFrameCount)
        {
            ////lastRawHMDData.rawEyeData = eyeDataSampler.SampleCurrentRawEyeData();
            return lastRawVRInputData;
        }
        lastHMDSamplingFrameCount = Time.frameCount;

        RawVRInputData _curRawVRInputData = new RawVRInputData
        {
            timeDataSampled = Time.time,
            realTimeDataSampled = Time.realtimeSinceStartup,

            rawHMDData = hmdDataSampler.SampleCurrentData(),
            rawControllersDatas = SampleCurrentRawControllerData(),
            rawEyeData = isSampleEye ? eyeDataSampler.SampleCurrentData() : new RawEyeData()
        };
        if (_curRawVRInputData.rawEyeData.rightEyeDirection != _lastEyeDir) _changedSamplesEye++;
        if (_curRawVRInputData.rawHMDData.headRotation != _lastHeadRot) _changedSamplesHead++;
        _lastEyeDir = _curRawVRInputData.rawEyeData.rightEyeDirection;

        lastRawVRInputData = _curRawVRInputData;
        return _curRawVRInputData;
    }

    public Dictionary<string, RawControllerData> SampleCurrentRawControllerData()
    {
        Dictionary<string, RawControllerData> rawControllersDatas = new Dictionary<string, RawControllerData>();
        RawControllerData _controllerData;
        for (int i = 0; i < controllers.Count; i++)
        {
            _controllerData = controllers[i].SampleCurrentData();
            rawControllersDatas.Add(_controllerData.controllerName, _controllerData);
        }
        return rawControllersDatas;
    }
}