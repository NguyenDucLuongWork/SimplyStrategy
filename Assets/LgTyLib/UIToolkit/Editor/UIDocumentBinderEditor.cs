using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(UIDocumentBinder))]
public class UIDocumentBinderEditor : Editor
{
    private string _lastValidationMessage = string.Empty;
    private MessageType _lastValidationType = MessageType.Info;

    public override void OnInspectorGUI()
    {
        UIDocumentBinder binder = (UIDocumentBinder)target;

        if (GUILayout.Button("Bake Binding Elements"))
        {
            Bake(binder);
        }

        EditorGUILayout.Space();

        if (!string.IsNullOrEmpty(_lastValidationMessage))
        {
            EditorGUILayout.HelpBox(_lastValidationMessage, _lastValidationType);
            EditorGUILayout.Space();
        }

        DrawDefaultInspector();
    }

    public void Bake(UIDocumentBinder binder)
    {
        UIDocument uiDocument = binder.GetComponent<UIDocument>();
        if (uiDocument == null || uiDocument.visualTreeAsset == null)
        {
            Debug.LogError("Missing UIDocument or VisualTreeAsset.");
            _lastValidationMessage = "Error: Missing UIDocument or VisualTreeAsset.";
            _lastValidationType = MessageType.Error;
            return;
        }

        VisualElement root = uiDocument.visualTreeAsset.CloneTree();

        UQueryBuilder<VisualElement> tagged = root.Query<VisualElement>(className: "binded-element");

        // === 1. Build lookup of ALL existing bindings ===
        Dictionary<(string elementName, Type type), BindedElement> oldLookup =
            new Dictionary<(string, Type), BindedElement>();

        if (binder.bindedElements != null)
        {
            foreach (var old in binder.bindedElements)
            {
                if (old != null)
                {
                    var key = (old.elementName, old.GetType());
                    if (!oldLookup.ContainsKey(key))
                        oldLookup[key] = old;
                }
            }
        }

        // === 2. Process current UXML elements ===
        List<BindedElement> newResults = new List<BindedElement>();
        HashSet<(string, Type)> seenInUXML = new HashSet<(string, Type)>();
        HashSet<(string, Type)> matchedOldKeys = new HashSet<(string, Type)>();

        List<string> unsupportedList = new List<string>();
        List<string> duplicateList = new List<string>();
        List<string> noNameList = new List<string>();

        tagged.ForEach(el =>
        {
            string name = el.name;

            if (string.IsNullOrEmpty(name))
            {
                noNameList.Add($"[{el.GetType().Name}] (no name set in UXML)");
                return;
            }

            BindedElement newEntry = CreateBindedElement(el, name);

            if (newEntry == null)
            {
                unsupportedList.Add($"[{el.GetType().Name}] name='{name}'");
                return;
            }

            var key = (name, newEntry.GetType());

            if (seenInUXML.Contains(key))
            {
                duplicateList.Add($"name='{name}' ({newEntry.GetType().Name})");
                return;
            }

            seenInUXML.Add(key);

            // Restore old values if name + type still match
            if (oldLookup.TryGetValue(key, out BindedElement oldEntry))
            {
                RestoreBinding(oldEntry, newEntry, el);
                matchedOldKeys.Add(key);
                Debug.Log($"✅ Restored existing binding for [{el.GetType().Name}] name='{name}'");
            }
            else
            {
                Debug.Log($"➕ Created new binding for [{el.GetType().Name}] name='{name}'");
            }

            newResults.Add(newEntry);
        });

        // === 3. Detect removed bindings ===
        List<string> removedList = new List<string>();
        foreach (var oldKey in oldLookup.Keys)
        {
            if (!matchedOldKeys.Contains(oldKey))
            {
                string typeName = oldKey.type.Name.Replace("Binded", "");
                removedList.Add($"{oldKey.elementName} ({typeName})");
            }
        }

        // === 4. Build validation message ===
        string message = $"Bake complete — {newResults.Count} binding(s) created.\n\n";

        bool hasError = duplicateList.Count > 0;
        bool hasWarning = unsupportedList.Count > 0 || removedList.Count > 0 || noNameList.Count > 0;

        if (noNameList.Count > 0)
        {
            message += $"⚠️ Elements with NO NAME (cannot be bound) ({noNameList.Count}):\n";
            foreach (var item in noNameList) message += $"   • {item}\n";
            message += "   (Give them a unique name in the UXML)\n\n";
        }

        if (unsupportedList.Count > 0)
        {
            message += $"⚠️ Unsupported elements skipped ({unsupportedList.Count}):\n";
            foreach (var item in unsupportedList) message += $"   • {item}\n";
            message += "\n";
        }

        if (duplicateList.Count > 0)
        {
            message += $"❌ Duplicate names detected ({duplicateList.Count}) — only the first occurrence was kept:\n";
            foreach (var item in duplicateList) message += $"   • {item}\n";
            message += "\n";
        }

        if (removedList.Count > 0)
        {
            message += $"ℹ️ Previous bindings removed (no longer exist in UXML) ({removedList.Count}):\n";
            foreach (var item in removedList) message += $"   • {item}\n";
            message += "\n";
        }

        if (!hasError && !hasWarning)
            message += "✅ No issues — everything is clean and up to date.";

        _lastValidationMessage = message;
        _lastValidationType = hasError ? MessageType.Error :
                                 hasWarning ? MessageType.Warning :
                                              MessageType.Info;

        binder.bindedElements = newResults.ToArray();
        EditorUtility.SetDirty(binder);

        Debug.Log($"Bake finished. {newResults.Count} element(s) processed.");
    }

    // -------------------------------------------------------------------------
    // Factory — returns the correct BindedElement subclass for a VisualElement
    // -------------------------------------------------------------------------
    private BindedElement CreateBindedElement(VisualElement el, string name)
    {
        switch (el)
        {
            case Button:
                return new BindedButton { elementName = name };

            case Toggle:
                return new BindedToggle { elementName = name };

            case Slider:
                return new BindedSlider { elementName = name };

            case DropdownField:
                return new BindedDropdown { elementName = name };

            case TextField:
                return new BindedTextField { elementName = name };

            case RadioButtonGroup rbg:
                return BuildRadioGroupBinding(rbg, name);

            default:
                return null;
        }
    }

    // -------------------------------------------------------------------------
    // Builds a BindedRadioGroup, pre-populating one RadioOption per child button
    // -------------------------------------------------------------------------
    private BindedRadioGroup BuildRadioGroupBinding(RadioButtonGroup rbg, string groupName)
    {
        var options = new List<RadioOption>();

        rbg.Query<RadioButton>().ForEach(rb =>
        {
            options.Add(new RadioOption
            {
                elementName = rb.name,
                value = rb.name  // default value to name, designer can change it
            });
        });

        return new BindedRadioGroup
        {
            elementName = groupName,
            options = options.ToArray()
        };
    }

    // -------------------------------------------------------------------------
    // Restores serialised data (events, references) from the old binding.
    // For RadioButtonGroup we do a smarter merge so hand-wired events survive
    // even when radio buttons are added or removed in UXML.
    // -------------------------------------------------------------------------
    private void RestoreBinding(BindedElement oldEntry, BindedElement newEntry, VisualElement el)
    {
        if (oldEntry is BindedRadioGroup oldGroup && newEntry is BindedRadioGroup newGroup)
        {
            RestoreRadioGroupBinding(oldGroup, newGroup);
            return;
        }

        // Default: copy all serialised fields via JSON round-trip
        string json = JsonUtility.ToJson(oldEntry);
        JsonUtility.FromJsonOverwrite(json, newEntry);
    }

    // Merges old RadioOptions into the freshly-built ones so wired events survive
    // even when individual radio buttons are added/removed in UXML.
    private void RestoreRadioGroupBinding(BindedRadioGroup oldGroup, BindedRadioGroup newGroup)
    {
        // Restore group-level onSelected event
        newGroup.onSelected = oldGroup.onSelected;

        // Restore options by elementName key
        var oldLookup = new Dictionary<string, RadioOption>();
        if (oldGroup.options != null)
            foreach (var opt in oldGroup.options)
                if (opt != null && !string.IsNullOrEmpty(opt.elementName))
                    oldLookup[opt.elementName] = opt;

        if (newGroup.options == null) return;
        foreach (var newOpt in newGroup.options)
        {
            if (newOpt == null) continue;
            if (oldLookup.TryGetValue(newOpt.elementName, out RadioOption oldOpt))
            {
                newOpt.value = oldOpt.value;
                Debug.Log($"   ↩️  Restored RadioOption '{newOpt.elementName}' value='{newOpt.value}'");
            }
            else
            {
                Debug.Log($"   ➕ New RadioOption '{newOpt.elementName}'");
            }
        }
    }
}