using LgTyLib.Core;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class ProvinceVisualManager : BaseSingleton<ProvinceVisualManager>
{
    [Tooltip("Chunk grid: x = columns, y = rows")]
    [SerializeField] private int2 chunkTable;
    [SerializeField] private bool debugDrawChunks = false;

    private int2[] provincesChunk;
    private bool[] visibleChunks;

    public Vector3 cameraCenterToWorld;

    public GameObject provinceVisualPrefab;

    // ──────────────────────────────────────────
    // Init
    // ──────────────────────────────────────────
    public void Init()
    {
        NativeArray<float3> centers = ProvinceDataManager.Instance.provinceDataCollection.centers;
        provincesChunk = new int2[centers.Length];
        visibleChunks = new bool[chunkTable.x * chunkTable.y];

        for (int i = 0; i < centers.Length; i++)
            provincesChunk[i] = WorldToChunk(new Vector3(centers[i].x, centers[i].y, centers[i].z));
    }

    // ──────────────────────────────────────────
    // Core conversion: world → [0,1] map space → chunk
    // ──────────────────────────────────────────

    // Returns normalized [0,1] position within the map bounds.
    // Everything else builds on this.
    public Vector2 WorldToMapNormalized(Vector3 worldPos)
    {
        MapContainer map = MapContainer.Instance;
        Vector3 pivot = map.mapTexturePivotPointInWorld;
        return new Vector2(
            (worldPos.x - pivot.x) / map.mapWidth % 1,
            (worldPos.z - pivot.z) / map.mapLength % 1
        );
    }

    public int2 WorldToChunk(Vector3 worldPos)
    {
        Vector2 t = WorldToMapNormalized(worldPos);
        int col = Mathf.Clamp((int)(t.x * chunkTable.x), 0, chunkTable.x - 1);
        int row = Mathf.Clamp((int)(t.y * chunkTable.y), 0, chunkTable.y - 1);
        return new int2(col, row);
    }

    // ──────────────────────────────────────────
    // Culling: mark 3×3 chunks around camera
    // ──────────────────────────────────────────
    private void UpdateVisibleChunks()
    {
        for (int i = 0; i < visibleChunks.Length; i++)
            visibleChunks[i] = false;

        int2 center = CenterChunk = WorldToChunk(cameraCenterToWorld);

        for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
            {
                int col = center.x + dc;
                int row = center.y + dr;
                if (col < 0 || col >= chunkTable.x) continue;
                if (row < 0 || row >= chunkTable.y) continue;
                visibleChunks[ChunkIndex(col, row)] = true;
            }
    }

    // ──────────────────────────────────────────
    // Public accessors
    // ──────────────────────────────────────────
    public int2 ChunkTable => chunkTable;
    /// <summary>The chunk the camera looks at.</summary>
    public int2 CenterChunk { get; private set; }
    public int ChunkIndex(int col, int row) => row * chunkTable.x + col;
    public int2 GetProvinceChunk(int provinceIndex) => provincesChunk[provinceIndex];

    public bool IsChunkVisible(int col, int row)
    {
        if (visibleChunks == null || visibleChunks.Length == 0) return false;
        if (col < 0 || col >= chunkTable.x || row < 0 || row >= chunkTable.y) return false;
        return visibleChunks[ChunkIndex(col, row)];
    }

    public bool IsProvinceVisible(int provinceIndex)
    {
        int2 chunk = provincesChunk[provinceIndex];
        return IsChunkVisible(chunk.x, chunk.y);
    }

    // ──────────────────────────────────────────
    // Runtime
    // ──────────────────────────────────────────
    private void FixedUpdate()
    {
        UpdateCameraCenterToWorld();
        UpdateVisibleChunks();
    }

    public void UpdateCameraCenterToWorld()
    {
        Camera cam = CameraController.Instance.mainCamera;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Plane ground = new Plane(Vector3.up, Vector3.zero);
        if (ground.Raycast(ray, out float dist))
            cameraCenterToWorld = ray.GetPoint(dist);
    }

    // ──────────────────────────────────────────
    // Debug
    // ──────────────────────────────────────────
    private void OnDrawGizmos()
    {
        if (!debugDrawChunks || visibleChunks == null) return;

        MapContainer map = MapContainer.Instance;
        if (map == null) return;

        Vector3 pivot = map.mapTexturePivotPointInWorld;
        float chunkW = map.mapWidth / chunkTable.x;
        float chunkH = map.mapLength / chunkTable.y;

        for (int row = 0; row < chunkTable.y; row++)
            for (int col = 0; col < chunkTable.x; col++)
            {
                if (!visibleChunks[ChunkIndex(col, row)]) continue;

                Vector3 center = new Vector3(
                    pivot.x + (col + 0.5f) * chunkW,
                    0f,
                    pivot.z + (row + 0.5f) * chunkH
                );
                Vector3 size = new Vector3(chunkW, 0.01f, chunkH);

                Gizmos.color = new Color(1f, 1f, 0f, 0.12f);
                Gizmos.DrawCube(center, size);

                Gizmos.color = new Color(1f, 1f, 0f, 0.85f);
                Gizmos.DrawWireCube(center, size);
            }
    }
}


#if UNITY_EDITOR
[UnityEditor.CustomEditor(typeof(ProvinceVisualManager))]
public class ProvinceVisualManagerEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        ProvinceVisualManager mgr = (ProvinceVisualManager)target;

        GUI.enabled = Application.isPlaying;
        if (GUILayout.Button("Init"))
            mgr.Init();
        GUI.enabled = true;

        if (!Application.isPlaying)
            UnityEditor.EditorGUILayout.HelpBox("Init can only be called in Play Mode.", UnityEditor.MessageType.Info);
    }
}
#endif