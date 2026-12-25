using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public class BindedButton : BindedElement
{
    public Button button;
    public UnityEvent onClick;

    private System.Action _clickHandler;

    public override void WireUp(VisualElement root)
    {
        Unwire(); // Always clean first so we never double-subscribe

        if (root == null || string.IsNullOrEmpty(elementName))
            return;

        button = root.Q<Button>(elementName);
        if (button != null)
        {
            _clickHandler = () => onClick?.Invoke();
            button.clicked += _clickHandler;
        }
        else
        {
            Debug.LogWarning($"[BindedButton] Could not find Button named '{elementName}' in the UI.");
        }
    }

    public override void Unwire()
    {
        if (button != null)
        {
            if (_clickHandler != null)
            {
                button.clicked -= _clickHandler;
                _clickHandler = null;
            }
            button = null;
        }
    }
}