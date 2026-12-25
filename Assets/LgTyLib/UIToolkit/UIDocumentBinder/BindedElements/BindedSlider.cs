using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class BindedSlider : BindedElement
{
    public Slider slider;
    public UnityEvent<float> onValueChange;

    private EventCallback<ChangeEvent<float>> _valueChangedHandler;

    public override void WireUp(VisualElement root)
    {
        Unwire(); // Always clean first

        if (root == null || string.IsNullOrEmpty(elementName))
            return;

        slider = root.Q<Slider>(elementName);
        if (slider != null)
        {
            _valueChangedHandler = evt => onValueChange?.Invoke(evt.newValue);
            slider.RegisterValueChangedCallback(_valueChangedHandler);
        }
        else
        {
            Debug.LogWarning($"[BindedSlider] Could not find Slider named '{elementName}' in the UI.");
        }
    }

    public override void Unwire()
    {
        if (slider != null)
        {
            if (_valueChangedHandler != null)
            {
                slider.UnregisterValueChangedCallback(_valueChangedHandler);
                _valueChangedHandler = null;
            }
            slider = null;
        }
    }
}