using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PitchYawRollTracker
{
    Vector3 fullRotCount;
    Vector3 prevRawPitchYawRoll, curRawPitchYawRoll;

    public PitchYawRollTracker()
    {
        new PitchYawRollTracker(Vector3.zero, Vector3.zero, Vector3.zero);
    }
    public PitchYawRollTracker(Vector3 halfRotCount, Vector3 prevRawPitchYawRoll, Vector3 curRawPitchYawRoll)
    {
        this.fullRotCount = halfRotCount;
        this.prevRawPitchYawRoll = prevRawPitchYawRoll;
        this.curRawPitchYawRoll = curRawPitchYawRoll;
    }

    public Vector3 AccumulatePitchYawRoll(Quaternion rotation)
    {
        prevRawPitchYawRoll = curRawPitchYawRoll;

        rotation.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        curRawPitchYawRoll = Vector3.Scale(axis * angle, new Vector3(-1, 1, -1));

        if (Mathf.Abs(prevRawPitchYawRoll.x - curRawPitchYawRoll.x) > 180) fullRotCount.x += Mathf.Sign(prevRawPitchYawRoll.x);
        if (Mathf.Abs(prevRawPitchYawRoll.y - curRawPitchYawRoll.y) > 180) fullRotCount.y += Mathf.Sign(prevRawPitchYawRoll.y);
        if (Mathf.Abs(prevRawPitchYawRoll.z - curRawPitchYawRoll.z) > 180) fullRotCount.z += Mathf.Sign(prevRawPitchYawRoll.z);
        //if (Mathf.Sign(prevRawPitchYawRoll.y) != Mathf.Sign(curRawPitchYawRoll.y)) fullRotCount.y += (fullRotCount.y % 2 == 0) ? Mathf.Sign(prevRawPitchYawRoll.y) : Mathf.Sign(curRawPitchYawRoll.y);
        //if (Mathf.Sign(prevRawPitchYawRoll.z) != Mathf.Sign(curRawPitchYawRoll.z)) fullRotCount.z += (fullRotCount.z % 2 == 0) ? Mathf.Sign(prevRawPitchYawRoll.z) : Mathf.Sign(curRawPitchYawRoll.z);

        return fullRotCount * 360f + curRawPitchYawRoll;
    }

    public static Vector3 TotalPitchYawRoll(Vector3 prevTotalPitchYawRoll, Quaternion rotation)
    {
        rotation.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        Vector3 _curRawPitchYawRoll = Vector3.Scale(axis * angle, new Vector3(-1, 1, -1));

        Vector3 _prevPitchYawRoll = new Vector3(prevTotalPitchYawRoll.x % 360, prevTotalPitchYawRoll.y % 360, prevTotalPitchYawRoll.z % 360);
        Vector3 _fullRotCount = new Vector3(Mathf.Floor(prevTotalPitchYawRoll.x / 360), Mathf.Floor(prevTotalPitchYawRoll.y / 360), Mathf.Floor(prevTotalPitchYawRoll.z / 360));

        if (Mathf.Abs(_prevPitchYawRoll.x - _curRawPitchYawRoll.x) > 180) _fullRotCount.x += Mathf.Sign(_prevPitchYawRoll.x);
        if (Mathf.Abs(_prevPitchYawRoll.y - _curRawPitchYawRoll.y) > 180) _fullRotCount.y += Mathf.Sign(_prevPitchYawRoll.y);
        if (Mathf.Abs(_prevPitchYawRoll.z - _curRawPitchYawRoll.z) > 180) _fullRotCount.z += Mathf.Sign(_prevPitchYawRoll.z);

        return _fullRotCount * 360f + _curRawPitchYawRoll;
    }
}
