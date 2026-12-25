using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class PanelController : MonoBehaviour
{
    [SerializeField] private string panelName;
    [SerializeField] private bool visibleOnStart = true;

    private VisualElement _panel;

    private void Awake()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;
        _panel = string.IsNullOrEmpty(panelName) ? root : root.Q(panelName);

        if (_panel == null)
            Debug.LogWarning($"PanelController: could not find element '{panelName}'.", this);
    }

    private void Start()
    {
        SetVisible(visibleOnStart);
    }

    public void Show() => SetVisible(true);
    public void Hide() => SetVisible(false);
    public void Toggle() => SetVisible(_panel.style.display == DisplayStyle.None);

    public void SetVisible(bool visible)
    {
        if (_panel == null) return;
        _panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}