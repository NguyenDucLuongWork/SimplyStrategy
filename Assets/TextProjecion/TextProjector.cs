using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Put on a TextMeshPro (3D) object. The text is projected along its local +Z.
// For ground text: rotate the object X = 90 so +Z points down and the text reads from above.
[ExecuteAlways, RequireComponent(typeof(TMP_Text))]
public class TextProjector : MonoBehaviour
{
    public static readonly List<TextProjector> Active = new List<TextProjector>();

    public Color tint = Color.white;
    public bool hideSourceText = true;

    struct Glyph { public Vector2 center, size; public Vector4 uv, color; }
    class Batch { public Texture atlas; public Glyph[] glyphs; }

    const int BatchSize = 256;
    static readonly Matrix4x4[] s_mats = new Matrix4x4[BatchSize];
    static readonly Vector4[] s_uv = new Vector4[BatchSize];
    static readonly Vector4[] s_col = new Vector4[BatchSize];
    // Must be created lazily: Unity forbids creating it in a static initializer of a MonoBehaviour.
    static MaterialPropertyBlock s_mpb;
    static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    static readonly int UVRectId = Shader.PropertyToID("_UVRect");
    static readonly int ColorId = Shader.PropertyToID("_GlyphColor");

    TMP_Text _text;
    Renderer _renderer;
    Batch[] _batches = new Batch[0];
    Vector2 _min, _max;

    void OnEnable()
    {
        _text = GetComponent<TMP_Text>();
        _renderer = GetComponent<Renderer>();
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
        Active.Add(this);
        _text.ForceMeshUpdate();
        Rebuild();
        ApplyHide();
    }

    void OnDisable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
        Active.Remove(this);
        if (_renderer) _renderer.enabled = true;
        else if (_text != null && _text.canvasRenderer != null) _text.canvasRenderer.cull = false;
    }

    void OnValidate() { if (isActiveAndEnabled) ApplyHide(); }
    void ApplyHide()
    {
        if (_renderer) _renderer.enabled = !hideSourceText;                              // TextMeshPro (3D)
        else if (_text != null && _text.canvasRenderer != null)
            _text.canvasRenderer.cull = hideSourceText;                                  // TextMeshProUGUI
    }

    void OnTextChanged(Object obj) { if (obj == _text) Rebuild(); }

    // Runs only when the text changes, never per frame.
    void Rebuild()
    {
        var info = _text.textInfo;
        var groups = new Dictionary<int, List<Glyph>>();
        _min = new Vector2(float.MaxValue, float.MaxValue);
        _max = new Vector2(float.MinValue, float.MinValue);
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

        for (int i = 0; i < info.characterCount; i++)
        {
            var ci = info.characterInfo[i];
            if (!ci.isVisible || ci.elementType != TMP_TextElementType.Character) continue;

            // vertex_* positions include the SDF padding, so they line up with the atlas UVs.
            Vector3 bl = ci.vertex_BL.position, tr = ci.vertex_TR.position;
            Color col = ci.vertex_BL.color;
            if (linear) col = col.linear;

            var g = new Glyph
            {
                center = (bl + tr) * 0.5f,
                size = new Vector2(Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y)),
                uv = new Vector4(ci.vertex_BL.uv.x, ci.vertex_BL.uv.y, ci.vertex_TR.uv.x, ci.vertex_TR.uv.y),
                color = new Vector4(col.r, col.g, col.b, col.a)
            };
            _min = Vector2.Min(_min, bl); _max = Vector2.Max(_max, tr);

            int m = ci.materialReferenceIndex; // one batch per atlas (fallback fonts)
            if (!groups.TryGetValue(m, out var list)) groups[m] = list = new List<Glyph>();
            list.Add(g);
        }

        var result = new List<Batch>();
        foreach (var kv in groups)
        {
            var mat = info.meshInfo[kv.Key].material;
            if (mat == null) continue;
            result.Add(new Batch { atlas = mat.mainTexture, glyphs = kv.Value.ToArray() });
        }
        _batches = result.ToArray();
    }

    public void Draw(UnityEngine.Rendering.RasterCommandBuffer cmd, Material mat, Mesh cube,
                     float depth, float startOffset, Plane[] frustum)
    {
        if (_batches.Length == 0 || _min.x > _max.x) return;
        if (s_mpb == null) s_mpb = new MaterialPropertyBlock();

        Matrix4x4 l2w = transform.localToWorldMatrix;
        float z0 = -startOffset;
        float len = depth + startOffset;

        // conservative culling with a bounding sphere
        Vector2 ctr = (_min + _max) * 0.5f;
        Vector3 half = new Vector3((_max.x - _min.x) * 0.5f, (_max.y - _min.y) * 0.5f, len * 0.5f);
        Vector3 wc = transform.TransformPoint(new Vector3(ctr.x, ctr.y, z0 + len * 0.5f));
        Vector3 s = transform.lossyScale;
        float r = half.magnitude * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        if (!GeometryUtility.TestPlanesAABB(frustum, new Bounds(wc, Vector3.one * (r * 2f)))) return;

        Vector4 tintV = tint;
        for (int b = 0; b < _batches.Length; b++)
        {
            var batch = _batches[b];
            for (int start = 0; start < batch.glyphs.Length; start += BatchSize)
            {
                int n = Mathf.Min(BatchSize, batch.glyphs.Length - start);
                for (int k = 0; k < n; k++)
                {
                    ref var g = ref batch.glyphs[start + k];
                    s_mats[k] = l2w * Matrix4x4.TRS(
                        new Vector3(g.center.x, g.center.y, z0 + len * 0.5f),
                        Quaternion.identity,
                        new Vector3(g.size.x, g.size.y, len));
                    s_uv[k] = g.uv;
                    s_col[k] = Vector4.Scale(g.color, tintV);
                }
                s_mpb.Clear();
                s_mpb.SetTexture(MainTexId, batch.atlas);
                s_mpb.SetVectorArray(UVRectId, s_uv);
                s_mpb.SetVectorArray(ColorId, s_col);
                cmd.DrawMeshInstanced(cube, 0, mat, 0, s_mats, n, s_mpb);
            }
        }
    }
}