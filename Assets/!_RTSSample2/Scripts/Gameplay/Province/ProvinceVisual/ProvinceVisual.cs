using UnityEngine;

/// <summary>
/// How the city on a province looks: its models, size and material. The prefab only holds these settings;
/// ProvinceVisualContainer draws all cities together in instanced batches.
/// </summary>
public class ProvinceVisual : MonoBehaviour
{
    [SerializeField] private MeshFilter meshFilter;
    [SerializeField] private MeshRenderer meshRenderer;
    [SerializeField] private Mesh small, medium, large;
    [SerializeField] private float mediumDevelopment = 3f;
    [SerializeField] private float largeDevelopment = 6.5f;

    public Material Material => meshRenderer.sharedMaterial;

    public Mesh MeshOf(int size) => size == 2 ? large : size == 1 ? medium : small;

    /// <summary>0 = village, 1 = town, 2 = city. Bigger provinces get bigger cities.</summary>
    public int SizeOf(float development, bool capital) =>
        capital || development >= largeDevelopment ? 2 : development >= mediumDevelopment ? 1 : 0;

    public Matrix4x4 PlaceOf(Vector3 center, int province)
    {
        Transform model = meshFilter.transform;
        // A fixed turn per province keeps the map from looking stamped.
        Quaternion turn = Quaternion.Euler(0f, province * 137 % 360, 0f);
        Vector3 offset = model == transform ? Vector3.zero : Vector3.Scale(model.localPosition, transform.localScale);
        return Matrix4x4.TRS(center + offset, turn, model.lossyScale);
    }
}
