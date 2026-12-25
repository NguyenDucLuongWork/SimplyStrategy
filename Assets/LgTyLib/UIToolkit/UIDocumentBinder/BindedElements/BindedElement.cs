using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[Serializable]
public abstract class BindedElement
{
    public string elementName;

    /// <summary>
    /// Wire up this binding to the live UI at runtime.
    /// </summary>
    public abstract void WireUp(VisualElement root);

    /// <summary>
    /// Unregister all event listeners and clear references.
    /// Safe to call multiple times.
    /// </summary>
    public abstract void Unwire();
}