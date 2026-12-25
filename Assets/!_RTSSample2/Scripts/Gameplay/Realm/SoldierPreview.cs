using UnityEngine;

/// <summary>
/// Plays one soldier clip on a prefab, for looking at it in the Editor. The game itself draws soldiers
/// with ArmyRenderer.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshRenderer))]
public class SoldierPreview : MonoBehaviour
{
    [Tooltip("First frame, frame count")]
    public Vector2 clip = new(0, 24);

    private void OnEnable()
    {
        var block = new MaterialPropertyBlock();
        block.SetVector("_Anim", new Vector4(clip.x, clip.y, 0f, 1f));
        GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }
}
