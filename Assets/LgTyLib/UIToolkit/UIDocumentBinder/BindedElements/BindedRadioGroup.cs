using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class RadioOption
{
    public string elementName;
    public string value;
}

[Serializable]
public class BindedRadioGroup : BindedElement
{
    public RadioButtonGroup radioGroup;
    public UnityEvent onSelected;
    public RadioOption[] options;

    private EventCallback<ChangeEvent<int>> _changeHandler;

    public string SelectedValue => IsValidIndex(radioGroup?.value ?? -1)
        ? options[radioGroup.value].value : null;

    public override void WireUp(VisualElement root)
    {
        Unwire();
        if (root == null || string.IsNullOrEmpty(elementName)) return;

        radioGroup = root.Q<RadioButtonGroup>(elementName);
        if (radioGroup == null)
        {
            Debug.LogWarning($"[BindedRadioGroup] Could not find RadioButtonGroup '{elementName}'.");
            return;
        }

        _changeHandler = (ChangeEvent<int> evt) =>
        {
            if (!IsValidIndex(evt.newValue)) return;
            string raw = options[evt.newValue].value;
            InvokeWithParsedValue(onSelected, raw);
        };

        radioGroup.RegisterValueChangedCallback(_changeHandler);
    }

    public override void Unwire()
    {
        if (radioGroup == null) return;
        if (_changeHandler != null)
        {
            radioGroup.UnregisterValueChangedCallback(_changeHandler);
            _changeHandler = null;
        }
        radioGroup = null;
    }

    private bool IsValidIndex(int i) => options != null && i >= 0 && i < options.Length;

    private void InvokeWithParsedValue(UnityEvent evt, string raw)
    {
        int listenerCount = evt.GetPersistentEventCount();
        for (int i = 0; i < listenerCount; i++)
        {
            UnityEngine.Object target = evt.GetPersistentTarget(i);
            string methodName = evt.GetPersistentMethodName(i);

            if (target == null || string.IsNullOrEmpty(methodName)) continue;

            MethodInfo method = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (method == null) continue;

            ParameterInfo[] parameters = method.GetParameters();

            // No parameter — just invoke
            if (parameters.Length == 0)
            {
                method.Invoke(target, null);
                continue;
            }

            // Parse string value to whatever the method expects
            Type paramType = parameters[0].ParameterType;
            object parsed = ParseValue(raw, paramType);

            if (parsed != null)
                method.Invoke(target, new[] { parsed });
            else
                Debug.LogWarning($"[BindedRadioGroup] Could not parse '{raw}' as {paramType.Name} for {methodName}");
        }
    }

    private object ParseValue(string raw, Type targetType)
    {
        try
        {
            if (targetType == typeof(string)) return raw;
            if (targetType == typeof(int)) return int.Parse(raw);
            if (targetType == typeof(float)) return float.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);
            if (targetType == typeof(double)) return double.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);
            if (targetType == typeof(bool)) return bool.Parse(raw);
            if (targetType == typeof(long)) return long.Parse(raw);
        }
        catch
        {
            // fall through to null
        }
        return null;
    }
}