using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-1000)]
public class HMDDataManager : Singleton<HMDDataManager>
{
    // TODO: Refactor this file to be modular. See how InputManager was refactored into samplers?.
    // The idea behind this file is to be a middle layer beween InputManager and everything else
    // Performing data processing/filtering/analysis, but argubly, it be nicer if the filtering and analysis were a add-on module


    /// <summary> See <c>UnityEngine.XR.InputTrackingState</c>. </summary>
    [System.Serializable, System.Flags]
    private enum ControllersLastValidStateCondition : uint { None = 0u, PositionTrackingValid = 1u, RotationTrackingValid = 2u };

    #region Variables
    [Header("General")]
    [SerializeField] private bool isShowGazeWarnings;
    [SerializeField] private int hMDDataHistoryMaxCount = 200;
    [SerializeField] private float coyeteMaintainGazeStatsWhenLostDuration = 0.5f;
    [SerializeField] private bool isPauseGazeStatsWhenGazeLost = true;
    [SerializeField] private bool isUseEyeHeadTemporalRealignment = true;
    [SerializeField] private int eyeHeadTemporalRealignmentFrameCount = 8; //> Mata Quest Pro Eye filtering is returning a delayed local eye! :/
    [SerializeField] private ControllersLastValidStateCondition controllersLastValidStateCondition;
    ////[SerializeField] private int movingStatsWindowSize = 200;

    [Header("One Euro Filter")]
    [SerializeField] private bool isUseOneEuroFilter;
    [SerializeField] private OneEuroFilterParameters oneEuroFilterParameters;

    [Header("Eye Strain Calculator")]
    [SerializeField] public BaseEyeStrainCalculator eyeStrainCalculator;

    [Header("Online Saccade Detection")]
    // See:
    // https://github.com/richardschweitzer/OnlineSaccadeDetection/blob/master/python/online_sac_detect_module.p
    // https://link.springer.com/article/10.3758/s13428-019-01304-3
    [SerializeField] private bool isTrackSaccades;
    [SerializeField] private bool isOSDUseOneEuroFilter;
    [SerializeField] private float osdFacadeWallDistance = 1.8f;
    [SerializeField] private OSDParameters oSDParameters;

    // Practically raw data from HMD
    private List<VRInputData> hMDDataHistory;
    private OnlineSaccadeDetection onlineSaccadeDetection;
    private OneEuroFilter<Vector3> eyeDirectionFilter;
    private InputManager imi;
    private int numHMDSamplesRecorded;

    public VRInputData latestHMDData { get; protected set; }
    public VRInputData previousValidGazeData { get; protected set; }
    public VRInputData previousSaccadeDetectionGazeData { get; protected set; }
    public VRInputData previousSaccadeOnsetGazeData { get; protected set; }

    public Dictionary<string, VRInputData> previousValidControllerData { get; protected set; }

    public Dictionary<string, Quaternion> controllerDefaultRotation { get; protected set; }

    [HideInInspector] public delegate void HMDDataUpdateAction();
    [HideInInspector] public event HMDDataUpdateAction OnHMDDataUpdate;

    private PitchYawRollTracker headPitchYawRowTracker;

    #endregion

    #region Setup Related Functions

    private void OnEnable()
    {
        if (hMDDataHistory == null)
        {
            hMDDataHistory = new List<VRInputData>();
            numHMDSamplesRecorded = 0;
        }

        previousValidControllerData ??= new Dictionary<string, VRInputData>();
        controllerDefaultRotation ??= new Dictionary<string, Quaternion>();
        headPitchYawRowTracker ??= new PitchYawRollTracker();

        imi = InputManager.GetInstance();


        onlineSaccadeDetection = new OnlineSaccadeDetection(oSDParameters);
        eyeDirectionFilter = new OneEuroFilter<Vector3>(oneEuroFilterParameters);

        ////gazeDistances = new MovingWindowStatTracker(movingStatsWindowSize);
        ////gazeSpeeds = new MovingWindowStatTracker(movingStatsWindowSize);
        ////gazeAccelerations = new MovingWindowStatTracker(movingStatsWindowSize);
        Application.onBeforeRender += OnBeforeRender;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= OnBeforeRender;
    }

    #endregion

    #region PerformUpdate() Forwarders 

    [BeforeRenderOrder(-30001)]
    private void OnBeforeRender()
    {
        PerformUpdate();
    }

    private void FixedUpdate()
    {
        PerformUpdate();
    }

    private void Update()
    {
        PerformUpdate();
    }

    // Tracked Pose Driver do not include fixed update, but placebo I feel this helps.
    private void LateUpdate()
    {
        PerformUpdate();
    }

    #endregion

    void PerformUpdate()
    {
        AddToHMDDataHistory(imi.SampleCurrentRawVRInputData());
        OnHMDDataUpdate?.Invoke();
    }

    //kluge to track torso via a weirdly rotated controller.
    public void Reanchor()
    {
        foreach (KeyValuePair<string, RawControllerData> _kvp in latestHMDData.rawVRInputData.rawControllersDatas)
        {
            controllerDefaultRotation[_kvp.Key] = _kvp.Value.controllerRotation;
        }
    }
    //kluge to track torso via a weirdly rotated controller.
    private Quaternion GetControllerDefaultRotation(string controllerName)
    {
        if (!controllerDefaultRotation.ContainsKey(controllerName)) return Quaternion.identity;
        else return controllerDefaultRotation[controllerName];
    }

    private void AddToHMDDataHistory(RawVRInputData newRawData)
    {
        VRInputData _curData = new VRInputData();
        _curData.rawVRInputData = newRawData;

        VRInputData _prevData = latestHMDData;
        float _timeElpased = _curData.rawVRInputData.timeDataSampled - _prevData.rawVRInputData.timeDataSampled;
        if (_timeElpased <= 0) return;

        //float _gazeDistance = _curData.EyeAngularDistanceFromCenter() - _prevData.EyeAngularDistanceFromCenter();
        _curData.filteredEyeDirection = isUseOneEuroFilter ? eyeDirectionFilter.Filter<Vector3>(_curData.IdealEyeDirection) : _curData.IdealEyeDirection;
        _curData.filteredEyeAnglesAroundAxis = Vector3.forward.AnglesAroundAxis(_curData.filteredEyeDirection, isReturnDegrees: true);

        //_curData.headTotalAnglesAroundAxis = _prevData.headTotalAnglesAroundAxis + ExtensionMethods.PitchYawRollDelta(_prevData.HeadRotation, _curData.HeadRotation, isUseGimbal: false);
        _curData.headTotalAnglesAroundAxis = ExtensionMethods.CalTotalPitchYawRoll(_prevData.headTotalAnglesAroundAxis, _curData.HeadRotation, isUseGimbal: true);
        //Debug.Log($"current: {_curData.headTotalAnglesAroundAxis} | delta:{_curData.headTotalAnglesAroundAxis - _prevData.headTotalAnglesAroundAxis} | abs: {_curData.HeadRotation.PitchYawRoll()}");
        _curData.controllerTotalAnglesAroundAxis = (_prevData.controllerTotalAnglesAroundAxis != null) ? new Dictionary<string, Vector3>(_prevData.controllerTotalAnglesAroundAxis) : new Dictionary<string, Vector3>();

        foreach (KeyValuePair<string, RawControllerData> _kvp in _curData.rawVRInputData.rawControllersDatas)
        {
            // if not valid, no need to update prevValid and just use old controllerTotalAnglesAroundAxis
            if (!IsControllerDataValid(_kvp.Value)) continue;

            _curData.controllerTotalAnglesAroundAxis[_kvp.Key] = Vector3.zero;
            if (_prevData.controllerTotalAnglesAroundAxis != null && _prevData.controllerTotalAnglesAroundAxis.ContainsKey(_kvp.Key))
            {
                _curData.controllerTotalAnglesAroundAxis[_kvp.Key] = ExtensionMethods.CalTotalPitchYawRoll(_prevData.controllerTotalAnglesAroundAxis[_kvp.Key], _curData.GetControllerData(_kvp.Key).controllerRotation * Quaternion.Inverse(GetControllerDefaultRotation(_kvp.Key)), isUseGimbal: false);
                //Debug.Log($"{_kvp.Key} : {_curData.controllerTotalAnglesAroundAxis[_kvp.Key]} | default: {GetControllerDefaultRotation(_kvp.Key)} | rot: {_curData.GetControllerData(_kvp.Key).controllerRotation}");
            }

            previousValidControllerData[_kvp.Key] = _curData;
        }

        #region Manipulate values during coyote gaze or gaze lost
        //bool isCoyoteGazeLost = false;
        if (!_curData.IsGazeDetected)
        {
            if (_curData.TimeDataSampled - previousValidGazeData.TimeDataSampled <= coyeteMaintainGazeStatsWhenLostDuration)
            {
                if (isShowGazeWarnings) Debug.LogWarning("Coyote started! " + (Time.time - previousValidGazeData.TimeDataSampled) + " | " + Time.deltaTime);
                // If gaze was recently lost, assume it was the same as the last time gaze was detected
                ////_gazeDistance = gazeDistances.lastElementAdded;
                _curData.filteredEyeDirection = eyeDirectionFilter.Filter<Vector3>(previousValidGazeData.IdealEyeDirection);
            }
            else
            {
                if (isShowGazeWarnings) Debug.LogWarning("Gaze Lost!");
                //if gaze was lost some time ago, either pause gaze statistics or assume user is gazing straight.
                //isCoyoteGazeLost = true;
                if (!isPauseGazeStatsWhenGazeLost)
                {
                    //_gazeDistance = 0;
                    _curData.filteredEyeDirection = eyeDirectionFilter.Filter<Vector3>(Vector3.forward);
                }
            }
        }

        ////if (!(isCoyoteGazeLost && isPauseGazeStatsWhenGazeLost))
        ////{
        ////    float _gazeSpeed = (_gazeDistance - gazeDistances.lastElementAdded) / _timeElpased;
        ////    float _gazeAcceleration = (_gazeSpeed - gazeSpeeds.lastElementAdded) / _timeElpased;
        ////    gazeDistances.Enqueue(_gazeDistance);
        ////    gazeSpeeds.Enqueue(_gazeSpeed);
        ////    gazeAccelerations.Enqueue(_gazeAcceleration);
        ////}
        #endregion

        // Re-assign prevValidGazeData if current data have gaze
        if (_curData.IsGazeDetected) previousValidGazeData = _curData;

        if (isTrackSaccades)
        {
            //4800 is approximately number of pixels per meter in original experiment
            Vector3 _osdEyeDirection = isOSDUseOneEuroFilter ? previousValidGazeData.filteredEyeDirection : previousValidGazeData.IdealEyeDirection;
            Vector3 _osdPointOnFacade = 4800 * osdFacadeWallDistance * _osdEyeDirection / _osdEyeDirection.z;
            onlineSaccadeDetection.AddData(_osdPointOnFacade.x, _osdPointOnFacade.y, _curData.RealTimeDataSampled * 1000);
            _curData.osdResults = onlineSaccadeDetection.RunDetection();
            if (_curData.osdResults.resultsType == OSDResultsType.PositiveDetection)
            {
                //HMDCursors.debugColorTime = Time.time + 0.5f;

                if (_curData.osdResults.saccadeOnsetTime > previousSaccadeDetectionGazeData.osdResults.saccadeOnsetTime)
                {
                    // If current saccade detection was NOT a continuation of the previous saccade detection, also update previousSaccadeOnsetGazeData
                    int _index = Mathf.Max(0, previousSaccadeOnsetGazeData.hmdRecordIndex - Mathf.Max(0, numHMDSamplesRecorded - hMDDataHistory.Count));
                    for (; _index < hMDDataHistory.Count - 1; _index++)
                    {
                        if (hMDDataHistory[_index + 1].RealTimeDataSampled > _curData.osdResults.saccadeOnsetTime) break;
                    }
                    previousSaccadeOnsetGazeData = hMDDataHistory[_index];

                }
                previousSaccadeDetectionGazeData = _curData;
            }
        }

        // Add currentData to history list
        _curData.hmdRecordIndex = numHMDSamplesRecorded;
        numHMDSamplesRecorded += 1;
        latestHMDData = _curData;

        hMDDataHistory.Add(_curData);
        if (hMDDataHistory.Count > hMDDataHistoryMaxCount) hMDDataHistory.RemoveAt(0);
    }

    private bool IsControllerDataValid(RawControllerData controllerData)
    {
        return controllersLastValidStateCondition == ControllersLastValidStateCondition.None
        || (controllerData.isPositionValid && controllerData.isRotationValid)
        || (controllersLastValidStateCondition.HasFlag(ControllersLastValidStateCondition.PositionTrackingValid) && controllerData.isPositionValid)
        || (controllersLastValidStateCondition.HasFlag(ControllersLastValidStateCondition.RotationTrackingValid) && controllerData.isRotationValid);
    }




    public Quaternion GetEyeHeadTemporalRealignmentOffset()
    {
        return isUseEyeHeadTemporalRealignment ? Quaternion.FromToRotation(GetLatestHMDData().HeadDirection, GetLatestHMDData(eyeHeadTemporalRealignmentFrameCount).HeadDirection) : Quaternion.identity;
    }

    #region HMDData History Getters
    public VRInputData GetLatestHMDData(int rewindAmount = 0)
    {
        return (hMDDataHistory.Count > rewindAmount ? hMDDataHistory[hMDDataHistory.Count - rewindAmount - 1] : new VRInputData());
    }

    public List<VRInputData> GetLatestHMDDatas(int n, int rewindAmount = 0)
    {
        List<VRInputData> _datas = new List<VRInputData>(n);
        int _numOfValidSamples = Mathf.Min(n, hMDDataHistory.Count);
        _datas.AddRange(Enumerable.Repeat(new VRInputData(), n - _numOfValidSamples));
        _datas.AddRange(hMDDataHistory.GetRange(Mathf.Max(0, hMDDataHistory.Count - rewindAmount - n), _numOfValidSamples));
        return _datas;
    }

    public VRInputData GetHMDDataByRecordNumber(int hmdRecordIndex)
    {
        if (hmdRecordIndex < 0)
        {
            Debug.LogWarning("hmdRecordNumber cannot be < 0! Was asked for #" + hmdRecordIndex + ". Returning new HMDData");
            return new VRInputData();
        }
        if (hmdRecordIndex > numHMDSamplesRecorded)
        {
            Debug.LogWarning("hmdRecordNumber does not exist YET! Was asked for #" + hmdRecordIndex + " when the latest record is #" + numHMDSamplesRecorded);
            return new VRInputData();
        }

        int _startIndex = Mathf.Max(0, numHMDSamplesRecorded - hMDDataHistory.Count);

        if (hmdRecordIndex < _startIndex)
        {
            Debug.LogWarning("hmdRecordNumber given was too old and have been discarded. Increase hMDDataHistoryMaxCount to keep older records. Was asked for #" + hmdRecordIndex + " when earliest stored record is #" + _startIndex);
            return new VRInputData();
        }
        //Debug.Log(hmdRecordIndex + "|" + hMDDataHistory[hmdRecordIndex - _startIndex].hmdRecordIndex);
        return hMDDataHistory[hmdRecordIndex - _startIndex];
    }
    #endregion
}