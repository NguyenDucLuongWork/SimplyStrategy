using Unity.Mathematics;
using UnityEngine;

public class ProvinceVisualChunk : MonoBehaviour
{
    [field: SerializeField]
    public float2 ChunkCoord { get; private set; }

    public void Init(int col, int row)
    {
        ChunkCoord = new int2(col, row);
    }
}