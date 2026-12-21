using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>

/// </summary>
public class PsyFOVStudyRunner : BaseStudyRunner
{
    public enum SweepDirection { Inward = -1, Outward = 1, Manual = 0 };
    public enum ForceGaze { None, Central, NonCentral };
    public enum TrialStatus { NotStarted, Ongoing, Success, Timeout, FailFixation, RetroactiveFailFixation, SuspectedSpam };

    public struct PsyFOVTrialSpec
    {
        public int trialSet;
        public float bearing;
        public SweepDirection sweepDirection;
        public ForceGaze forceGazeMode;

        public TrialStatus status;

        public float timeStarted, timeEnded;
        public float endingSweepAngle, endingEyeEccentricity;

        public PsyFOVTrialSpec(int trialSet, float bearing, SweepDirection sweepDirection, ForceGaze forceGazeMode)
        {
            this.trialSet = trialSet;
            this.bearing = bearing;
            this.sweepDirection = sweepDirection;
            this.forceGazeMode = forceGazeMode;
            this.status = TrialStatus.NotStarted;

            timeStarted = -1;
            timeEnded = -1;
            endingSweepAngle = -1;
            endingEyeEccentricity = -1;
        }

        public PsyFOVTrialSpec GetFreshTrialSpec()
        {
            return new PsyFOVTrialSpec(trialSet, bearing, sweepDirection, forceGazeMode);
        }

        public override string ToString()
        {
            return $"(Set: {trialSet} | Bearing: {bearing} | Sweep Direction: {sweepDirection} | isForceCenterFixation: {forceGazeMode} | Status: {status})";
        }
    }

    public bool isStartStudy;

    [CollapsibleGroup("References", subgroupOrder = 100)]
    [SerializeField] protected Transform xrRig;
    [SerializeField] protected HMDCursors hMDCursors;
    [SerializeField] protected GameObject targetGO;
    [SerializeField] protected Transform targetParent;
    [SerializeField] protected List<InputActionReference> confirmationInputActions;
    [SerializeField] protected InputActionReference joystickInput;
    [SerializeField] protected TextMeshProUGUI studyTextMesh, statusTextMesh;
    [SerializeField] protected Transform indicatorArrow, innerEccentricityCylinderIndicator;
    [SerializeField] protected QuestionnaireRunner questionnaireRunner;

    [SerializeField] private List<Transform> withCentralFixationStuff, nonCentralFixationStuff;
    [EndCollapsibleGroup]

    [CollapsibleGroup("Study Parameters", subgroupOrder = 110)]
    [SerializeField] private List<SweepDirection> studySweepDirections;
    [SerializeField] private int trialsPerBearing = 3;
    [SerializeField] private List<float> bearingsToTest = new List<float> { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
    [SerializeField] private List<Transform> bearingsIndicator = new List<Transform>();
    [SerializeField] private float sweepAngularSpeed = 4f, manualSweepAngularSpeed = 10f;
    [SerializeField] private float targetDepth = 5f, targetVisualAngle = 2f;
    [SerializeField] private float startEccentricityInside = 30f, startEccentricityOutside = 90f;
    [SerializeField] private float minEccentricity = 20f, maxEccentricity = 100f;
    [SerializeField] private Color targetBaseColor;
    [EndCollapsibleGroup]

    [CollapsibleGroup("Study Fixations Parameters", subgroupOrder = 130)]
    //[SerializeField] private bool isForceCenterFixation;
    [SerializeField] private ForceGaze forceGazeMode;
    [SerializeField] private float maxEccentricityAllowed, minEccentricityAllowed, fixationCoyoteDuration;
    [SerializeField] private float rectroactiveFailPreviousTrialTimeTreshold;
    [EndCollapsibleGroup]

    [CollapsibleGroup("Data Logging", groupOrder = 1000, subgroupOrder = -1)]
    [SerializeField] private bool forceEnableLogDataOnStudyStart;
    [EndCollapsibleGroup]

    private HMDDataManager hMDDataManager;
    private List<PsyFOVTrialSpec> trialsToDo = new List<PsyFOVTrialSpec>();
    private Dictionary<float, Transform> bearingIndicatorDict = new Dictionary<float, Transform>();
    private Transform visualIndicator;

    private List<PsyFOVTrialSpec> elapsedTrials = new List<PsyFOVTrialSpec>();
    private PsyFOVTrialSpec currentTrial;
    private float currentSweepAngle;

    private void Awake()
    {
        hMDDataManager = HMDDataManager.GetInstance();
    }

    protected virtual void Update()
    {
        if (studyCoroutine == null)
        {
            if (isStartStudy)
            {
                isStartStudy = false;
                if (forceEnableLogDataOnStudyStart) isLogData = true;
                StartStudy();
            }
        }

        //kluge because stupid controllers can disconnect and reconnect and enable ray again. argubly should assign an event to it but lazy.

        //Debug.Log($"{leftControllerRayInteractor != null} + {rightControllerRayInteractor != null}");
        // leftControllerRayInteractor = leftController.GetComponentInChildren<XRRayInteractor>(true);
        // rightControllerRayInteractor = rightController.GetComponentInChildren<XRRayInteractor>(true);
        // if (selectionCursor != SelectionCursor.LeftController && leftControllerRayInteractor != null) leftControllerRayInteractor.gameObject.SetActive(false);
        // if (selectionCursor != SelectionCursor.RightController && rightControllerRayInteractor != null) rightControllerRayInteractor.gameObject.SetActive(false);
    }


    protected override void SetupStudy(params object[] studyParams)
    {
        trialsToDo = GenerateFOVTrialSpecs(bearingsToTest, trialsPerBearing);
        visualIndicator = Instantiate(targetGO, targetParent).transform;
        visualIndicator.localPosition = Vector3.forward * targetDepth;
        visualIndicator.localScale = Vector3.one * Mathf.Tan(targetVisualAngle * 0.5f * Mathf.Deg2Rad) * targetDepth;

        float _cylinderRadius = Vector3.Dot(innerEccentricityCylinderIndicator.position - Camera.main.transform.position, Camera.main.transform.forward) * Mathf.Tan(startEccentricityInside * Mathf.Deg2Rad);
        innerEccentricityCylinderIndicator.localScale = new Vector3(_cylinderRadius * 2f, 0.08f, _cylinderRadius * 2f);

        if (bearingsToTest.Count != bearingsIndicator.Count)
            Debug.LogError("Indicator count mismatch with bearings!");
        bearingIndicatorDict.Clear();

        for (int i = 0; i < bearingsToTest.Count; i++)
        {
            bearingIndicatorDict[bearingsToTest[i]] = bearingsIndicator[i];
        }

        for (int i = 0; i < withCentralFixationStuff.Count; i++)
        {
            withCentralFixationStuff[i].gameObject.SetActive(forceGazeMode == ForceGaze.Central);
        }
        for (int i = 0; i < nonCentralFixationStuff.Count; i++)
        {
            nonCentralFixationStuff[i].gameObject.SetActive(forceGazeMode == ForceGaze.NonCentral);
        }

        hMDCursors.SetCursorVisibility(HMDCursorType.Gaze, false);
        hMDCursors.SetCursorVisibility(HMDCursorType.Head, false);

        XRButtonInteractable _selectionTarget = visualIndicator.GetComponent<XRButtonInteractable>();
        _selectionTarget.baseStyleMod.color = targetBaseColor;
        _selectionTarget.UpdateStyle();

        statusTextMesh.text = "Starting Study";
        targetParent.gameObject.SetActive(false);

        elapsedTrials.Clear();
    }

    protected List<PsyFOVTrialSpec> GenerateFOVTrialSpecs(List<float> bearingsToTest, int trialsPerBearing)
    {
        List<List<PsyFOVTrialSpec>> _allTrialSets = new List<List<PsyFOVTrialSpec>>();
        List<PsyFOVTrialSpec> _trialSet;

        //this is written weirdly like so to allow easy shuffling of any kinds if the trials need to be shuffled differently.
        for (int i = 0; i < trialsPerBearing; i++)
        {
            for (int ii = 0; ii < studySweepDirections.Count; ii++)
            {
                _trialSet = new List<PsyFOVTrialSpec>();
                for (int iii = 0; iii < bearingsToTest.Count; iii++)
                {
                    _trialSet.Add(new PsyFOVTrialSpec(i, bearingsToTest[iii], studySweepDirections[ii], forceGazeMode));
                }
                _trialSet = _trialSet.OrderBy(_ => Random.value).ToList();
                _allTrialSets.Add(_trialSet);
            }



            /**
            _trialSet = new List<PsyFOVTrialSpec>();
            for (int ii = 0; ii < bearingsToTest.Count; ii++)
            {
                _trialSet.Add(new PsyFOVTrialSpec(i, bearingsToTest[ii], SweepDirection.Manual, forceGazeMode));
            }
            _trialSet = _trialSet.OrderBy(_ => Random.value).ToList();
            _allTrialSets.Add(_trialSet);

            _trialSet = new List<PsyFOVTrialSpec>();
            for (int ii = 0; ii < bearingsToTest.Count; ii++)
            {
                _trialSet.Add(new PsyFOVTrialSpec(i, bearingsToTest[ii], SweepDirection.Outward, forceGazeMode));
            }
            _trialSet = _trialSet.OrderBy(_ => Random.value).ToList();
            _allTrialSets.Add(_trialSet);

            _trialSet = new List<PsyFOVTrialSpec>();
            for (int ii = 0; ii < bearingsToTest.Count; ii++)
            {
                _trialSet.Add(new PsyFOVTrialSpec(i, bearingsToTest[ii], SweepDirection.Inward, forceGazeMode));
            }
            _trialSet = _trialSet.OrderBy(_ => Random.value).ToList();
            _allTrialSets.Add(_trialSet);
            **/
        }

        return _allTrialSets.SelectMany(x => x).ToList();
    }

    protected override void EndStudy()
    {
        hMDCursors.SetCursorVisibility(HMDCursorType.Gaze, true);
        hMDCursors.SetCursorVisibility(HMDCursorType.Head, true);

        studyTextMesh.gameObject.SetActive(true);
        studyTextMesh.text = "Trial Ended.\nPlease Inform Person In Charge";

        base.EndStudy();
    }

    protected override void TeardownStudy()
    {
        Destroy(visualIndicator.gameObject);
    }

    private void SetSweepAngle(float bearing, float amplitude)
    {
        //targetParent.localRotation = Quaternion.Euler(amplitude, 0f, bearing);
        targetParent.localRotation = Quaternion.identity;

        targetParent.RotateAround(targetParent.position, targetParent.forward, -bearing + 180);
        targetParent.RotateAround(targetParent.position, targetParent.right, amplitude);

        //Vector3 dir = (visualIndicator.position - Camera.main.transform.position).normalized;
        //float angle = Vector3.Angle(Camera.main.transform.forward, dir);
        //Debug.Log(angle);
    }

    public override IEnumerator RunStudyCoroutine(params object[] studyParams)
    {
        List<PsyFOVTrialSpec> trialSpecs = trialsToDo;
        for (int i = 0; i < trialSpecs.Count; i++)
        {
            // Show info + let user chill between/before trials.
            ShowTrialInfo(trialSpecs[i], true);
            bearingIndicatorDict[trialSpecs[i].bearing].gameObject.SetActive(true);

            TryLogData($"Awaiting to Start Trial: {trialSpecs[i]}");
            yield return new WaitForEndOfFrame(); yield return new WaitForEndOfFrame(); // Guard against accidental jitter pressing by not checking for input for 2 frames.
            yield return new WaitUntil(() => confirmationInputActions.WasAnyPressedThisFrame());
            yield return new WaitForEndOfFrame(); yield return new WaitForEndOfFrame(); // Guard against accidental jitter pressing by not checking for input for 2 frames.

            ShowTrialInfo(trialSpecs[i], false);

            // Run Trial
            yield return StartCoroutine(RunTrial(trialSpecs[i]));
            bearingIndicatorDict[trialSpecs[i].bearing].gameObject.SetActive(false);
        }
        if (questionnaireRunner != null) yield return StartCoroutine(questionnaireRunner.RunQuestionnaire(TryLogData));
        studyCoroutine = null;
        EndStudy();
    }

    private void ShowTrialInfo(PsyFOVTrialSpec trialSpec, bool isShow = true)
    {
        studyTextMesh.gameObject.SetActive(isShow);
        statusTextMesh.gameObject.SetActive(isShow);
        indicatorArrow.gameObject.SetActive(isShow);

        if (!isShow) return;

        studyTextMesh.text = $"Moving {trialSpec.sweepDirection.ToString()}";
        indicatorArrow.localRotation = Quaternion.Euler(0f, 0f, -trialSpec.bearing);
    }

    protected virtual void OnTrialStart(PsyFOVTrialSpec trialSpec)
    {
        TryLogData($"Starting Trial: {trialSpec}");
        currentSweepAngle = trialSpec.sweepDirection == SweepDirection.Inward ? startEccentricityOutside : startEccentricityInside;

        SetSweepAngle(trialSpec.bearing, currentSweepAngle);
        targetParent.gameObject.SetActive(true);
    }

    public virtual IEnumerator RunTrial(PsyFOVTrialSpec trialSpec)
    {
        OnTrialStart(trialSpec);

        currentTrial = trialSpec;
        currentTrial.status = TrialStatus.Ongoing;
        currentTrial.timeStarted = Time.time;

        float _sweepDelta = sweepAngularSpeed * (int)trialSpec.sweepDirection;
        float _prevFixationRuleSuccessTime = Time.time;

        while (true)
        {
            if (trialSpec.sweepDirection == SweepDirection.Manual)
            {
                Vector2 _value = joystickInput.action.ReadValue<Vector2>();
                if (_value.magnitude > 0.5f)
                {
                    float _joystickBearing = Mathf.Atan2(_value.x, _value.y) * Mathf.Rad2Deg;
                    if (_joystickBearing < 0) _joystickBearing += 360f;
                    float _alignment = Mathf.Clamp(1f - (Mathf.Abs(Mathf.DeltaAngle(_joystickBearing, trialSpec.bearing)) / 90f), -1f, 1f);
                    currentSweepAngle += manualSweepAngularSpeed * _alignment * Time.deltaTime;
                }
            }
            else currentSweepAngle += _sweepDelta * Time.deltaTime;

            SetSweepAngle(trialSpec.bearing, currentSweepAngle);
            yield return new WaitForEndOfFrame();
            if (trialSpec.sweepDirection != SweepDirection.Manual && (currentSweepAngle > maxEccentricity || currentSweepAngle < minEccentricity))
            {
                currentTrial.status = TrialStatus.Timeout;
                TryLogData($"Timeout Trial: {currentTrial}");
                trialsToDo.Insert(0, currentTrial.GetFreshTrialSpec());
                break;
            }
            if (trialSpec.forceGazeMode != ForceGaze.None)
            {

                if (
                        (trialSpec.forceGazeMode == ForceGaze.Central && Vector3.Angle(Vector3.forward, hMDDataManager.latestHMDData.filteredEyeDirection) <= maxEccentricityAllowed) ||
                        (trialSpec.forceGazeMode == ForceGaze.NonCentral && Vector3.Angle(Vector3.forward, hMDDataManager.latestHMDData.filteredEyeDirection) >= minEccentricityAllowed)
                    )
                {
                    _prevFixationRuleSuccessTime = Time.time;
                }

                if (Time.time - _prevFixationRuleSuccessTime > fixationCoyoteDuration) // Coyote time because, sometimes blinks causeseye tracking to jitter out of central region
                {
                    // Coyote time because, sometimes blinks causeseye tracking to jitter out of central region for some users.
                    currentTrial.status = TrialStatus.FailFixation;
                    trialsToDo.Insert(0, currentTrial.GetFreshTrialSpec());
                    TryLogData($"Fail Fixation Trial: {currentTrial}");

                    // Handle rectroactive trial fail because eye tracking data lags
                    // Technically cannot rectroactive fail last trial but im lazy to handle that edge case.
                    if (elapsedTrials.Count > 1)
                    {
                        PsyFOVTrialSpec _prevTrial = elapsedTrials[elapsedTrials.Count - 1];
                        if (_prevTrial.status == TrialStatus.Success && _prevTrial.timeEnded + rectroactiveFailPreviousTrialTimeTreshold > Time.time)
                        {
                            _prevTrial.status = TrialStatus.RetroactiveFailFixation;
                            TryLogData($"Retro Fail Fixation Trial: {currentTrial}");
                            trialsToDo.Insert(0, _prevTrial.GetFreshTrialSpec());
                        }
                    }
                    break;
                }
            }

            if (confirmationInputActions.WasAnyPressedThisFrame())
            {
                if (Mathf.Abs(currentSweepAngle - (currentTrial.sweepDirection == SweepDirection.Inward ? startEccentricityOutside : startEccentricityInside)) <= 5)
                {
                    if (elapsedTrials.Count == 0 || elapsedTrials[elapsedTrials.Count - 1].status != TrialStatus.SuspectedSpam)
                    {
                        currentTrial.status = TrialStatus.SuspectedSpam;
                        trialsToDo.Insert(0, currentTrial.GetFreshTrialSpec());
                        TryLogData($"Suspected Spam: {currentTrial}");
                        break;
                    }
                }

                currentTrial.status = TrialStatus.Success;
                TryLogData($"Success Trial: {currentTrial}");
                break;
            }
        }

        currentTrial.timeEnded = Time.time;
        currentTrial.endingSweepAngle = currentSweepAngle;
        currentTrial.endingEyeEccentricity = Vector3.Angle(Vector3.forward, hMDDataManager.latestHMDData.filteredEyeDirection);
        elapsedTrials.Add(currentTrial);

        OnTrialEnd(currentTrial);
    }

    protected virtual void OnTrialEnd(PsyFOVTrialSpec trialSpec)
    {
        switch (trialSpec.status)
        {
            case TrialStatus.Success:
                statusTextMesh.text = "";
                break;
            case TrialStatus.Timeout:
                statusTextMesh.text = "Timeout";
                break;
            case TrialStatus.FailFixation:
                statusTextMesh.text = "Fixation Failed";
                break;
        }
        targetParent.gameObject.SetActive(false);
        TryLogData($"Ending Trial: {trialSpec}");
    }

    #region Data Logging
    protected void LogByTrials()
    {
        PsyFOVTrialSpec _trial = elapsedTrials[0];
        (string, System.Func<string>)[] _trialDataLoggerTuples =
        {
            ("Current Trial Set", () => _trial.trialSet.ToString(dataLoggingFloatFormat)),
            ("Current Trial Bearing", () => _trial.bearing.ToString(dataLoggingFloatFormat)),
            ("Current Trial Sweep Direction", () => _trial.sweepDirection.ToString()),
            ("Current Trial forceFixationMode", () => _trial.forceGazeMode.ToString()),
            ("Current Trial Status", () => _trial.status.ToString()),
            ("Current Trial Time Started", () => _trial.timeStarted.ToString(dataLoggingFloatFormat)),
            ("Current Trial Time Ended", () => _trial.timeEnded.ToString(dataLoggingFloatFormat)),
            ("Current Trial Ending Sweep Angle", () => _trial.endingSweepAngle.ToString(dataLoggingFloatFormat)),
            ("Current Trial Ending Eye Eccentricity", () => _trial.endingEyeEccentricity.ToString(dataLoggingFloatFormat))
        };

        DataLogger trialDataLogger = new DataLogger(_trialDataLoggerTuples);

        for (int i = 0; i < elapsedTrials.Count; i++)
        {
            _trial = elapsedTrials[i];
            trialDataLogger.LogData();
        }

        if (trialDataLogger.LoggedData.Count > 0)
        {
            trialDataLogger.ExportDataToCSV(CreateDataLogFileName() + "Trail Only Data");
            trialDataLogger.ClearData();
        }
    }
    protected override void SetupDataLogging()
    {
        base.SetupDataLogging();
        hMDDataManager.OnHMDDataUpdate += TryLogData;
    }

    protected override void EndDataLogging()
    {
        base.EndDataLogging();
        hMDDataManager.OnHMDDataUpdate -= TryLogData;
        LogByTrials();
    }

    protected override (string, System.Func<string>)[] GetDataLoggingTuples()
    {
        (string, System.Func<string>)[] _dataLoggerTuples = {
            ("Current Datetime", () => System.DateTime.Now.ToString("yyyyMMdd-HHmmss")), // fallback to allow filenames to be changed
            ("Real Time Data Sampled", () => hMDDataManager.latestHMDData.RealTimeDataSampled.ToString(dataLoggingFloatFormat)),
            ("Time Data Sampled", () => hMDDataManager.latestHMDData.TimeDataSampled.ToString(dataLoggingFloatFormat)),
            ("Device Model", () => SystemInfo.deviceModel),
            ("Device Name", () => SystemInfo.deviceName),
            ("Device Type", () => SystemInfo.deviceType.ToString()),
            ("Device UID", () => SystemInfo.deviceUniqueIdentifier),
            ("Device OS", () => SystemInfo.operatingSystem),
            ("Main Camera Position", () => (Camera.main != null) ? Camera.main.transform.position.ToString(dataLoggingFloatFormat) : ""),
            ("Main Camera Direction", () => (Camera.main != null) ? Camera.main.transform.forward.ToString(dataLoggingFloatFormat) : ""),
            ("Main Camera Up", () => (Camera.main != null) ? Camera.main.transform.up.ToString(dataLoggingFloatFormat) : ""),
            ("Main Camera Right", () => (Camera.main != null) ? Camera.main.transform.right.ToString(dataLoggingFloatFormat) : ""),
            ("Main Camera Rotation", () => (Camera.main != null) ? Camera.main.transform.rotation.ToString(dataLoggingFloatFormat) : ""),
            ("Head Position", () => hMDDataManager.latestHMDData.HeadPosition.ToString(dataLoggingFloatFormat)),
            ("Head Direction", () => hMDDataManager.latestHMDData.HeadDirection.ToString(dataLoggingFloatFormat)),
            ("Head Rotation", () => hMDDataManager.latestHMDData.HeadRotation.ToString(dataLoggingFloatFormat)),
            ("Head Total Angles Around Axis", () => hMDDataManager.latestHMDData.headTotalAnglesAroundAxis.ToString(dataLoggingFloatFormat)),
            ("Eye Data Type", () => hMDDataManager.latestHMDData.IdealEyeDataType.ToString()),
            ("Eye Position", () => hMDDataManager.latestHMDData.IdealEyePosition.ToString(dataLoggingFloatFormat)),
            ("Left Eye Position", () => hMDDataManager.latestHMDData.GetEyePosition(EyeDataType.Left).ToString(dataLoggingFloatFormat)),
            ("Right Eye Position", () => hMDDataManager.latestHMDData.GetEyePosition(EyeDataType.Right).ToString(dataLoggingFloatFormat)),
            ("IPD", () => Vector3.Magnitude(hMDDataManager.latestHMDData.GetEyePosition(EyeDataType.Left) - hMDDataManager.latestHMDData.GetEyePosition(EyeDataType.Right)).ToString(dataLoggingFloatFormat)),
            ("Eye Direction", () => hMDDataManager.latestHMDData.IdealEyeDirection.ToString(dataLoggingFloatFormat)),
            ("Left Eye Direction", () => hMDDataManager.latestHMDData.GetEyeDirection(EyeDataType.Left).ToString(dataLoggingFloatFormat)),
            ("Right Eye Direction", () => hMDDataManager.latestHMDData.GetEyeDirection(EyeDataType.Right).ToString(dataLoggingFloatFormat)),
            ("Filtered Eye Direction", () => hMDDataManager.latestHMDData.filteredEyeDirection.ToString(dataLoggingFloatFormat)),
            ("Filtered Eye Angles Around Axis", () => hMDDataManager.latestHMDData.filteredEyeAnglesAroundAxis.ToString(dataLoggingFloatFormat)),
            ("Saccade Results Type", () => hMDDataManager.latestHMDData.osdResults.resultsType.ToString()),
            ("Saccade Onset Time", () => hMDDataManager.latestHMDData.osdResults.saccadeOnsetTime.ToString(dataLoggingFloatFormat)),
            ("Saccade Velocity", () => string.Format("({0},{1})", hMDDataManager.latestHMDData.osdResults.sac_vx.ToString(dataLoggingFloatFormat), hMDDataManager.latestHMDData.osdResults.sac_vy.ToString(dataLoggingFloatFormat))),
            ("XR Rig Position", () => ((xrRig!= null) ? xrRig.position : new Vector3(float.NaN,float.NaN,float.NaN)).ToString(dataLoggingFloatFormat)),
            ("XR Rig Direction", () => ((xrRig!= null) ? xrRig.forward : new Vector3(float.NaN,float.NaN,float.NaN)).ToString(dataLoggingFloatFormat)),
            ("XR Rig Rotation", () => ((xrRig!= null) ? xrRig.rotation: new Quaternion(float.NaN,float.NaN,float.NaN,float.NaN)).ToString(dataLoggingFloatFormat)),
            ("Study Log Data Event Msg", () => studyLogDataMsg),
            ("Current Trial Set", () => currentTrial.trialSet.ToString(dataLoggingFloatFormat)),
            ("Current Trial Bearing", () => currentTrial.bearing.ToString(dataLoggingFloatFormat)),
            ("Current Trial Sweep Direction", () => currentTrial.sweepDirection.ToString()),
            ("Current Trial forceFixationMode", () => currentTrial.forceGazeMode.ToString()),
            ("Current Trial Status", () => currentTrial.status.ToString()),
            ("Current Trial Time Started", () => currentTrial.timeStarted.ToString(dataLoggingFloatFormat)),
            ("Current Trial Time Ended", () => currentTrial.timeEnded.ToString(dataLoggingFloatFormat)),
            ("Current Trial Ending Sweep Angle", () => currentTrial.endingSweepAngle.ToString(dataLoggingFloatFormat))
        };

        return _dataLoggerTuples;
    }

    protected override string CreateDataLogFileName()
    {
        return string.Format("({0} {1})", dataLogBaseFileName, participantID);
    }

    #endregion Data Logging
}
