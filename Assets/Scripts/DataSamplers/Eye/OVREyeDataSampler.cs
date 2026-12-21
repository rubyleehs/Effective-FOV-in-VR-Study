using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Features.Interactions;



#if UNITY_ANDROID
using UnityEngine.Android;
#endif

[DefaultExecutionOrder(-1000)]
public class OVREyeDataSampler : BaseDataSampler<RawEyeData>
{
#if UNITY_ANDROID
    const string k_EyeTrackingPermission = "com.oculus.permission.EYE_TRACKING";
#endif

    //[System.Serializable] enum NeutralizeHeadMethod { None, UseXRIController, UseTrackedPoseDriver }
    //[SerializeField] private NeutralizeHeadMethod neutralizeHeadMethod;
    [SerializeField] private XRBaseController headController; //Not sure if need head center or center eye
    [SerializeField] private TrackedPoseDriver headTrackedPoseDriver;

    [SerializeField, Tooltip("Whether to check against confidence threshold to set the EyeGaze input device pose state.")]
    private bool isCheckConfidence;

    [SerializeField, Range(0f, 1f), Tooltip("Ignore eye gaze if confidence is less than this value.")]
    private float confidenceThreshold;

    bool oculusEyeTrackingStarted;
    enum Eye { Left = 0, Right = 1 };

#if UNITY_ANDROID
    PermissionCallbacks m_PermissionCallbacks;
#endif

    protected void Awake()
    {
#if UNITY_ANDROID
        m_PermissionCallbacks = new PermissionCallbacks();
#endif

        // Register eye gaze layout
        InputSystem.RegisterLayout(typeof(EyeGazeInteraction.EyeGazeDevice),
            "EyeGaze",
            matches: new UnityEngine.InputSystem.Layouts.InputDeviceMatcher()
                .WithInterface(XRUtilities.InterfaceMatchAnyVersion)
                .WithProduct("Oculus Eye Gaze Adapter"));
    }

    private void OnEnable()
    {
#if UNITY_ANDROID
        // Bind to eye tracking permission callbacks
        m_PermissionCallbacks.PermissionGranted += OnPermissionGranted;
        m_PermissionCallbacks.PermissionDenied += OnPermissionDenied;
        m_PermissionCallbacks.PermissionDeniedAndDontAskAgain += OnPermissionDeniedAndDontAskAgain;
#endif
        oculusEyeTrackingStarted = StartEyeTracking();
#if UNITY_ANDROID
        if (oculusEyeTrackingStarted)
            AddEyeGazeDevice();
#endif
    }

    protected void OnDisable()
    {
#if UNITY_ANDROID
        if (m_PermissionCallbacks != null)
        {
            m_PermissionCallbacks.PermissionGranted -= OnPermissionGranted;
            m_PermissionCallbacks.PermissionDenied -= OnPermissionDenied;
            m_PermissionCallbacks.PermissionDeniedAndDontAskAgain -= OnPermissionDeniedAndDontAskAgain;
        }

        RemoveEyeGazeDevice();
#endif
    }

    public override RawEyeData SampleCurrentData()
    {
        OVRPlugin.EyeGazesState _eyeGazesState = new OVRPlugin.EyeGazesState();
        if (!OVRPlugin.GetEyeGazesState(OVRPlugin.Step.Render, -1, ref _eyeGazesState))
        {
            Debug.LogWarning("Failed to get eye gaze state from OVR");
            return new RawEyeData();
        }


        OVRPlugin.EyeGazeState _leftEyeGazeState = _eyeGazesState.EyeGazes[(int)Eye.Left];
        OVRPlugin.EyeGazeState _rightEyeGazeState = _eyeGazesState.EyeGazes[(int)Eye.Right];

        ////if (isCheckConfidence && AreUnderConfidenceThreshold(leftEyeGazeState, rightEyeGazeState))
        /// ////    return;

        OVRPose _leftEyePose = _leftEyeGazeState.Pose.ToOVRPose().ToHeadSpacePose();
        OVRPose _rightEyePose = _rightEyeGazeState.Pose.ToOVRPose().ToHeadSpacePose();

        /**
        Vector3 _positionOffset = Vector3.zero;
        Quaternion _orientationOffset = Quaternion.identity;

        if (neutralizeHeadMethod == NeutralizeHeadMethod.UseXRIController)
        {
            _positionOffset = -headController.currentControllerState.position;
            _orientationOffset = Quaternion.Inverse(headController.currentControllerState.rotation);
        }
        else if (neutralizeHeadMethod == NeutralizeHeadMethod.UseTrackedPoseDriver)
        {
            _positionOffset = -headTrackedPoseDriver.positionAction.ReadValue<Vector3>();
            _orientationOffset = Quaternion.Inverse(headTrackedPoseDriver.rotationAction.ReadValue<Quaternion>());
        }
        **/


        RawEyeData _rawEyeData = new RawEyeData
        {
            isCombinedEyeDataValid = _leftEyeGazeState.IsValid && _rightEyeGazeState.IsValid,
            isLeftEyeDataValid = _leftEyeGazeState.IsValid,
            isRightEyeDataValid = _rightEyeGazeState.IsValid,

            combinedEyePosition = Vector3.Lerp(_leftEyePose.position, _rightEyePose.position, 0.5f),
            leftEyePosition = _leftEyePose.position,
            rightEyePosition = _rightEyePose.position,

            combinedEyeDirection = Quaternion.Slerp(_leftEyePose.orientation, _rightEyePose.orientation, 0.5f) * Vector3.forward,
            leftEyeDirection = _leftEyePose.orientation * Vector3.forward,
            rightEyeDirection = _rightEyePose.orientation * Vector3.forward,
            /**
            combinedEyePosition = Vector3.Lerp(_leftEyePose.position, _rightEyePose.position, 0.5f) + _positionOffset,
            leftEyePosition = _leftEyePose.position + _positionOffset,
            rightEyePosition = _rightEyePose.position + _positionOffset,

            combinedEyeDirection = _orientationOffset * Quaternion.Slerp(_leftEyePose.orientation, _rightEyePose.orientation, 0.5f) * Vector3.forward,
            leftEyeDirection = _leftEyePose.orientation * _orientationOffset * Vector3.forward,
            rightEyeDirection = _rightEyePose.orientation * _orientationOffset * Vector3.forward,
            **/
        };
        return _rawEyeData;
    }

    bool StartEyeTracking()
    {
        if (oculusEyeTrackingStarted)
            return true;

        if (!HasEyeTrackingPermission())
        {
#if UNITY_ANDROID
            RequestEyeTrackingPermission(m_PermissionCallbacks);
            Debug.Log("Requesting eye tracking permissions.", this);
            return false;
#endif
        }

        var eyeTrackingStarted = OVRPlugin.StartEyeTracking();
        if (!eyeTrackingStarted)
        {
            Debug.LogWarning("Failed to start eye tracking service.", this);
            return false;
        }

        Debug.Log("Eye tracking successfully started.", this);
        return true;
    }

    static bool HasEyeTrackingPermission()
    {
#if UNITY_ANDROID
        return Permission.HasUserAuthorizedPermission(k_EyeTrackingPermission);
#else
        return true;
#endif
    }

#if UNITY_ANDROID
    static void RequestEyeTrackingPermission(PermissionCallbacks callbacks)
    {
        if (!HasEyeTrackingPermission())
            Permission.RequestUserPermission(k_EyeTrackingPermission, callbacks);
    }

    void OnPermissionGranted(string permissionName)
    {
        Debug.Log(permissionName + " permissions granted by the user.", this);
        Debug.Log("Starting eye tracking.", this);
        oculusEyeTrackingStarted = StartEyeTracking();
        if (oculusEyeTrackingStarted)
            AddEyeGazeDevice();
    }

    void OnPermissionDenied(string permissionName)
    {
        Debug.Log(permissionName + " permissions denied by the user.", this);
        oculusEyeTrackingStarted = false;
        RemoveEyeGazeDevice();
    }

    void OnPermissionDeniedAndDontAskAgain(string permissionName)
    {
        Debug.Log(permissionName + " permissions denied and don't ask again by the user.", this);
        oculusEyeTrackingStarted = false;
        RemoveEyeGazeDevice();
    }

    InputDevice m_EyeGazeDevice;
    void AddEyeGazeDevice()
    {
        if (m_EyeGazeDevice != null && m_EyeGazeDevice.added)
            return;

        m_EyeGazeDevice = InputSystem.AddDevice<EyeGazeInteraction.EyeGazeDevice>();
        if (m_EyeGazeDevice == null)
        {
            Debug.LogError("Failed to create Eye Gaze device.", this);
            return;
        }
    }

    void RemoveEyeGazeDevice()
    {
        if (m_EyeGazeDevice != null && m_EyeGazeDevice.added)
        {
            InputSystem.RemoveDevice(m_EyeGazeDevice);
        }
    }

#endif

    void OnApplicationQuit()
    {
        OVRPlugin.StopEyeTracking();
    }
}