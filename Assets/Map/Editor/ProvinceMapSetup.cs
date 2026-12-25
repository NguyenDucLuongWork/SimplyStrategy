using System.IO;
using UnityEditor;
using UnityEngine;

// Put in an Editor folder.
public class ProvinceMapSetup : EditorWindow
{
    Material material;
    Texture2D idTex, colorTex, palette;

    Color borderColor = Color.black;
    float borderWidth = 2f;
    Color groupBorderColor = Color.white;
    float groupBorderWidth = 4f;
    float warpAmount = 0.7f, warpWavelength = 6f, widthVar = 0.25f, widthWavelength = 24f;

    [MenuItem("Tools/Province Map Setup")]
    static void Open() => GetWindow<ProvinceMapSetup>("Province Map Setup");

    void OnGUI()
    {
        material = (Material)EditorGUILayout.ObjectField("Material", material, typeof(Material), false);

        EditorGUILayout.LabelField("Textures", EditorStyles.boldLabel);
        // label
        idTex = Tex("Id2 (R=id>>8, G=id&255, A=color idx)", idTex);
        colorTex = Tex("Color mask RGBA (R=0 G=1 B=2 A=3, all 0 = 4)", colorTex);
        palette = Tex("Palette 8192x1 (optional)", palette);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Shader params", EditorStyles.boldLabel);
        borderColor = EditorGUILayout.ColorField("Province border color", borderColor);
        borderWidth = EditorGUILayout.Slider("Province border width (px)", borderWidth, 0f, 12f);
        groupBorderColor = EditorGUILayout.ColorField("Group border color", groupBorderColor);
        groupBorderWidth = EditorGUILayout.Slider("Group border width (px)", groupBorderWidth, 0f, 12f);
        warpAmount = EditorGUILayout.Slider("Edge wobble amplitude (texels)", warpAmount, 0f, 3f);
        warpWavelength = EditorGUILayout.Slider("Edge wobble wavelength (texels)", warpWavelength, 1f, 64f);
        widthVar = EditorGUILayout.Slider("Width variation", widthVar, 0f, 0.9f);
        widthWavelength = EditorGUILayout.Slider("Width wavelength (texels)", widthWavelength, 2f, 256f);

        // help box text
        EditorGUILayout.HelpBox(
            "Bake: per texel, argmax of the color mask (all 0 = color 4) = color of that id, written to the A channel " +
            "of a new *_C.png (the original is untouched). Only ONE id texture is needed now: " +
            "the shader offsets uv itself, so the 4 texels share a cache line.",
            MessageType.Info);

        using (new EditorGUI.DisabledScope(!idTex || !colorTex))
        {
            if (GUILayout.Button("1. Bake color index into B channel")) Bake();
        }
        if (GUILayout.Button("2. Apply import settings")) ApplyImport();
        using (new EditorGUI.DisabledScope(material == null))
        {
            if (GUILayout.Button("3. Assign to material")) Assign();
        }
    }

    static Texture2D Tex(string label, Texture2D t) =>
        (Texture2D)EditorGUILayout.ObjectField(label, t, typeof(Texture2D), false);

    // ---------- bake ----------
    static Color32[] Read(Texture2D t, out int w, out int h)
    {
        string path = AssetDatabase.GetAssetPath(t);
        var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        if (!tmp.LoadImage(File.ReadAllBytes(path), false))
        {
            Debug.LogError("Cannot read (needs PNG): " + path);
            w = h = 0; return null;
        }
        w = tmp.width; h = tmp.height;
        var px = tmp.GetPixels32();
        DestroyImmediate(tmp);
        return px;
    }

    static int Argmax(Color32 c)
    {
        if (c.r < 128 && c.g < 128 && c.b < 128 && c.a < 128) return 4;   // all 0 = 5th color
        int k = 0; int b = c.r;
        if (c.g > b) { b = c.g; k = 1; }
        if (c.b > b) { b = c.b; k = 2; }
        if (c.a > b) { k = 3; }
        return k;
    }

    static int DecodeId(Color32 c) => c.r * 256 + c.g;

    void Bake()
    {
        int w, h, cw, ch;
        var idPx = Read(idTex, out w, out h);
        var colPx = Read(colorTex, out cw, out ch);
        if (idPx == null || colPx == null) return;
        if (w != cw || h != ch)
        {
            Debug.LogError($"Size mismatch: id {w}x{h}, color {cw}x{ch}");
            return;
        }

        // mask sanity: every texel must be one-hot (sum 255) or (0,0,0,0) = 5th color
        int notOneHot = 0;
        for (int i = 0; i < colPx.Length; i++)
        {
            var m = colPx[i];
            int sum = m.r + m.g + m.b + m.a;
            int mx = Mathf.Max(Mathf.Max(m.r, m.g), Mathf.Max(m.b, m.a));
            if (!(sum == 0 || (sum == 255 && mx == 255))) notOneHot++;
        }
        if (notOneHot > 0)
            Debug.LogWarning($"{notOneHot} mask texels are not one-hot or (0,0,0,0). Check the exporter (antialiasing, or RGB cleared where alpha = 0).");

        // id -> color index
        var lut = new byte[65536];
        var seen = new bool[65536];
        int conflicts = 0;
        for (int i = 0; i < idPx.Length; i++)
        {
            int id = DecodeId(idPx[i]);
            int c = Argmax(colPx[i]);
            if (!seen[id]) { seen[id] = true; lut[id] = (byte)c; }
            else if (lut[id] != c) conflicts++;
        }
        int fifth = 0;
        for (int i = 0; i < lut.Length; i++) if (seen[i] && lut[i] == 4) fifth++;
        Debug.Log($"Provinces using the 5th color (0,0,0,0): {fifth}");
        if (conflicts > 0)
            Debug.LogWarning($"{conflicts} texels whose mask color differs from their id's color (mask does not match id map?).");

        // validate: edge-adjacent texels with different ids must have different colors
        int bad = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = DecodeId(idPx[y * w + x]);
                if (x + 1 < w)
                {
                    int b = DecodeId(idPx[y * w + x + 1]);
                    if (a != b && lut[a] == lut[b]) bad++;
                }
                if (y + 1 < h)
                {
                    int b = DecodeId(idPx[(y + 1) * w + x]);
                    if (a != b && lut[a] == lut[b]) bad++;
                }
            }
        if (bad > 0) Debug.LogWarning($"{bad} adjacent texel pairs with different id but SAME color: the coloring tool has a problem.");
        else Debug.Log("Adjacency check OK: 4 coloring is valid.");

        // write A (was: write B)
        for (int i = 0; i < idPx.Length; i++)
        {
            var c = idPx[i];
            c.a = lut[DecodeId(c)];
            idPx[i] = c;
        }
        string path = AssetDatabase.GetAssetPath(idTex);
        string outPath = Path.ChangeExtension(path, null) + "_C.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        tex.SetPixels32(idPx);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        DestroyImmediate(tex);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        idTex = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);

        ApplyImport();
        Debug.Log("Bake done: " + outPath);
    }

    // ---------- import ----------
    void ApplyImport()
    {
        Set(idTex, FilterMode.Point);
        Set(palette, FilterMode.Point);
        Set(colorTex, FilterMode.Bilinear);
    }

    static void Set(Texture2D tex, FilterMode filter)
    {
        if (tex == null) return;
        var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Default;
        imp.sRGBTexture = false;
        imp.mipmapEnabled = false;
        imp.isReadable = false;
        imp.alphaIsTransparency = false;
        imp.filterMode = filter;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.maxTextureSize = 16384;
        imp.SaveAndReimport();
    }

    // ---------- material ----------
    void Assign()
    {
        Undo.RecordObject(material, "Assign province data");

        material.SetTexture("_IdTex", idTex);
        material.SetTexture("_ColorTex", colorTex);
        material.SetTexture("_PaletteTex", palette);
        material.SetFloat("_UsePalette", palette ? 1f : 0f);

        material.SetColor("_BorderColor", borderColor);
        material.SetFloat("_BorderWidth", borderWidth);
        material.SetColor("_GroupBorderColor", groupBorderColor);
        material.SetFloat("_GroupBorderWidth", groupBorderWidth);
        material.SetFloat("_WarpAmount", warpAmount);
        material.SetFloat("_WarpWavelength", warpWavelength);
        material.SetFloat("_WidthVar", widthVar);
        material.SetFloat("_WidthWavelength", widthWavelength);

        if (idTex && colorTex && (idTex.width != colorTex.width || idTex.height != colorTex.height))
            Debug.LogWarning("Id and color mask must be the SAME size.");

        EditorUtility.SetDirty(material);
    }
}