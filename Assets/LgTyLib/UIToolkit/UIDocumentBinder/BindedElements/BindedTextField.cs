using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class BindedTextField : BindedElement
{
    public TextField textField;
    public UnityEvent<string> onValueChange;

    private EventCallback<ChangeEvent<string>> _valueChangedHandler;

    public override void WireUp(VisualElement root)
    {
        Unwire(); // Always clean first

        if (root == null || string.IsNullOrEmpty(elementName))
            return;

        textField = root.Q<TextField>(elementName);
        if (textField != null)
        {
            _valueChangedHandler = evt => onValueChange?.Invoke(evt.newValue);
            textField.RegisterValueChangedCallback(_valueChangedHandler);
        }
        else
        {
            Debug.LogWarning($"[BindedTextField] Could not find TextField named '{elementName}' in the UI.");
        }
    }

    public override void Unwire()
    {
        if (textField != null)
        {
            if (_valueChangedHandler != null)
            {
                textField.UnregisterValueChangedCallback(_valueChangedHandler);
                _valueChangedHandler = null;
            }
            textField = null;
        }
    }
}