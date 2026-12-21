# Measuring Effective Field of View in Virtual Reality

> **Paper:** Doi Link TBD
> **Authors:** [Redacted for anoynymity]

A Unity VR study that measures the effective FOV a participant can see. 
A small red target moves along one of 8 directions. Depending on the trial, it starts in the periphery and moves inward, or starts near the centre and moves outward. The participant presses a button when the target appears or disappears. Eye tracking checks that the participant keeps the required gaze, and trials that break the rule are repeated.

There are compiled versions of the study for different conditions for the Meta Quest Pro in the releases section.
You will will need to pull the project and change the settings for other headsets/conditions, instructions below.

## Requirements

| | |
|---|---|
| Unity | The version in `ProjectSettings/ProjectVersion.txt` |
| PC | Windows (PC VR) |
| Headset | Any PC VR headset with eye tracking; see [Supported headsets](#supported-headsets) ||

## Supported headsets

Head and controller tracking come from the XR Interaction Toolkit and Input System, so they work on any headset. The headset only changes the eye tracker and the XR plug-in.

| Headset | Eye Data Sampler | XR plug-in (Project Settings → XR Plug-in Management → Windows) |
|---|---|---|
| Meta Quest Pro (default) | `OVREyeDataSampler` | Oculus |
| HTC Vive Pro Eye | `SRanipalEyeDataSampler` | OpenXR (SteamVR runtime) |
| Other OpenXR headsets with eye tracking | `InputActionEyeDataSampler` (experimental) | OpenXR, with the Eye Gaze Interaction profile |

To switch headsets:

1. Select `GameManager/Input Manager` and drag the sampler component you want into the **Eye Data Sampler** field.
2. Enable the XR plug-in for that headset and disable the others.
3. Set up the headset as described below.

**Meta Quest Pro:** connect through Meta Quest Link. In the Meta Quest Link app, turn on **Eye tracking over Meta Quest Link** (Settings → Beta), and allow eye tracking on the headset.

**HTC Vive Pro Eye:** install SteamVR and the VIVE SRanipal runtime, and run eye calibration. On `GameManager/Input Manager`, enable both `SRanipal_Eye_Framework` and `SRanipalEyeDataSampler`.

**Adding a new eye tracker:** create a class that inherits `BaseDataSampler<RawEyeData>` and fills in `RawEyeData`. Use the existing samplers in `Assets/Scripts/DataSamplers/Eye/` as templates.

## Running a session

Select **Study Manager** in the Hierarchy and set these fields on `PsyFOVStudyRunner` before pressing Play:

| Field | Purpose |
|---|---|
| Participant ID | Added to the log file names |
| Data Log Base File Name | Prefix for the log files, e.g. the condition name |
| Force Enable Log Data On Study Start | Leave on so the session is logged |
| Is Start Study | Starts the study on Play (on by default) |

Each trial runs like this:

1. The participant looks ahead. An arrow shows the direction of the next trial and the text shows "Moving Inward" or "Moving Outward".
2. The participant presses a confirm button to start the trial.
3. The target sweeps at a constant speed. The participant presses the confirm button when it appears (inward trial) or disappears (outward trial).
4. A trial is put back in the queue and repeated if:
   - the target reaches the end of its range (**Timeout**)
   - the gaze rule is broken (**FailFixation**). A successful trial that ended within 0.3 s before such a failure is also repeated, to allow for eye-tracking lag.
   - the button is pressed within 5° of the start position (**SuspectedSpam**). This applies only once in a row.

After the last trial, a two-item 7-point questionnaire asks about task difficulty and confidence. The participant chooses with the joystick and confirms with a button. The headset then shows "Trial Ended. Please Inform Person In Charge".

The confirm buttons and joystick are set in the runner's **Confirmation Input Actions** and **Joystick Input**. They point to `Assets/ActionMaps/InputActions.inputactions`.

## Study parameters (scene defaults)

All parameters are on `PsyFOVStudyRunner`, under the **Study Parameters** and **Study Fixations Parameters** groups.

| Parameter | Default |
|---|---|
| Directions (bearings) | 0°, ±45°, ±90°, ±135°, 180° |
| Sweep directions | Inward, Outward |
| Repetitions per bearing | 3 (48 trials; bearing order shuffled within each set) |
| Sweep speed | 4°/s |
| Inward sweep | starts at 70°, times out below 24° |
| Outward sweep | starts at 25°, times out beyond 71° |
| Target | red, 0.8° visual angle, 50 m away |
| Force gaze mode | `NonCentral`: gaze must stay at least 16° from centre |
| Fixation grace period | 0.15 s, so blinks don't fail a trial |

Force gaze mode can also be `Central`, where gaze must stay within 8° of centre and a fixation point is shown, or `None`.

## Data output

Logs are written as CSV to Unity's `Application.persistentDataPath`. On Windows that is
`%USERPROFILE%\AppData\LocalLow\<Company Name>\<Product Name>\`, using the names set in Player Settings.

| File | Contents |
|---|---|
| `(<Base File Name> <Participant ID>)….csv` | One row per sample: timestamps, device info, head and camera pose, left/right/combined eye position and direction, filtered eye direction, IPD, XR rig pose, trial state and event messages |
| `(<Base File Name> <Participant ID>)Trail Only Data….csv` | One row per completed trial attempt: set, bearing, sweep direction, gaze mode, status, start/end time, sweep angle when the trial ended, eye eccentricity when the trial ended |

A date and time is added to each file name, so files are never overwritten.

## Project structure

```
Assets/
  Scenes/PsyFOVFinder.unity
  Scripts/
    Study/StudyRunners/       PsyFOVStudyRunner, BaseStudyRunner
    DataSamplers/             head, eye and controller samplers (one per device type)
    HMDDataManager.cs         combines and filters the samples each frame
    InputManager.cs           chooses which samplers are used
    DataLogger.cs             CSV export
    QuestionnaireRunner.cs    in-headset Likert questionnaire
    HMDCursors/               gaze and head cursors
  Prefabs/, Materials/, Textures/, ActionMaps/
```



