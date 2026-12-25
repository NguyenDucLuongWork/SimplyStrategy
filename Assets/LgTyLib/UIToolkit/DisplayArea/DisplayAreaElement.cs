using Unity.Properties;
using UnityEngine;
using UnityEngine.UIElements;

[UxmlElement]
public partial class DisplayAreaElement : VisualElement
{
    public DisplayAreaElement()
    {
        style.position = Position.Absolute;
        this.pickingMode = PickingMode.Ignore;

        if (UIManager.Instance == null) return;

        var config = UIManager.Instance.displayAreaConfig;

        this.SetBinding("style.top", new DataBinding
        {
            dataSource = config,
            dataSourcePath = new PropertyPath(nameof(DisplayAreaConfig.top)),
            bindingMode = BindingMode.ToTarget
        });

        this.SetBinding("style.right", new DataBinding
        {
            dataSource = config,
            dataSourcePath = new PropertyPath(nameof(DisplayAreaConfig.right)),
            bindingMode = BindingMode.ToTarget
        });

        this.SetBinding("style.bottom", new DataBinding
        {
            dataSource = config,
            dataSourcePath = new PropertyPath(nameof(DisplayAreaConfig.bottom)),
            bindingMode = BindingMode.ToTarget
        });

        this.SetBinding("style.left", new DataBinding
        {
            dataSource = config,
            dataSourcePath = new PropertyPath(nameof(DisplayAreaConfig.left)),
            bindingMode = BindingMode.ToTarget
        });
    }
}