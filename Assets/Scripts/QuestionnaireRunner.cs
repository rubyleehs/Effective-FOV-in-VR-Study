using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public class QuestionnaireItem
{
    public string question;
    public List<string> options;
    public int defaultOptionIndex;
    public bool isNumberedOptions;
    [HideInInspector] public int chosenOptionIndex;

    public QuestionnaireItem(string question, List<string> options, int defaultOptionIndex = 0, bool isNumberedOptions = false)
    {
        this.question = question;
        this.options = options;
        this.defaultOptionIndex = defaultOptionIndex;
        this.isNumberedOptions = isNumberedOptions;
        this.chosenOptionIndex = this.defaultOptionIndex;
    }

    public override string ToString()
    {
        return $"| Q: {question} A: ({chosenOptionIndex + 1}) {options[chosenOptionIndex]} |";
    }
}

public class QuestionnaireRunner : MonoBehaviour
{
    [SerializeField] protected TextMeshProUGUI questionTextMesh;
    [SerializeField] protected TextMeshProUGUI optionTextMesh;
    [SerializeField] protected List<InputActionReference> confirmationInputActions;
    [SerializeField] protected InputActionReference joystickInput;
    [SerializeField] protected DataLogger dataLogger;

    public List<QuestionnaireItem> questionnaireItems;


    public IEnumerator RunQuestionnaire(Action<string> responseCallback)
    {
        questionTextMesh.gameObject.SetActive(true);
        optionTextMesh.gameObject.SetActive(true);

        string _output = "";
        for (int i = 0; i < questionnaireItems.Count; i++)
        {
            yield return StartCoroutine(RunQuestion(questionnaireItems[i]));
            _output += questionnaireItems[i].ToString();
            yield return new WaitForEndOfFrame(); yield return new WaitForEndOfFrame(); // Guard against accidental jitter pressing by not checking for input for 2 frames.
            yield return new WaitForEndOfFrame(); yield return new WaitForEndOfFrame(); // Guard against accidental jitter pressing by not checking for input for 2 frames.
        }

        responseCallback(_output);
        questionTextMesh.gameObject.SetActive(false);
        optionTextMesh.gameObject.SetActive(false);
    }

    public IEnumerator RunQuestion(QuestionnaireItem questionnaireItem)
    {
        SetupQuestion(questionnaireItem);
        bool _allowJoystickInput = true;

        while (true)
        {
            UpdateQuestionStyle(questionnaireItem);
            Vector2 _value = joystickInput.action.ReadValue<Vector2>();
            if (_allowJoystickInput)
            {
                if (_value.magnitude > 0.5f)
                {
                    questionnaireItem.chosenOptionIndex = (int)Mathf.Max(0, Mathf.Min(questionnaireItem.options.Count - 1, questionnaireItem.chosenOptionIndex - Mathf.Sign(_value.y)));
                    Debug.Log(questionnaireItem.chosenOptionIndex); //TODO
                    UpdateQuestionStyle(questionnaireItem);
                    _allowJoystickInput = false;
                }

            }
            else if (_value.magnitude <= 0.5f) _allowJoystickInput = true;

            yield return new WaitForEndOfFrame();

            if (confirmationInputActions.WasAnyPressedThisFrame()) break;
        }
    }

    protected void SetupQuestion(QuestionnaireItem questionnaireItem)
    {
        questionnaireItem.chosenOptionIndex = questionnaireItem.defaultOptionIndex;
        UpdateQuestionStyle(questionnaireItem);
        questionTextMesh.gameObject.SetActive(true);
        optionTextMesh.gameObject.SetActive(true);
    }

    protected void UpdateQuestionStyle(QuestionnaireItem questionnaireItem)
    {
        questionTextMesh.text = questionnaireItem.question;
        string _constructedOptionString = "";

        for (int i = 0; i < questionnaireItem.options.Count; i++)
        {
            if (i != 0) _constructedOptionString += "\n";
            if (!questionnaireItem.isNumberedOptions) _constructedOptionString += FormatOptionString(questionnaireItem.options[i], i == questionnaireItem.chosenOptionIndex);
            else _constructedOptionString += FormatOptionString((i + 1).ToString(), i == questionnaireItem.chosenOptionIndex) + (questionnaireItem.options[i].Length > 0 ? $" - {questionnaireItem.options[i]}" : "");
        }
        optionTextMesh.text = _constructedOptionString;
    }

    protected string FormatOptionString(string option, bool isSelected = false)
    {
        if (!isSelected) return option;
        return $"<color=\"red\">{option}</color>";
    }
}
