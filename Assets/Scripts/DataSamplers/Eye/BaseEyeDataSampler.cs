
using UnityEngine;

[DefaultExecutionOrder(-1000)]
public abstract class BaseDataSampler<T> : MonoBehaviour where T : struct
{
    public abstract T SampleCurrentData();
}