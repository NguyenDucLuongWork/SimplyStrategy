using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class BindedDropdown : BindedElement
{
    public DropdownField dropdown;
    public UnityEvent<string> onChange;

    private EventCallback<ChangeEvent<string>> _valueChangedHandler;

    public override void WireUp(VisualElement root)
    {
        Unwire(); // Always clean first

        if (root == null || string.IsNullOrEmpty(elementName))
            return;

        dropdown = root.Q<DropdownField>(elementName);
        if (dropdown != null)
        {
            _valueChangedHandler = evt => onChange?.Invoke(evt.newValue);
            dropdown.RegisterValueChangedCallback(_valueChangedHandler);
        }
        else
        {
            Debug.LogWarning($"[BindedDropdown] Could not find DropdownField named '{elementName}' in the UI.");
        }
    }

    public override void Unwire()
    {
        if (dropdown != null)
        {
            if (_valueChangedHandler != null)
            {
                dropdown.UnregisterValueChangedCallback(_valueChangedHandler);
                _valueChangedHandler = null;
            }
            dropdown = null;
        }
    }
}