using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class BindedToggle : BindedElement
{
    public Toggle toggle;
    public UnityEvent<bool> onToggle;

    private EventCallback<ChangeEvent<bool>> _valueChangedHandler;

    public override void WireUp(VisualElement root)
    {
        Unwire(); // Always clean first

        if (root == null || string.IsNullOrEmpty(elementName))
            return;

        toggle = root.Q<Toggle>(elementName);
        if (toggle != null)
        {
            _valueChangedHandler = evt => onToggle?.Invoke(evt.newValue);
            toggle.RegisterValueChangedCallback(_valueChangedHandler);
        }
        else
        {
            Debug.LogWarning($"[BindedToggle] Could not find Toggle named '{elementName}' in the UI.");
        }
    }

    public override void Unwire()
    {
        if (toggle != null)
        {
            if (_valueChangedHandler != null)
            {
                toggle.UnregisterValueChangedCallback(_valueChangedHandler);
                _valueChangedHandler = null;
            }
            toggle = null;
        }
    }
}