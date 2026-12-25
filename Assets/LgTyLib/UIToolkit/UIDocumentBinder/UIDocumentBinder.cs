using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class UIDocumentBinder : MonoBehaviour
{
    [SerializeReference]
    public BindedElement[] bindedElements;

    private void OnEnable()
    {
        WireUp();
    }

    private void OnDisable()
    {
        Unwire();
    }

    public void WireUp()
    {
        UIDocument uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null || uiDocument.rootVisualElement == null)
        {
            Debug.LogWarning("UIDocumentBinder: No UIDocument or rootVisualElement found.");
            return;
        }

        VisualElement root = uiDocument.rootVisualElement;
        foreach (var binding in bindedElements)
        {
            binding?.WireUp(root);
        }
    }

    /// <summary>
    /// Removes all event listeners. Call this when the UI is no longer needed
    /// (automatically called in OnDisable).
    /// </summary>
    public void Unwire()
    {
        foreach (var binding in bindedElements)
        {
            binding?.Unwire();
        }
    }
}