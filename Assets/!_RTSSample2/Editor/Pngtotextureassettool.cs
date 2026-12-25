using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor Window: Converts a .png file into a Texture2D ScriptableObject asset
/// with RGBAFloat format, Point filter mode, and Repeat (Expand) wrap mode.
/// Place this file anywhere inside an Editor folder in your project.
/// Open via: Tools > PNG to Texture2D Asset
/// </summary>
public class PngToTextureAssetTool : EditorWindow
{
    // ── State ─────────────────────────────────────────────────────────────────
    private string _sourcePngPath = "";
    private string _outputDirectory = "Assets";
    private string _assetName = "MyTexture";
    private Vector2 _scroll;
    private string _lastMessage = "";
    private bool _lastWasError = false;

    // Conversion settings (exposed so users can see what will be applied)
    private TextureFormat _textureFormat = TextureFormat.RGBAFloat;
    private FilterMode _filterMode = FilterMode.Point;
    private TextureWrapMode _wrapMode = TextureWrapMode.Repeat;  // "Expand" in older APIs = Repeat

    // ── Menu item ─────────────────────────────────────────────────────────────
    [MenuItem("Tools/PNG to Texture2D Asset")]
    public static void ShowWindow()
    {
        var window = GetWindow<PngToTextureAssetTool>("PNG → Texture2D Asset");
        window.minSize = new Vector2(440, 370);
        window.Show();
    }

    // ── GUI ───────────────────────────────────────────────────────────────────
    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        DrawHeader();
        EditorGUILayout.Space(6);
        DrawSourceSection();
        EditorGUILayout.Space(4);
        DrawOutputSection();
        EditorGUILayout.Space(4);
        DrawSettingsSection();
        EditorGUILayout.Space(10);
        DrawConvertButton();
        EditorGUILayout.Space(6);
        DrawStatusMessage();

        EditorGUILayout.EndScrollView();
    }

    // ── Sections ──────────────────────────────────────────────────────────────
    private void DrawHeader()
    {
        GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter
        };
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("PNG  →  Texture2D Asset Converter", headerStyle);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
    }

    private void DrawSourceSection()
    {
        EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        _sourcePngPath = EditorGUILayout.TextField(
            new GUIContent("PNG File Path", "Absolute path to the .png file on disk"),
            _sourcePngPath);

        if (GUILayout.Button("Browse…", GUILayout.Width(72)))
        {
            string picked = EditorUtility.OpenFilePanel("Select PNG", "", "png");
            if (!string.IsNullOrEmpty(picked))
            {
                _sourcePngPath = picked;
                // Auto-fill asset name from file name
                _assetName = Path.GetFileNameWithoutExtension(picked);
                _lastMessage = "";
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawOutputSection()
    {
        EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);

        // Output directory picker
        EditorGUILayout.BeginHorizontal();
        _outputDirectory = EditorGUILayout.TextField(
            new GUIContent("Output Folder", "Folder inside the project (must start with 'Assets')"),
            _outputDirectory);

        if (GUILayout.Button("Browse…", GUILayout.Width(72)))
        {
            string picked = EditorUtility.OpenFolderPanel("Select Output Folder",
                                                          Application.dataPath, "");
            if (!string.IsNullOrEmpty(picked))
            {
                // Convert absolute path → project-relative
                if (picked.StartsWith(Application.dataPath))
                    _outputDirectory = "Assets" + picked.Substring(Application.dataPath.Length);
                else
                    SetMessage("⚠ Output folder must be inside the project's Assets folder.", true);
            }
        }
        EditorGUILayout.EndHorizontal();

        _assetName = EditorGUILayout.TextField(
            new GUIContent("Asset Name", "Name of the generated .asset file (without extension)"),
            _assetName);
    }

    private void DrawSettingsSection()
    {
        EditorGUILayout.LabelField("Texture Settings (applied to asset)", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(true))   // read-only – values are fixed per spec
        {
            EditorGUILayout.EnumPopup(
                new GUIContent("Format", "RGBAFloat – 128-bit floating-point RGBA"),
                _textureFormat);

            EditorGUILayout.EnumPopup(
                new GUIContent("Filter Mode", "Point – no interpolation (nearest-neighbour)"),
                _filterMode);

            EditorGUILayout.EnumPopup(
                new GUIContent("Wrap Mode", "Repeat (Expand) – tiles the texture"),
                _wrapMode);
        }

        EditorGUILayout.HelpBox(
            "Format: RGBAFloat   |   Filter: Point   |   Wrap: Repeat (Expand)\n" +
            "These settings are fixed for this tool.",
            MessageType.None);
    }

    private void DrawConvertButton()
    {
        GUI.backgroundColor = new Color(0.35f, 0.75f, 0.35f);
        if (GUILayout.Button("Convert & Save .asset", GUILayout.Height(36)))
            RunConversion();
        GUI.backgroundColor = Color.white;
    }

    private void DrawStatusMessage()
    {
        if (string.IsNullOrEmpty(_lastMessage)) return;

        MessageType msgType = _lastWasError ? MessageType.Error : MessageType.Info;
        EditorGUILayout.HelpBox(_lastMessage, msgType);
    }

    // ── Conversion logic ──────────────────────────────────────────────────────
    private void RunConversion()
    {
        _lastMessage = "";

        // ── Validate inputs ──────────────────────────────────────────────────
        if (string.IsNullOrWhiteSpace(_sourcePngPath))
        {
            SetMessage("Please specify a source PNG file.", true);
            return;
        }

        if (!File.Exists(_sourcePngPath))
        {
            SetMessage($"File not found:\n{_sourcePngPath}", true);
            return;
        }

        if (!_sourcePngPath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
        {
            SetMessage("Source file must be a .png file.", true);
            return;
        }

        if (string.IsNullOrWhiteSpace(_assetName))
        {
            SetMessage("Please provide an asset name.", true);
            return;
        }

        if (!_outputDirectory.StartsWith("Assets"))
        {
            SetMessage("Output folder must start with 'Assets' (be inside the Unity project).", true);
            return;
        }

        // ── Read PNG bytes ───────────────────────────────────────────────────
        byte[] pngBytes;
        try
        {
            pngBytes = File.ReadAllBytes(_sourcePngPath);
        }
        catch (System.Exception ex)
        {
            SetMessage($"Failed to read file:\n{ex.Message}", true);
            return;
        }

        // ── Decode PNG into a temporary RGBA32 texture ───────────────────────
        var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tempTex.LoadImage(pngBytes))
        {
            DestroyImmediate(tempTex);
            SetMessage("Failed to decode PNG. Make sure it is a valid image.", true);
            return;
        }

        // ── Create final RGBAFloat texture and copy pixels ───────────────────
        var finalTex = new Texture2D(
            tempTex.width,
            tempTex.height,
            TextureFormat.RGBAFloat,
            mipChain: false,
            linear: true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,   // "Expand" == Repeat
            name = _assetName
        };

        // GetPixels / SetPixels converts values through the colour space automatically
        Color[] pixels = tempTex.GetPixels();
        finalTex.SetPixels(pixels);
        finalTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

        DestroyImmediate(tempTex);

        // ── Ensure output directory exists ───────────────────────────────────
        if (!AssetDatabase.IsValidFolder(_outputDirectory))
        {
            CreateFolderRecursive(_outputDirectory);
        }

        // ── Save as .asset ───────────────────────────────────────────────────
        string assetPath = $"{_outputDirectory}/{_assetName}.asset";

        // Overwrite if it already exists
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(finalTex, existing);
            AssetDatabase.SaveAssets();
            DestroyImmediate(finalTex);
            SetMessage($"✔ Updated existing asset:\n{assetPath}", false);
        }
        else
        {
            AssetDatabase.CreateAsset(finalTex, assetPath);
            AssetDatabase.SaveAssets();
            SetMessage($"✔ Asset created:\n{assetPath}", false);
        }

        AssetDatabase.Refresh();

        // Ping the new asset in the Project window
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Recursively creates folders so that the full path exists.</summary>
    private static void CreateFolderRecursive(string path)
    {
        // path looks like "Assets/Folder/SubFolder"
        string[] parts = path.Split('/');
        string current = parts[0];           // "Assets" always exists
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private void SetMessage(string msg, bool isError)
    {
        _lastMessage = msg;
        _lastWasError = isError;
        Repaint();
    }
}