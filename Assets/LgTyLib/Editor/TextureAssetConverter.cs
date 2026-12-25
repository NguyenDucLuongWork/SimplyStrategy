using System.IO;
using UnityEditor;
using UnityEngine;

namespace LgTyTools
{
    public class TextureAssetConverter : EditorWindow
    {
        private const string ToolName = "TextureAssetConverter";
        private const string OutputRoot = "Assets/LgTyToolsOutput";

        private Texture2D inputTexture;

        private TextureFormat assetFormat = TextureFormat.RGBA32;
        private bool generateMipMaps = false;

        [MenuItem("LgTyTools/Texture Asset Converter")]
        public static void ShowWindow()
        {
            GetWindow<TextureAssetConverter>(ToolName);
        }

        private void OnGUI()
        {
            GUILayout.Label(
                "Texture Asset Converter",
                EditorStyles.boldLabel
            );

            EditorGUILayout.Space();

            inputTexture = (Texture2D)EditorGUILayout.ObjectField(
                "Input Texture",
                inputTexture,
                typeof(Texture2D),
                false
            );

            EditorGUILayout.Space();

            if (inputTexture != null)
            {
                EditorGUILayout.LabelField(
                    "Size",
                    $"{inputTexture.width} x {inputTexture.height}"
                );

                EditorGUILayout.LabelField(
                    "Format",
                    inputTexture.format.ToString()
                );
            }

            EditorGUILayout.Space();

            GUILayout.Label(
                "PNG → Asset Settings",
                EditorStyles.boldLabel
            );

            assetFormat = (TextureFormat)EditorGUILayout.EnumPopup(
                "Texture Format",
                assetFormat
            );

            generateMipMaps = EditorGUILayout.Toggle(
                "Generate Mip Maps",
                generateMipMaps
            );

            EditorGUILayout.Space();

            if (GUILayout.Button(
                    "Texture Asset → PNG",
                    GUILayout.Height(30)))
            {
                ConvertAssetToPNG();
            }

            EditorGUILayout.Space(5);

            if (GUILayout.Button(
                    "PNG → Texture Asset",
                    GUILayout.Height(30)))
            {
                ConvertPNGToAsset();
            }

            EditorGUILayout.Space();

            EditorGUILayout.HelpBox(
                $"Output:\n{OutputRoot}/{ToolName}/",
                MessageType.Info
            );
        }

        private void ConvertAssetToPNG()
        {
            if (inputTexture == null)
            {
                EditorUtility.DisplayDialog(
                    ToolName,
                    "Please select a Texture2D.",
                    "OK"
                );

                return;
            }

            string inputPath =
                AssetDatabase.GetAssetPath(inputTexture);

            if (string.IsNullOrEmpty(inputPath))
            {
                Debug.LogError("Could not find asset path.");
                return;
            }

            EnsureOutputDirectory();

            string fileName =
                Path.GetFileNameWithoutExtension(inputPath);

            string outputPath =
                $"{OutputRoot}/{ToolName}/{fileName}.png";

            Texture2D readableTexture = GetReadableTexture(inputTexture);

            if (readableTexture == null)
            {
                EditorUtility.DisplayDialog(
                    ToolName,
                    "Failed to create a readable copy of the texture.",
                    "OK"
                );

                return;
            }

            byte[] pngData = readableTexture.EncodeToPNG();

            Object.DestroyImmediate(readableTexture);

            File.WriteAllBytes(outputPath, pngData);

            AssetDatabase.Refresh();

            Texture2D result =
                AssetDatabase.LoadAssetAtPath<Texture2D>(
                    outputPath
                );

            Selection.activeObject = result;

            EditorGUIUtility.PingObject(result);

            Debug.Log(
                $"Texture exported:\n{outputPath}"
            );
        }

        private void ConvertPNGToAsset()
        {
            if (inputTexture == null)
            {
                EditorUtility.DisplayDialog(
                    ToolName,
                    "Please select a PNG texture.",
                    "OK"
                );

                return;
            }

            string inputPath =
                AssetDatabase.GetAssetPath(inputTexture);

            if (!inputPath.EndsWith(
                    ".png",
                    System.StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    ToolName,
                    "Input texture must be a PNG.",
                    "OK"
                );

                return;
            }

            EnsureOutputDirectory();

            string fileName =
                Path.GetFileNameWithoutExtension(inputPath);

            string outputPath =
                $"{OutputRoot}/{ToolName}/{fileName}.asset";

            Texture2D source =
                AssetDatabase.LoadAssetAtPath<Texture2D>(
                    inputPath
                );

            Texture2D readable =
                GetReadableTexture(source);

            if (readable == null)
            {
                EditorUtility.DisplayDialog(
                    ToolName,
                    "Failed to read PNG texture.",
                    "OK"
                );

                return;
            }

            Texture2D output = new Texture2D(
                readable.width,
                readable.height,
                assetFormat,
                generateMipMaps
            );

            output.SetPixels32(readable.GetPixels32());
            output.Apply(
                generateMipMaps,
                false
            );

            Object.DestroyImmediate(readable);

            AssetDatabase.CreateAsset(
                output,
                outputPath
            );

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = output;

            EditorGUIUtility.PingObject(output);

            Debug.Log(
                $"Texture converted to asset:\n{outputPath}"
            );
        }

        private static Texture2D GetReadableTexture(
            Texture2D source)
        {
            if (source == null)
                return null;

            RenderTexture temporary =
                RenderTexture.GetTemporary(
                    source.width,
                    source.height,
                    0,
                    RenderTextureFormat.ARGB32
                );

            Graphics.Blit(source, temporary);

            RenderTexture previous =
                RenderTexture.active;

            RenderTexture.active = temporary;

            Texture2D readable = new Texture2D(
                source.width,
                source.height,
                TextureFormat.RGBA32,
                false
            );

            readable.ReadPixels(
                new Rect(
                    0,
                    0,
                    source.width,
                    source.height
                ),
                0,
                0
            );

            readable.Apply();

            RenderTexture.active = previous;

            RenderTexture.ReleaseTemporary(
                temporary
            );

            return readable;
        }

        private static void EnsureOutputDirectory()
        {
            string directory =
                Path.Combine(
                    OutputRoot,
                    ToolName
                );

            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}