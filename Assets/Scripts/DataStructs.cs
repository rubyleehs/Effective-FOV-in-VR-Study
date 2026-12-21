using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#region Raw Values From Headset

public struct RawVRInputData
{
    public RawHMDData rawHMDData;
    public RawEyeData rawEyeData;
    public Dictionary<string, RawControllerData> rawControllersDatas;

    public float timeDataSampled;
    public float realTimeDataSampled;
}

public struct RawHMDData
{
    public Vector3 headPosition, frontPosition;
    public Quaternion headRotation, frontRotation;
}

public struct RawEyeData
{
    //Note: These are real-world values, in local space relative to the HMD
    public bool isCombinedEyeDataValid, isLeftEyeDataValid, isRightEyeDataValid;
    public Vector3 combinedEyePosition, combinedEyeDirection;
    public Vector3 leftEyePosition, leftEyeDirection;
    public Vector3 rightEyePosition, rightEyeDirection;
}

#endregion

public enum EyeDataType { None, Left, Right, Combined };
public struct VRInputData
{
    public RawVRInputData rawVRInputData;
    public OSDResults osdResults;

    #region RawHMDData Accessors

    public Vector3 HeadPosition { get { return rawVRInputData.rawHMDData.headPosition; } }
    public Quaternion HeadRotation { get { return rawVRInputData.rawHMDData.headRotation; } }
    public Vector3 HeadDirection { get { return HeadRotation * Vector3.forward; } }
    public Vector3 FrontPosition { get { return rawVRInputData.rawHMDData.frontPosition; } }
    public Quaternion FrontRotation { get { return rawVRInputData.rawHMDData.frontRotation; } }
    public Vector3 FrontDirection { get { return FrontRotation * Vector3.forward; } }

    public bool IsGazeDetected { get { return IdealEyeDataType != EyeDataType.None; } }

    public EyeDataType IdealEyeDataType
    {
        get
        {
            if (rawVRInputData.rawEyeData.isCombinedEyeDataValid) return EyeDataType.Combined;
            else if (rawVRInputData.rawEyeData.isLeftEyeDataValid) return EyeDataType.Left;
            else if (rawVRInputData.rawEyeData.isRightEyeDataValid) return EyeDataType.Right;
            else return EyeDataType.None;
        }
    }
    public Vector3 IdealEyePosition { get { return GetEyePosition(IdealEyeDataType); } }
    public Vector3 IdealEyeDirection { get { return GetEyeDirection(IdealEyeDataType).normalized; } }

    public float TimeDataSampled { get { return rawVRInputData.timeDataSampled; } }
    public float RealTimeDataSampled { get { return rawVRInputData.realTimeDataSampled; } }

    #endregion

    public Vector3 filteredEyeDirection;
    public Vector3 filteredEyeAnglesAroundAxis;
    public Vector3 headTotalAnglesAroundAxis;
    public Dictionary<string, Vector3> controllerTotalAnglesAroundAxis;
    public int hmdRecordIndex;

    public Vector3 GetEyePosition(EyeDataType eyeDataType)
    {
        switch (eyeDataType)
        {
            case EyeDataType.Combined: return rawVRInputData.rawEyeData.combinedEyePosition;
            case EyeDataType.Left: return rawVRInputData.rawEyeData.leftEyePosition;
            case EyeDataType.Right: return rawVRInputData.rawEyeData.rightEyePosition;
            default: return Vector3.zero;
        }
    }

    public Vector3 GetEyeDirection(EyeDataType eyeDataType)
    {
        switch (eyeDataType)
        {
            case EyeDataType.Combined: return rawVRInputData.rawEyeData.combinedEyeDirection;
            case EyeDataType.Left: return rawVRInputData.rawEyeData.leftEyeDirection;
            case EyeDataType.Right: return rawVRInputData.rawEyeData.rightEyeDirection;
            default: return Vector3.forward;
        }
    }
    public float EyeAngularDistanceFromCenter()
    {
        return Vector3.Angle(Vector3.forward, IdealEyeDirection);
    }

    public RawControllerData GetControllerData(string controllerName)
    {
        if (rawVRInputData.rawControllersDatas != null && rawVRInputData.rawControllersDatas.ContainsKey(controllerName))
        {
            return rawVRInputData.rawControllersDatas[controllerName];
        }
        else
        {
            Debug.LogWarning($"Controller '{controllerName}' was not found! You may need to wait a couple of frames after Play");
            return new RawControllerData();
        }
    }

    public Vector3 GetControllerTotalRotationAroundAxis(string controllerName)
    {
        if (controllerTotalAnglesAroundAxis == null) return new Vector3(float.NaN, float.NaN, float.NaN);
        return controllerTotalAnglesAroundAxis.ContainsKey(controllerName) ? controllerTotalAnglesAroundAxis[controllerName] : new Vector3(float.NaN, float.NaN, float.NaN);
    }
}


#region Raw Values From Controller

public struct RawControllerData
{
    public string controllerName;
    public Vector3 controllerPosition;
    public Quaternion controllerRotation;
    public bool isPositionValid, isRotationValid;
}
#endregion

[System.Serializable]
public struct Named<T>
{
    public string name;
    public T value;

    public Named(string name, T value)
    {
        this.name = name;
        this.value = value;
    }

    public static Dictionary<string, T> CreateDict(List<Named<T>> elements)
    {
        Dictionary<string, T> dict = new Dictionary<string, T>();
        for (var i = 0; i < elements.Count; i++)
        {
            dict.Add(elements[i].name, elements[i].value);
        }
        return dict;
    }
}

[System.Serializable]
public struct KeyValuePairStruct<T1, T2>
{
    // Helper struct to show dictionaries in Unity inspector
    public T1 key;
    public T2 value;

    public static Dictionary<T1, T2> CreateDict(List<KeyValuePairStruct<T1, T2>> elements)
    {
        Dictionary<T1, T2> dict = new Dictionary<T1, T2>();
        for (var i = 0; i < elements.Count; i++)
        {
            dict.Add(elements[i].key, elements[i].value);
        }
        return dict;
    }
}