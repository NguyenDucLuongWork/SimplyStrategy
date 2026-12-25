using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public class BuildingManager : MonoBehaviour
{
    public List<Building> buildings = new();

    [Header("Snap Settings")]
    public LayerMask snapMask = ~0;
    public float rayStartHeight = 100f;
    public float maxRayDistance = 1000f;
    [Tooltip("XZ grouping precision so all vertices in a column get the same offset")]
    public float columnPrecision = 0.001f;

    [Header("Baked (auto-generated)")]
    public Texture2D snapTexture;
    public float divisor = 1f;

#if UNITY_EDITOR
    const string TexturePath = "Assets/BuildingSnapTexture.asset";
#endif

    static readonly int SnapTexProp = Shader.PropertyToID("_SnapTex");
    static readonly int RowProp = Shader.PropertyToID("_Row");
    static readonly int DivisorProp = Shader.PropertyToID("_Divisor");

    static readonly RaycastHit[] hitBuffer = new RaycastHit[32];
    MaterialPropertyBlock block;

    void OnEnable() => ApplyToBuildings();

    [ContextMenu("Snap")]
    public void Snap()
    {
        if (buildings == null || buildings.Count == 0)
        {
            Debug.LogError("Buildings list is empty!");
            return;
        }

        Physics.SyncTransforms();

        // Id = row in texture
        for (int i = 0; i < buildings.Count; i++)
            if (buildings[i] != null) buildings[i].SetId(i);

        // ---------- Pass 1: compute snapped vertices ----------
        var snapped = new Vector3[buildings.Count][];
        int maxVertexCount = 0;
        float maxValue = 0f;

        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null) continue;

            MeshFilter mf = b.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            Vector3[] s = SnapVertices(b, mf.sharedMesh.vertices);
            snapped[i] = s;
            maxVertexCount = Mathf.Max(maxVertexCount, s.Length);

            foreach (Vector3 v in s)
                maxValue = Mathf.Max(maxValue, Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        }

        if (maxVertexCount == 0)
        {
            Debug.LogError("No valid buildings (need MeshFilter + mesh).");
            return;
        }

        divisor = 1f;
        while (maxValue > divisor) divisor *= 10f;

        // ---------- Create / resize texture ----------
        int width = maxVertexCount;
        int height = buildings.Count;
        snapTexture = GetOrCreateTexture(width, height);

        // ---------- Pass 2: write ----------
        var pixels = new Color[width * height];
        for (int row = 0; row < height; row++)
        {
            if (snapped[row] == null) continue;
            for (int v = 0; v < snapped[row].Length; v++)
            {
                Vector3 p = snapped[row][v] / divisor;
                pixels[row * width + v] = new Color(p.x, p.y, p.z, 1f);
            }
        }

        snapTexture.SetPixels(pixels);
        snapTexture.Apply(false, false);

#if UNITY_EDITOR
        EditorUtility.SetDirty(snapTexture);
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();
#endif

        ApplyToBuildings();

        Debug.Log($"Snapped. Buildings: {height}, Texture: {width}x{height}, Divisor: {divisor}, Range: ±{maxValue}");
    }

    // Pushes texture / divisor / row to every building (keeps existing _Color etc.)
    void ApplyToBuildings()
    {
        if (snapTexture == null || buildings == null) return;
        block ??= new MaterialPropertyBlock();

        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null) continue;

            Renderer r = b.GetComponentInChildren<Renderer>();
            if (r == null) continue;

            r.GetPropertyBlock(block);
            block.SetTexture(SnapTexProp, snapTexture);
            block.SetFloat(RowProp, b.Id);
            block.SetFloat(DivisorProp, divisor);
            r.SetPropertyBlock(block);
        }
    }

    Texture2D GetOrCreateTexture(int width, int height)
    {
        Texture2D tex = snapTexture;

#if UNITY_EDITOR
        if (tex == null)
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
#endif

        if (tex == null)
        {
            // linear = true -> no sRGB
            tex = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
#if UNITY_EDITOR
            AssetDatabase.CreateAsset(tex, TexturePath);
#endif
        }
        else if (tex.width != width || tex.height != height || tex.format != TextureFormat.RGBAFloat)
        {
            tex.Reinitialize(width, height, TextureFormat.RGBAFloat, false);
        }

        tex.name = "BuildingSnapTexture";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    // Returns snapped LOCAL-space vertices (same count/order as input)
    Vector3[] SnapVertices(Building building, Vector3[] localVerts)
    {
        Transform t = building.transform;

        var world = new Vector3[localVerts.Length];
        float baseY = float.MaxValue;
        float topY = float.MinValue;

        for (int i = 0; i < localVerts.Length; i++)
        {
            world[i] = t.TransformPoint(localVerts[i]);
            baseY = Mathf.Min(baseY, world[i].y);
            topY = Mathf.Max(topY, world[i].y);
        }

        float rayStartY = topY + rayStartHeight;
        var columnOffset = new Dictionary<Vector2Int, float>();
        var result = new Vector3[localVerts.Length];

        for (int i = 0; i < world.Length; i++)
        {
            var key = new Vector2Int(
                Mathf.RoundToInt(world[i].x / columnPrecision),
                Mathf.RoundToInt(world[i].z / columnPrecision));

            if (!columnOffset.TryGetValue(key, out float offset))
            {
                offset = 0f;
                if (RaycastDown(t, world[i].x, world[i].z, rayStartY, out float groundY))
                    offset = groundY - baseY;
                columnOffset[key] = offset;
            }

            Vector3 p = world[i];
            p.y += offset;
            result[i] = t.InverseTransformPoint(p);
        }

        return result;
    }

    bool RaycastDown(Transform self, float x, float z, float startY, out float groundY)
    {
        groundY = 0f;
        var origin = new Vector3(x, startY, z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuffer, maxRayDistance,
            snapMask, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.transform == self || hit.transform.IsChildOf(self)) continue;

            if (hit.distance < best)
            {
                best = hit.distance;
                groundY = hit.point.y;
                found = true;
            }
        }

        return found;
    }
}