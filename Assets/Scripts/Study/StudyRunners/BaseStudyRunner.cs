using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Abstract Class for studies.
/// Handles: 
/// - Datalogging helper functions.
/// - Some datalogger calls
/// - Start/End study logic
/// </summary>
public abstract class BaseStudyRunner : MonoBehaviour
{
    [CollapsibleGroup("Data Logging")]
    [SerializeField] protected bool isLogData;
    [SerializeField] protected bool isShowLogMsgInInspector;
    [EndCollapsibleGroup]

    [CollapsibleGroup("Data Logging")]
    [SerializeField] protected string dataLogBaseFileName, participantID;
    [EndCollapsibleGroup]

    protected DataLogger dataLogger;
    protected string studyLogDataMsg;
    protected const string dataLoggingFloatFormat = "0.00000";

    protected IEnumerator studyCoroutine;

    protected virtual void StartStudy(params object[] studyParams)
    {
        if (studyCoroutine != null)
        {
            Debug.LogError("Study already running! Cannot start again.");
        }
        else
        {
            SetupDataLogging();
            TryLogData("Setting Up Study...");

            SetupStudy(studyParams);
            TryLogData("Study Setup Completed Sucessfully");

            studyCoroutine = RunStudyCoroutine(studyParams);
            StartCoroutine(studyCoroutine);
        }
    }

    protected abstract void SetupStudy(params object[] studyParams);
    protected abstract void TeardownStudy();
    public abstract IEnumerator RunStudyCoroutine(params object[] studyParams);

    protected virtual void EndStudy()
    {
        if (studyCoroutine != null)
        {
            StopCoroutine(studyCoroutine);
            studyCoroutine = null;
            TryLogData($"Study Ended Prematurely!");
        }
        else TryLogData($"Study Ended");

        EndDataLogging();
        TeardownStudy();
    }
    protected virtual void SetupDataLogging()
    {
        dataLogger = new DataLogger(GetDataLoggingTuples());
    }

    protected abstract (string, System.Func<string>)[] GetDataLoggingTuples();
    protected virtual void EndDataLogging()
    {
        if (studyCoroutine != null)
        {
            StopCoroutine(studyCoroutine);
            studyCoroutine = null;
            TryLogData($"Study Ended Prematurely!");
        }
        else TryLogData($"Study Ended!");

        isLogData = false;
        if (dataLogger.LoggedData.Count > 0)
        {
            dataLogger.ExportDataToCSV(CreateDataLogFileName());
            dataLogger.ClearData();
        }
    }

    protected virtual string CreateDataLogFileName()
    {
        return string.Format("({0} {1})", dataLogBaseFileName, participantID);
    }

    protected void TryLogData()
    {
        if (isLogData) dataLogger.LogData();
    }

    public void TryLogData(string logDataMsg)
    {
        if (isShowLogMsgInInspector) Debug.Log(logDataMsg);
        studyLogDataMsg = logDataMsg;
        TryLogData();
        studyLogDataMsg = "";
    }

    protected virtual void OnDisable()
    {
        if (studyCoroutine != null) EndStudy();
    }

    protected virtual void OnDestroy()
    {
        if (studyCoroutine != null) EndStudy();
    }
}
