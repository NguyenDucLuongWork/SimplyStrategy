#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LgTyTools
{
    /// <summary>
    /// Bakes the scene region X: -180..180, Z: -90..90 (viewed top-down along Y) into a PNG.
    /// Menu: LgTyTools/Scene Baker
    /// Place this file in an "Editor" folder (or keep the #if UNITY_EDITOR guard).
    /// </summary>
    public class SceneBaker : EditorWindow
    {
        // ---- Map bounds (world space) ----
        private const float MinX = -180f;
        private const float MaxX = 180f;
        private const float MinZ = -90f;
        private const float MaxZ = 90f;

        private const int MinSize = 16;
        private const int MaxSize = 16384;

        // ---- Output ----
        private string outputDirectory =
            "Assets/LgTyToolsOutput/SceneBaker";

        private string fileName = "BakedTexture";

        // ---- Texture size (map is 2:1, so default is 2:1) ----
        private int textureWidth = 2048;
        private int textureHeight = 1024;
        private bool lockAspect = true;

        // ---- Camera / render settings ----
        private float cameraHeight = 1000f;
        private Color backgroundColor = new Color(0f, 0f, 0f, 0f);
        private int antiAliasing = 4; // 1, 2, 4, 8
        private LayerMask cullingMask = ~0;

        private static readonly int[] AaOptions = { 1, 2, 4, 8 };
        private static readonly string[] AaLabels = { "None", "2x", "4x", "8x" };

        [MenuItem("LgTyTools/Scene Baker")]
        private static void Open()
        {
            var window = GetWindow<SceneBaker>("Scene Baker");
            window.minSize = new Vector2(380, 360);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            outputDirectory = EditorGUILayout.TextField("Directory", outputDirectory);
            fileName = EditorGUILayout.TextField("File Name", fileName);
            EditorGUILayout.HelpBox(
                $"Saves to: {BuildFullPath()}  (.png is added automatically)",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Texture Size", EditorStyles.boldLabel);

            const float mapAspect = (MaxX - MinX) / (MaxZ - MinZ); // 2:1

            lockAspect = EditorGUILayout.Toggle("Lock 2:1 Aspect", lockAspect);

            EditorGUI.BeginChangeCheck();
            int newW = EditorGUILayout.IntField("Width", textureWidth);
            if (EditorGUI.EndChangeCheck())
            {
                textureWidth = Mathf.Clamp(newW, MinSize, MaxSize);
                if (lockAspect)
                    textureHeight = Mathf.Clamp(Mathf.RoundToInt(textureWidth / mapAspect), MinSize, MaxSize);
            }

            EditorGUI.BeginChangeCheck();
            int newH = EditorGUILayout.IntField("Height", textureHeight);
            if (EditorGUI.EndChangeCheck())
            {
                textureHeight = Mathf.Clamp(newH, MinSize, MaxSize);
                if (lockAspect)
                    textureWidth = Mathf.Clamp(Mathf.RoundToInt(textureHeight * mapAspect), MinSize, MaxSize);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("1024x512")) SetSize(1024, 512);
                if (GUILayout.Button("2048x1024")) SetSize(2048, 1024);
                if (GUILayout.Button("4096x2048")) SetSize(4096, 2048);
                if (GUILayout.Button("8192x4096")) SetSize(8192, 4096);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Render", EditorStyles.boldLabel);
            backgroundColor = EditorGUILayout.ColorField("Background", backgroundColor);
            cullingMask = EditorGUILayout.MaskField(
                "Culling Mask",
                InternalEditorUtilityLayerMask(cullingMask),
                UnityEditorInternalLayers());
            // Convert back from the mask-field representation
            cullingMask = LayerMaskFromField(cullingMask);
            int aaIndex = System.Array.IndexOf(AaOptions, antiAliasing);
            if (aaIndex < 0) aaIndex = 2;
            aaIndex = EditorGUILayout.Popup("Anti-Aliasing", aaIndex, AaLabels);
            antiAliasing = AaOptions[aaIndex];
            cameraHeight = Mathf.Max(1f, EditorGUILayout.FloatField("Camera Height (Y)", cameraHeight));

            EditorGUILayout.Space();
            if (GUILayout.Button("Bake", GUILayout.Height(32)))
                Bake();
        }

        private void SetSize(int w, int h)
        {
            textureWidth = w;
            textureHeight = h;
        }

        // ---------------------------------------------------------------
        // Bake
        // ---------------------------------------------------------------
        private void Bake()
        {
            textureWidth = Mathf.Clamp(textureWidth, MinSize, MaxSize);
            textureHeight = Mathf.Clamp(textureHeight, MinSize, MaxSize);

            string fullPath = BuildFullPath();
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture previousActive = RenderTexture.active;

            try
            {
                // Temporary top-down camera
                camGo = new GameObject("__SceneBakerCamera__") { hideFlags = HideFlags.HideAndDontSave };
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = backgroundColor;
                cam.cullingMask = cullingMask;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = cameraHeight * 2f;

                // Look straight down: camera right = +X, camera up = +Z
                float centerX = (MinX + MaxX) * 0.5f;
                float centerZ = (MinZ + MaxZ) * 0.5f;
                camGo.transform.position = new Vector3(centerX, cameraHeight, centerZ);
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                // Exact bounds regardless of texture aspect
                cam.projectionMatrix = Matrix4x4.Ortho(
                    -(MaxX - MinX) * 0.5f, (MaxX - MinX) * 0.5f,
                    -(MaxZ - MinZ) * 0.5f, (MaxZ - MinZ) * 0.5f,
                    cam.nearClipPlane, cam.farClipPlane);

                rt = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = antiAliasing
                };
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, textureWidth, textureHeight), 0, 0);
                tex.Apply();

                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                AssetDatabase.Refresh();

                var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPath);
                if (asset != null)
                {
                    EditorGUIUtility.PingObject(asset);
                    Selection.activeObject = asset;
                }

                Debug.Log($"[SceneBaker] Saved {textureWidth}x{textureHeight} texture to {fullPath}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[SceneBaker] Bake failed: {e}");
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (rt != null)
                {
                    rt.Release();
                    DestroyImmediate(rt);
                }
                if (tex != null) DestroyImmediate(tex);
                if (camGo != null) DestroyImmediate(camGo);
            }
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------
        private string BuildFullPath()
        {
            string name = string.IsNullOrWhiteSpace(fileName) ? "BakedTexture" : fileName.Trim();

            // Auto add .png (don't double it)
            if (name.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);

            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c.ToString(), "_");

            string dir = (outputDirectory ?? "Assets").Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(dir)) dir = "Assets";

            return $"{dir}/{name}.png";
        }

        // --- Layer mask field helpers (MaskField uses compact indices) ---
        private static string[] UnityEditorInternalLayers()
        {
            var layers = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 32; i++)
            {
                string n = LayerMask.LayerToName(i);
                if (!string.IsNullOrEmpty(n)) layers.Add(n);
            }
            return layers.ToArray();
        }

        private static int InternalEditorUtilityLayerMask(LayerMask mask)
        {
            int result = 0;
            int idx = 0;
            for (int i = 0; i < 32; i++)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) continue;
                if ((mask.value & (1 << i)) != 0) result |= 1 << idx;
                idx++;
            }
            return result;
        }

        private static LayerMask LayerMaskFromField(int fieldMask)
        {
            int result = 0;
            int idx = 0;
            for (int i = 0; i < 32; i++)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) continue;
                if ((fieldMask & (1 << idx)) != 0) result |= 1 << i;
                idx++;
            }
            return result;
        }
    }
}
#endif