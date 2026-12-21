using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Reflection;
using Unity.VisualScripting;
using Unity.Mathematics;

public static class ExtensionMethods
{
    public static List<Vector3> CalculateEllipsePoints(Vector3 center, Vector3 heightDir, Vector3 widthDir, Vector2 size, int numPositions)
    {
        List<Vector3> points = new List<Vector3>(numPositions + 1);

        // Ensure directions are normalized
        heightDir = heightDir.normalized;
        widthDir = widthDir.normalized;

        float radiusX = size.x * 0.5f;
        float radiusY = size.y * 0.5f;

        for (int i = 0; i <= numPositions; i++)
        {
            float t = (float)i / numPositions * Mathf.PI * 2f;

            float x = Mathf.Cos(t) * radiusX;
            float y = Mathf.Sin(t) * radiusY;

            Vector3 point =
                center +
                widthDir * x +
                heightDir * y;

            points.Add(point);
        }

        return points;
    }

    public static List<T> RandomSubset<T>(this List<T> source, int k)
    {
        if (k < 0 || k > source.Count)
            throw new ArgumentOutOfRangeException(nameof(k));

        return source
            .OrderBy(_ => UnityEngine.Random.value)
            .Take(k)
            .ToList();
    }

    public static int ToInt(this bool value)
    {
        return value ? 1 : 0;
    }

    public static float ToBearing(this Vector2 v)
    {
        return (-Vector2.SignedAngle(Vector2.up, v) + 360) % 360;
    }

    public static List<Transform> FindChildrensOfTypes(Transform root, List<Type> types, bool isIncludeInactive = false)
    {
        List<Transform> _targets = new List<Transform>();
        foreach (Type _type in types)
        {
            _targets.AddRange(root.GetComponentsInChildren(_type, isIncludeInactive).Select(x => x.transform));
        }
        return _targets;
    }
    public static Vector3 AnglesAroundAxis(this Vector3 from, Vector3 to, bool isClockwisePositive = true, bool isReturnDegrees = false)
    {
        return new Vector3(
                from.AngleAroundAxis(to, Vector3.right, isClockwisePositive, isReturnDegrees),
                from.AngleAroundAxis(to, Vector3.up, isClockwisePositive, isReturnDegrees),
                from.AngleAroundAxis(to, Vector3.forward, isClockwisePositive, isReturnDegrees)
            );
    }

    public static Vector2 PitchYawDelta(Vector3 from, Vector3 to)
    {
        Vector2 _pitchYaw = Vector2.zero;
        _pitchYaw.y = from.AngleAroundAxis(to, Vector3.up, isReturnDegrees: true);
        _pitchYaw.x = -from.AngleAroundAxis(Quaternion.AngleAxis(-_pitchYaw.y, Vector3.up) * to, Vector3.right, isReturnDegrees: true);
        return _pitchYaw;
    }

    public static Vector3 PitchYawRoll(this Quaternion q, bool isUseGimbal = false)
    {
        return PitchYawRollDelta(Quaternion.identity, q, isUseGimbal: isUseGimbal);
    }

    public static Vector3 PitchYawRollDelta(Quaternion from, Quaternion to, bool isUseGimbal = false)
    {
        if (isUseGimbal)
        {
            //* No drifting, but gimbal lock at high pitch means some pitch gets interpreted as yaw instead.
            return new Vector3(
            -Mathf.DeltaAngle(from.eulerAngles.x, to.eulerAngles.x),
            Mathf.DeltaAngle(from.eulerAngles.y, to.eulerAngles.y),
            -Mathf.DeltaAngle(from.eulerAngles.z, to.eulerAngles.z)
            );
        }
        else
        {
            //* No gimbal lock, but would accumulate drifts if you keep adding it. (i.e. try drawing 100s of circle with V3.forward)
            //* But for very large angles, where an axis is close to 180, and the other 2 axis is not 0, the axis close to 180 will flip earlier than expected
            Quaternion _delta = (Quaternion.Inverse(from) * to).normalized;
            _delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            return Vector3.Scale(axis * angle, new Vector3(-1, 1, -1));
        }
    }

    public static Vector3 PitchYawRollDelta(Quaternion from, Quaternion to, Quaternion neutralRotation, bool isUseGimbal = false)
    {
        Quaternion _fromLocal = from * Quaternion.Inverse(neutralRotation);
        Quaternion _toLocal = to * Quaternion.Inverse(neutralRotation);

        return PitchYawRollDelta(_fromLocal, _toLocal, isUseGimbal);
    }

    public static Vector3 CalTotalPitchYawRoll(Vector3 prevTotalPitchYawRoll, Quaternion rotation, bool isUseGimbal = false)
    {
        //* Confirmed to work however if isUseGimbal = false the 180deg boundary decreases for an axis as the magnitude of the other 2 axis increases
        //* According to claude.ai, this is a fundamental to Quaternion.ToAngleAxis
        //* However, I am using this for the Fitts study as participants wont reach the 180 deg mark anyway.
        //* For not study situations, where users can reach close to 180 deg on multiple axis, its better to switch to gimbal locked head/torso
        Vector3 _curRawPitchYawRoll = rotation.PitchYawRoll(isUseGimbal: isUseGimbal);

        Vector3 _prevPitchYawRoll = new Vector3(prevTotalPitchYawRoll.x % 360, prevTotalPitchYawRoll.y % 360, prevTotalPitchYawRoll.z % 360);
        Vector3 _fullRotCount = new Vector3((int)(prevTotalPitchYawRoll.x / 360), (int)(prevTotalPitchYawRoll.y / 360), (int)(prevTotalPitchYawRoll.z / 360));

        if (Mathf.Abs(_prevPitchYawRoll.x - _curRawPitchYawRoll.x) > 180) _fullRotCount.x += Mathf.Sign(_prevPitchYawRoll.x);
        if (Mathf.Abs(_prevPitchYawRoll.y - _curRawPitchYawRoll.y) > 180) _fullRotCount.y += Mathf.Sign(_prevPitchYawRoll.y);
        if (Mathf.Abs(_prevPitchYawRoll.z - _curRawPitchYawRoll.z) > 180) _fullRotCount.z += Mathf.Sign(_prevPitchYawRoll.z);

        Vector3 _totalPitchYawRoll = _fullRotCount * 360f + _curRawPitchYawRoll;
        // I don't actually know why i need to flip the toher 2 axis
        if (Mathf.Abs(_prevPitchYawRoll.x - _curRawPitchYawRoll.x) > 180) _totalPitchYawRoll = Vector3.Scale(_totalPitchYawRoll, new Vector3(1, -1, -1));
        if (Mathf.Abs(_prevPitchYawRoll.y - _curRawPitchYawRoll.y) > 180) _totalPitchYawRoll = Vector3.Scale(_totalPitchYawRoll, new Vector3(-1, 1, -1));
        if (Mathf.Abs(_prevPitchYawRoll.z - _curRawPitchYawRoll.z) > 180) _totalPitchYawRoll = Vector3.Scale(_totalPitchYawRoll, new Vector3(-1, -1, 1));
        return _totalPitchYawRoll;
    }

    /**
    public static Vector3 CalTotalAnglesAroundAxis(Vector3 prevTotalAnglesAroundAxis, Quaternion prevRotation, Quaternion curRotation)
    {
        Vector3 _prevDirection = prevRotation * Vector3.forward;
        Vector3 _curDirection = curRotation * Vector3.forward;

        Vector3 _yawNegatedFirstAnglesAroundAxis = Vector3.zero;
        _yawNegatedFirstAnglesAroundAxis.y = prevTotalAnglesAroundAxis.y + _prevDirection.AngleAroundAxis(_curDirection, Vector3.up, isReturnDegrees: true);

        Vector3 _yawNegatedCurDirection = Quaternion.AngleAxis(-_yawNegatedFirstAnglesAroundAxis.y, Vector3.up) * _curDirection;
        Vector3 _yawNegatedPrevDirection = Quaternion.AngleAxis(-prevTotalAnglesAroundAxis.y, Vector3.up) * _prevDirection;
        _yawNegatedFirstAnglesAroundAxis.x = prevTotalAnglesAroundAxis.x - _yawNegatedPrevDirection.AngleAroundAxis(_yawNegatedCurDirection, Vector3.right, isReturnDegrees: true);
        _yawNegatedFirstAnglesAroundAxis.z = -Vector3.up.AngleAroundAxis(Quaternion.AngleAxis(-_yawNegatedFirstAnglesAroundAxis.y, Vector3.up) * curRotation * Vector3.up, Vector3.forward, isReturnDegrees: true);

        return _yawNegatedFirstAnglesAroundAxis;
    }
    **/
    /**
    public static Vector3 CalTotalAnglesAroundAxis(
    Vector3 prevTotalAnglesAroundAxis,
    Quaternion prevRotation,
    Quaternion curRotation,
    Quaternion defaultRotation)
    {
        // Convert world axes into the controller-default-relative space
        Vector3 localUp = Quaternion.Inverse(defaultRotation) * Vector3.up;
        Vector3 localRight = Quaternion.Inverse(defaultRotation) * Vector3.right;
        Vector3 localForward = Quaternion.Inverse(defaultRotation) * Vector3.forward;

        // Forward directions in default-relative space
        Vector3 prevDirection = prevRotation * Vector3.forward;
        Vector3 curDirection = curRotation * Vector3.forward;

        Vector3 totalAngles = Vector3.zero;

        // --- Yaw ---
        totalAngles.y = prevTotalAnglesAroundAxis.y +
                        prevDirection.AngleAroundAxis(curDirection, localUp, isReturnDegrees: true);

        // Remove yaw for pitch calc
        Vector3 yawNegatedCurDirection =
            Quaternion.AngleAxis(-totalAngles.y, localUp) * curDirection;
        Vector3 yawNegatedPrevDirection =
            Quaternion.AngleAxis(-prevTotalAnglesAroundAxis.y, localUp) * prevDirection;

        // --- Pitch ---
        totalAngles.x = prevTotalAnglesAroundAxis.x -
                        yawNegatedPrevDirection.AngleAroundAxis(yawNegatedCurDirection, localRight, isReturnDegrees: true);

        // --- Roll ---
        totalAngles.z = -localUp.AngleAroundAxis(
            Quaternion.AngleAxis(-totalAngles.y, localUp) * curRotation * localUp,
            localForward,
            isReturnDegrees: true);

        return totalAngles;
    }
    **/

    public static float AngleAroundAxis(this Vector3 from, Vector3 to, Vector3 axis, bool isClockwisePositive = true, bool isReturnDegrees = false)
    {
        // If from/to is parallel/antiparallel to axis the cross product is Vector3.zero.
        // Only returns values from -pi to +pi radians

        //TODO: When from.z < 0, pitch flips. and _from needs to be multiplied by 0. Wierd issues with yaw? Unsure impact on rest of project,

        Vector3 _right = Vector3.Cross(axis, from);
        Vector3 _from = Vector3.Cross(_right, axis);// * (from.z < 0 ? -1 : 1);

        return Mathf.Atan2(Vector3.Dot(to, _right), Vector3.Dot(to, _from)) * (isReturnDegrees ? Mathf.Rad2Deg : 1) * (isClockwisePositive ? 1 : -1);
    }

    public static Vector2 Rotate(this Vector2 v, float deltaDeg)
    {
        float _delta = deltaDeg * Mathf.Deg2Rad;
        return new Vector2(
            v.x * Mathf.Cos(_delta) - v.y * Mathf.Sin(_delta),
            v.x * Mathf.Sin(_delta) + v.y * Mathf.Cos(_delta)
        );
    }

    // These dont work
    //public static float YawDisplacement(this Quaternion q) { return Mathf.Asin(2.0f * (q.x * q.z - q.w * q.y)); }
    //public static float PitchDisplacement(this Quaternion q) { return Mathf.Atan2(-2.0f * (q.y * q.z + q.w * q.x), q.w * q.w - q.x * q.x - q.y * q.y + q.z * q.z); }
    //public static float RollDisplacement(this Quaternion q) { return Mathf.Atan2(2.0f * (q.x * q.y + q.w * q.z), q.w * q.w + q.x * q.x - q.y * q.y - q.z * q.z); }

    public static IEnumerator ShowOutline(this MeshRenderer target, Color outlineColor, float outlineWidth, float duration, Outline.Mode outlineMode = Outline.Mode.OutlineAll, Action onComplete = null)
    {
        Outline _outline = target.GetComponent<Outline>();
        bool _oriEnabled;
        if (_outline == null)
        {
            _outline = target.gameObject.AddComponent<Outline>();
            _oriEnabled = false;
        }
        else _oriEnabled = _outline.enabled;
        Color _oriOutlineColor = _outline.OutlineColor;
        float _oriOutlineWidth = _outline.OutlineWidth;
        Outline.Mode _oriOutlineMode = _outline.OutlineMode;

        _outline.enabled = true;
        _outline.OutlineColor = outlineColor;
        _outline.OutlineWidth = outlineWidth;
        _outline.OutlineMode = outlineMode;

        if (duration == Mathf.Infinity || duration == float.MaxValue) yield break;

        yield return new WaitForSeconds(duration);

        _outline.enabled = _oriEnabled;
        _outline.OutlineColor = _oriOutlineColor;
        _outline.OutlineWidth = _oriOutlineWidth;
        _outline.OutlineMode = _oriOutlineMode;

        onComplete();
    }

    /// <summary>
    /// Returns Nth smallest element from the array.
    /// </summary>
    /// <typeparam name="T">The type of the elements of array. Type must implement IComparable(T) interface.</typeparam>
    /// <param name="array">The array to return elemnt from.</param>
    /// <param name="n">Nth element. 0 is smallest element, when array.Length - 1 is largest element.</param>
    /// <returns>N:th smalles element from the array.</returns>
    public static T NthSmallestElement<T>(this T[] array, int n) where T : IComparable<T>
    {
        if (n < 1 || n > array.Length)
            throw new ArgumentOutOfRangeException("n", n, string.Format("n should be between 0 and {0} it was {1}.", array.Length - 1, n));
        if (array.Length == 0)
            throw new ArgumentException("Array is empty.", "array");
        if (array.Length == 1)
            return array[0];

        return QuickSelectSmallest(array, n - 1)[n - 1];
    }

    /// <summary>
    ///  Partially sort array such way that elements before index position n are smaller or equal than elemnt at position n. And elements after n are larger or equal. 
    /// </summary>
    /// <typeparam name="T">The type of the elements of array. Type must implement IComparable(T) interface.</typeparam>
    /// <param name="input">The array which elements are being partially sorted. This array is not modified.</param>
    /// <param name="n">Nth smallest element.</param>
    /// <returns>Partially sorted array.</returns>
    private static T[] QuickSelectSmallest<T>(T[] input, int n) where T : IComparable<T>
    {
        // Let's not mess up with our input array
        // For very large arrays - we should optimize this somehow - or just mess up with our input
        var partiallySortedArray = (T[])input.Clone();

        // Initially we are going to execute quick select to entire array
        var startIndex = 0;
        var endIndex = input.Length - 1;

        // Selecting initial pivot
        // Maybe we are lucky and array is sorted initially?
        int pivotIndex = (int)n;

        // Loop until there is nothing to loop (this actually shouldn't happen - we should find our value before we run out of values)
        var r = new System.Random();
        while (endIndex > startIndex)
        {
            pivotIndex = QuickSelectPartition(partiallySortedArray, startIndex, endIndex, pivotIndex);
            if (pivotIndex == n)
                // We found our n:th smallest value - it is stored to pivot index
                break;
            if (pivotIndex > n)
                // Array before our pivot index have more elements that we are looking for                    
                endIndex = pivotIndex - 1;
            else
                // Array before our pivot index has less elements that we are looking for                    
                startIndex = pivotIndex + 1;

            // Omnipotent beings don't need to roll dices - but we do...
            // Randomly select a new pivot index between end and start indexes (there are other methods, this is just most brutal and simplest)
            pivotIndex = r.Next(startIndex, endIndex);
        }
        return partiallySortedArray;
    }

    /// <summary>
    /// Sort elements in sub array between startIndex and endIndex, such way that elements smaller than or equal with value initially stored to pivot index are before
    /// new returned pivot value index.
    /// </summary>
    /// <typeparam name="T">The type of the elements of array. Type must implement IComparable(T) interface.</typeparam>
    /// <param name="array">The array that is being sorted.</param>
    /// <param name="startIndex">Start index of sub array.</param>
    /// <param name="endIndex">End index of sub array.</param>
    /// <param name="pivotIndex">Pivot index.</param>
    /// <returns>New pivot index. Value that was initially stored to <paramref name="pivotIndex"/> is stored to this newly returned index. All elements before this index are 
    /// either smaller or equal with pivot value. All elements after this index are larger than pivot value.</returns>
    /// <remarks>This method modifies paremater array.</remarks>
    private static int QuickSelectPartition<T>(this T[] array, int startIndex, int endIndex, int pivotIndex) where T : IComparable<T>
    {
        var pivotValue = array[pivotIndex];
        // Initially we just assume that value in pivot index is largest - so we move it to end (makes also for loop more straight forward)
        array.Swap(pivotIndex, endIndex);
        for (var i = startIndex; i < endIndex; i++)
        {
            if (array[i].CompareTo(pivotValue) > 0)
                continue;

            // Value stored to i was smaller than or equal with pivot value - let's move it to start
            array.Swap(i, startIndex);
            // Move start one index forward 
            startIndex++;
        }
        // Start index is now pointing to index where we should store our pivot value from end of array
        array.Swap(endIndex, startIndex);
        return startIndex;
    }

    private static void Swap<T>(this T[] array, int index1, int index2)
    {
        if (index1 == index2)
            return;

        var temp = array[index1];
        array[index1] = array[index2];
        array[index2] = temp;
    }

}

public static class InputActionExtensions
{
    public static bool IsAnyPressed(this IEnumerable<InputActionReference> inputActionsReferences)
    {
        foreach (InputAction _inputActionReference in inputActionsReferences)
        {
            if (_inputActionReference.IsPressed()) return true;
        }
        return false;
    }

    public static bool WasAnyPressedThisFrame(this IEnumerable<InputActionReference> inputActionsReferences)
    {
        foreach (InputActionReference _inputActionReference in inputActionsReferences)
        {
            if (_inputActionReference.action.WasPressedThisFrame()) return true;
        }
        return false;
    }
}

public static class CoroutineUtils
{

    /**
     * Usage: StartCoroutine(CoroutineUtils.Chain(...))
     * For example:
     *     StartCoroutine(CoroutineUtils.Chain(
     *         CoroutineUtils.Do(() => Debug.Log("A")),
     *         CoroutineUtils.WaitForSeconds(2),
     *         CoroutineUtils.Do(() => Debug.Log("B"))));
     */
    public static IEnumerator Chain(MonoBehaviour coroutineRunner, params IEnumerator[] actions)
    {
        foreach (IEnumerator action in actions)
        {
            yield return coroutineRunner.StartCoroutine(action);
        }
    }

    /**
     * Usage: StartCoroutine(CoroutineUtils.DelaySeconds(action, delay))
     * For example:
     *     StartCoroutine(CoroutineUtils.DelaySeconds(
     *         () => DebugUtils.Log("2 seconds past"),
     *         2);
     */
    public static IEnumerator DelaySeconds(Action action, float delay)
    {
        yield return new WaitForSeconds(delay);
        action();
    }

    public static IEnumerator DelaySeconds(Action<object> action, object parameter, float delay)
    {
        yield return new WaitForSeconds(delay);
        action(parameter);
    }

    public static IEnumerator DelaySeconds(Action<List<object>> action, List<object> parameters, float delay)
    {
        yield return new WaitForSeconds(delay);
        action(parameters);
    }

    public static IEnumerator DelayUntil(Action<object> action, object parameters, Func<bool> untilCondition)
    {
        yield return new WaitUntil(untilCondition);
        action(parameters);
    }

    public static IEnumerator DelayUntil(Action<List<object>> action, List<object> parameters, Func<bool> untilCondition)
    {
        yield return new WaitUntil(untilCondition);
        action(parameters);
    }

    public static IEnumerator WaitForSeconds(float time)
    {
        yield return new WaitForSeconds(time);
    }

    public static IEnumerator Do(Action action)
    {
        action();
        yield return 0;
    }


}

public static class RaycastExtension
{
    public static RaycastHit[] ConeCastAll(Vector3 origin, float coneAngularRadius, Vector3 direction, float maxDistance, LayerMask layerMask)
    {
        float maxRadius = 2 * Mathf.Tan(coneAngularRadius * Mathf.Deg2Rad) * maxDistance;
        RaycastHit[] sphereCastHits = Physics.SphereCastAll(origin - new Vector3(0, 0, maxRadius), maxRadius, direction, maxDistance, layerMask);
        List<RaycastHit> coneCastHitList = new List<RaycastHit>();

        if (sphereCastHits.Length > 0)
        {
            for (int i = 0; i < sphereCastHits.Length; i++)
            {
                Vector3 hitPoint = sphereCastHits[i].point;
                Vector3 directionToHit = hitPoint - origin;

                if (Mathf.Abs(Vector3.Angle(direction, directionToHit)) < coneAngularRadius) coneCastHitList.Add(sphereCastHits[i]);
            }
        }

        RaycastHit[] coneCastHits = coneCastHitList.ToArray();

        return coneCastHits;
    }

    public static RaycastHit[] InvertedConeCastAll(Vector3 origin, float coneAngularRadius, Vector3 direction, float maxDistance, LayerMask layerMask)
    {
        float maxRadius = 2 * Mathf.Tan(coneAngularRadius * Mathf.Deg2Rad) * maxDistance;
        RaycastHit[] sphereCastHits = Physics.SphereCastAll(origin - new Vector3(0, 0, maxRadius), maxRadius, direction, maxDistance, layerMask);
        List<RaycastHit> coneCastHitList = new List<RaycastHit>();

        if (sphereCastHits.Length > 0)
        {
            for (int i = 0; i < sphereCastHits.Length; i++)
            {
                Vector3 hitPoint = sphereCastHits[i].point;
                Vector3 directionToHit = hitPoint - (origin + direction * maxDistance);

                if (Mathf.Abs(Vector3.Angle(direction, directionToHit)) < coneAngularRadius) coneCastHitList.Add(sphereCastHits[i]);
            }
        }

        RaycastHit[] coneCastHits = coneCastHitList.ToArray();

        return coneCastHits;
    }

}

public static class RectTransformExtensions
{
    [System.Serializable]
    public struct RectMargin
    {
        public float left, right, top, bottom;
    }

    public static void SetMargin(this RectTransform rectTransform, float? left = null, float? right = null, float? bottom = null, float? top = null)
    {
        if (left != null) rectTransform.offsetMin = new Vector2((float)left, rectTransform.offsetMin.y);
        if (right != null) rectTransform.offsetMax = new Vector2(-(float)right, rectTransform.offsetMax.y);
        if (bottom != null) rectTransform.offsetMin = new Vector2(rectTransform.offsetMin.x, (float)bottom);
        if (top != null) rectTransform.offsetMax = new Vector2(rectTransform.offsetMax.x, -(float)top);
    }

    public static void SetMargin(this RectTransform rectTransform, RectMargin margin)
    {
        rectTransform.SetMargin(margin.left, margin.right, margin.bottom, margin.top);
    }
}

public static class AnimationCurveExtensions
{

    [System.Serializable]
    public enum ExtrapolationType { None, Linear }
    public static float ExtrapolatedEvaluate(this AnimationCurve curve, float time, ExtrapolationType extrapolationType)
    {
        switch (extrapolationType)
        {
            case ExtrapolationType.Linear:
                if (time <= curve.keys[curve.keys.Length - 1].time) return curve.Evaluate(time);

                Keyframe[] _keyframes = curve.keys;
                float _deltaX = _keyframes[_keyframes.Length - 1].time - _keyframes[_keyframes.Length - 2].time;
                float _deltaY = _keyframes[_keyframes.Length - 1].value - _keyframes[_keyframes.Length - 2].value;
                float _gradient = _deltaY / _deltaX;
                return _keyframes[_keyframes.Length - 1].value + _gradient * (time - _keyframes[_keyframes.Length - 1].time);

            case ExtrapolationType.None:
            default:
                return curve.Evaluate(time);
        }
    }
}

public static class TransformExtensions
{
    public static bool IsPrefab(this Transform This)
    {
        if (Application.isEditor && !Application.isPlaying) throw new InvalidOperationException($"IsPrefab() is only allowed in play mode");

        return This.gameObject.scene.buildIndex < 0;
    }
}