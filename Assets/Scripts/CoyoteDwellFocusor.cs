using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CoyoteDwellFocusor : MonoBehaviour
{
    [SerializeField] private float gazeDwellFocusDuration = 0.6f; // 0.6s Dwell Time from https://www.iplab.cs.tsukuba.ac.jp/~isomoto/papers/isomoto_imwut2022.pdf

    [Header("Coyote Settings")]
    [SerializeField] private bool isAutoUnfocusFocusedWhenHoverOther = true;

    [Tooltip("Allowed time window not on unfocused target before restarting gaze dwell focus timer.")]
    [SerializeField] private float coyoteFocusDuration = 0.6f;

    [Tooltip("Allowed time window not on focused target before defocusing currenly focused Focusable.")]
    [SerializeField] private float coyoteDefocusDuration = 0.6f;

    private bool isCoyoteFocusTimerStarted, isCoyoteDefocusTimeStarted;
    private float focusGazeDwellStartTime, coyoteFocusStartTime, coyoteDefocusStartTime;

    private IFocusable currentTargeted; // Which Focusable is currently being targeted?
    private IFocusable currentFocused; // Which Focusable is currently focused?
    private IFocusable currentFocusCandidate; // Which Focusable is focused or could be focused soon?

    private void OnDisable()
    {
        currentTargeted = null;
        currentFocusCandidate = null;
        SetFocused(null);
    }
    public void UpdateTargetedFocusable(IFocusable targetedFocusable, Action onSucess = null, Action onSucessEnd = null)
    {
        currentTargeted = targetedFocusable;
        // Focusing Coyote Logic
        if (currentFocusCandidate == currentTargeted)
        {
            if (currentFocusCandidate != null && Time.time - focusGazeDwellStartTime >= gazeDwellFocusDuration) SetFocused(currentFocusCandidate);
        }
        else
        {
            if (currentTargeted == null)
            {
                if (!isCoyoteFocusTimerStarted)
                {
                    coyoteFocusStartTime = Time.time;
                    isCoyoteFocusTimerStarted = true;
                }

                if (Time.time - coyoteFocusStartTime >= coyoteFocusDuration)
                {
                    isCoyoteFocusTimerStarted = false;
                    currentFocusCandidate = null;
                }
            }
            else
            {
                focusGazeDwellStartTime = Time.time;
                isCoyoteFocusTimerStarted = false;
                currentFocusCandidate = currentTargeted;
            }
        }

        // Unfocusing Coyote Logic
        if (currentFocused != null)
        {
            if (currentFocused == currentTargeted) isCoyoteDefocusTimeStarted = false;
            else
            {
                if (currentTargeted == null)
                {
                    if (!isCoyoteDefocusTimeStarted)
                    {
                        coyoteDefocusStartTime = Time.time;
                        isCoyoteDefocusTimeStarted = true;
                    }

                    if (Time.time - coyoteDefocusStartTime >= coyoteDefocusDuration)
                    {
                        isCoyoteFocusTimerStarted = false;
                        SetFocused(null);
                    }
                }
                else if (isAutoUnfocusFocusedWhenHoverOther) SetFocused(null);
            }
        }
    }

    private void SetFocused(IFocusable focusable)
    {
        // This function and `currentFocused` is used instead of inline `IFocusable.CurrentFocus = focusable` so it is slightly more modular in the future.
        // Currently it has a similar behaviour to the following commented out lines.
        // if (currentFocused != null && focusable != currentFocused) currentFocused.Unfocus();
        // if (focusable != null && !focusable.IsFocused) focusable.Focus();
        // currentFocused = focusable;

        IFocusable.CurrentFocus = focusable;
        currentFocused = focusable;
    }

}
