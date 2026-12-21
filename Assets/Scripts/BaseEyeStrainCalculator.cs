using System.Collections;
using UnityEngine;

public abstract class BaseEyeStrainCalculator : MonoBehaviour, ICalibration
{
    public virtual IEnumerator DoCalibration() { yield return null; }

    public abstract Vector2 Estimate(Vector3 localEyeDirection);
    public virtual void UpdateHUD(bool isShowHUD) { }
}