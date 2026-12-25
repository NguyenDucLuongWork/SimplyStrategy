using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Attach to a GameObject with a UIDocument component (NOT PanelRenderer).
/// Use this to verify whether dataSource bindings work via the classic UIDocument path.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class UIDocumentDataSourceDebugger : MonoBehaviour
{
    private UIDocument uiDocument;

    private void Awake()
    {
        uiDocument = GetComponent<UIDocument>();
    }

    private void OnEnable()
    {
        // UIDocument root is ready by OnEnable
        var root = uiDocument.rootVisualElement;
        if (root == null)
        {
            Debug.LogError("[UIDocumentDataSourceDebugger] rootVisualElement is null.");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("=== UIDocumentDataSourceDebugger ===");
        sb.AppendLine($"UIDocument sourceAsset: {uiDocument.visualTreeAsset?.name ?? "NULL"}");
        sb.AppendLine();

        sb.AppendLine("--- Elements WITH dataSource ---");
        bool found = false;
        WalkTree(root, sb, depth: 0, ref found);

        if (!found)
            sb.AppendLine("  (none found - no element has a dataSource assigned)");

        Debug.Log(sb.ToString());
    }

    private static void WalkTree(VisualElement el, StringBuilder sb, int depth, ref bool found)
    {
        if (el.dataSource != null)
        {
            found = true;
            string indent = new string(' ', depth * 2);
            string dsPath = el.dataSourcePath.ToString();
            if (string.IsNullOrEmpty(dsPath)) dsPath = "(none)";

            sb.AppendLine($"{indent}[{el.GetType().Name}] name='{el.name}'" +
                          $"\n{indent}  dataSource type : {el.dataSource.GetType().Name}" +
                          $"\n{indent}  dataSource value: {el.dataSource}" +
                          $"\n{indent}  dataSourcePath  : {dsPath}");
        }

        foreach (var child in el.Children())
            WalkTree(child, sb, depth + 1, ref found);
    }
}