using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Draws the cities of the chunks around the camera in GPU-instanced batches: one draw call per model
/// and 250 cities, without a GameObject per city.
/// </summary>
public class ProvinceVisualContainer : MonoBehaviour
{
    [SerializeField] private bool visualDebug;

    private struct City { public int province; public Matrix4x4 place; }

    private sealed class Batch
    {
        public readonly Matrix4x4[] places = new Matrix4x4[BatchSize];
        public readonly Vector4[] colors = new Vector4[BatchSize];
        public int count;
    }

    private const int BatchSize = 250;
    private static readonly int TeamColor = Shader.PropertyToID("_TeamColor");

    private Dictionary<int, List<int>> _chunkToProvinces;
    private readonly List<City> _cities = new();
    private readonly Batch[] _batches = { new(), new(), new() }; // village, town, city
    private int2 _shownChunk = new(-1, -1);
    private ProvinceVisual _look;
    private MaterialPropertyBlock _block;

    /// <summary>Cities drawn in the last frame.</summary>
    public int Drawn { get; private set; }

    private void Start()
    {
        ProvinceVisualManager mgr = ProvinceVisualManager.Instance;
        _look = mgr.provinceVisualPrefab.GetComponent<ProvinceVisual>();
        _block = new MaterialPropertyBlock();
        _chunkToProvinces = new Dictionary<int, List<int>>();
        int count = ProvinceDataManager.Instance.provinceDataCollection.centers.Length;
        for (int i = 0; i < count; i++)
        {
            if (!GameplayManager.Instance.IsLand(i)) continue; // no cities in the sea
            int2 chunk = mgr.GetProvinceChunk(i);
            int index = mgr.ChunkIndex(chunk.x, chunk.y);
            if (!_chunkToProvinces.TryGetValue(index, out var list)) _chunkToProvinces[index] = list = new List<int>();
            list.Add(i);
        }
    }

    private void LateUpdate()
    {
        if (_chunkToProvinces == null) return;
        ProvinceVisualManager mgr = ProvinceVisualManager.Instance;
        if (!mgr.CenterChunk.Equals(_shownChunk)) CollectCities(mgr);

        GameplayManager game = GameplayManager.Instance;
        Matrix4x4 view = CameraController.Instance.mainCamera.cullingMatrix;
        Drawn = 0;
        foreach (City city in _cities)
        {
            // Skip what is outside the screen, with some room for the size of a city.
            Vector4 at = view * new Vector4(city.place.m03, city.place.m13, city.place.m23, 1f);
            float edge = at.w + 0.3f;
            if (at.w <= 0f || at.x < -edge || at.x > edge || at.y < -edge || at.y > edge) continue;

            int size = _look.SizeOf(game.Development(city.province), game.NationAt(city.province).capital == city.province);
            Batch batch = _batches[size];
            if (batch.count == BatchSize) Draw(size);
            batch.places[batch.count] = city.place;
            batch.colors[batch.count] = game.nations[game.Controller(city.province)].color.linear * 1.5f;
            batch.count++;
            Drawn++;
        }
        for (int size = 0; size < _batches.Length; size++) Draw(size);
    }

    private void CollectCities(ProvinceVisualManager mgr)
    {
        _shownChunk = mgr.CenterChunk;
        _cities.Clear();
        int2 table = mgr.ChunkTable;
        for (int row = _shownChunk.y - 1; row <= _shownChunk.y + 1; row++)
            for (int col = _shownChunk.x - 1; col <= _shownChunk.x + 1; col++)
            {
                if (row < 0 || row >= table.y || col < 0 || col >= table.x) continue;
                if (!_chunkToProvinces.TryGetValue(mgr.ChunkIndex(col, row), out var provinces)) continue;
                foreach (int p in provinces)
                {
                    float3 c = ProvinceDataManager.Instance.provinceDataCollection.centers[p];
                    _cities.Add(new City { province = p, place = _look.PlaceOf(transform.TransformPoint(c), p) });
                }
            }
    }

    private void Draw(int size)
    {
        Batch batch = _batches[size];
        if (batch.count == 0) return;
        _block.SetVectorArray(TeamColor, batch.colors);
        var rp = new RenderParams(_look.Material)
        {
            matProps = _block,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            worldBounds = new Bounds(new Vector3(180f, 0f, 0f), new Vector3(800f, 40f, 400f))
        };
        Graphics.RenderMeshInstanced(rp, _look.MeshOf(size), 0, batch.places, batch.count);
        batch.count = 0;
    }

    // ──────────────────────────────────────────
    // Debug Gizmos
    // ──────────────────────────────────────────
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!visualDebug) return;
        if (MapContainer.Instance == null) return;
        if (ProvinceVisualManager.Instance == null) return;
        DrawChunkGrid();
    }

    private void DrawChunkGrid()
    {
        ProvinceVisualManager mgr = ProvinceVisualManager.Instance;
        MapContainer map = MapContainer.Instance;
        int2 chunkTable = mgr.ChunkTable;
        float W = map.mapWidth;
        float H = map.mapLength;
        float chunkW = W / chunkTable.x;
        float chunkH = H / chunkTable.y;
        Vector3 pivot = map.mapTexturePivotPointInWorld + transform.position;
        float y = pivot.y;

        Gizmos.color = new Color(1f, 1f, 0f, 0.6f);

        for (int col = 0; col <= chunkTable.x; col++)
            Gizmos.DrawLine(
                new Vector3(pivot.x + col * chunkW, y, pivot.z),
                new Vector3(pivot.x + col * chunkW, y, pivot.z + H));

        for (int row = 0; row <= chunkTable.y; row++)
            Gizmos.DrawLine(
                new Vector3(pivot.x, y, pivot.z + row * chunkH),
                new Vector3(pivot.x + W, y, pivot.z + row * chunkH));

        int2 camChunk = mgr.WorldToChunk(mgr.cameraCenterToWorld);

        for (int row = 0; row < chunkTable.y; row++)
        {
            for (int col = 0; col < chunkTable.x; col++)
            {
                Vector3 center = new Vector3(
                    pivot.x + (col + 0.5f) * chunkW, y,
                    pivot.z + (row + 0.5f) * chunkH);
                Vector3 size = new Vector3(chunkW, 0.1f, chunkH);

                bool isCamChunk = col == camChunk.x && row == camChunk.y;
                bool isVisible = mgr.IsChunkVisible(col, row);

                if (isCamChunk)
                {
                    Gizmos.color = new Color(0f, 1f, 0.4f, 0.15f);
                    Gizmos.DrawCube(center, size);
                    Gizmos.color = new Color(0f, 1f, 0.4f, 0.8f);
                    Gizmos.DrawWireCube(center, size);
                }
                else if (isVisible)
                {
                    Gizmos.color = new Color(1f, 1f, 0f, 0.12f);
                    Gizmos.DrawCube(center, size);
                    Gizmos.color = new Color(1f, 1f, 0f, 0.75f);
                    Gizmos.DrawWireCube(center, size);
                }

                Gizmos.color = new Color(1f, 1f, 0f, 0.4f);
                Handles.Label(center,
                    $"Chunk ({col},{row})\nIdx:{mgr.ChunkIndex(col, row)}");
            }
        }
    }
#endif
}