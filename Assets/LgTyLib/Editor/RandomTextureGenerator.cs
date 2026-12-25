using System.IO;
using UnityEditor;
using UnityEngine;

namespace LgTyTools
{
    public class RandomTextureGenerator : EditorWindow
    {
        private int width = 256;
        private int height = 256;

        private enum ColorMode
        {
            RGB,
            Gray,
            WhiteBlack
        }

        private ColorMode colorMode = ColorMode.RGB;

        private const string ToolName = "RandomTextureGenerator";
        private const string OutputRoot = "Assets/LgTyToolsOutput";

        [MenuItem("LgTyTools/Random Texture Generator")]
        public static void ShowWindow()
        {
            GetWindow<RandomTextureGenerator>(ToolName);
        }

        private void OnGUI()
        {
            GUILayout.Label("Random Texture Generator", EditorStyles.boldLabel);

            EditorGUILayout.Space();

            width = EditorGUILayout.IntField("Width", width);
            height = EditorGUILayout.IntField("Height", height);

            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);

            EditorGUILayout.Space();

            colorMode = (ColorMode)EditorGUILayout.EnumPopup(
                "Color Mode",
                colorMode
            );

            EditorGUILayout.Space();

            EditorGUILayout.LabelField(
                "Output",
                $"{OutputRoot}/{ToolName}/"
            );

            EditorGUILayout.Space();

            if (GUILayout.Button("Generate Texture", GUILayout.Height(30)))
            {
                GenerateTexture();
            }
        }

        private void GenerateTexture()
        {
            string outputDirectory =
                Path.Combine(OutputRoot, ToolName);

            if (!Directory.Exists(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false
            );

            Color[] pixels = new Color[width * height];

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = GeneratePixel();
            }

            texture.SetPixels(pixels);
            texture.Apply();

            string fileName =
                $"RandomTexture_{colorMode}_{width}x{height}.png";

            string assetPath =
                $"{outputDirectory}/{fileName}";

            byte[] pngData = texture.EncodeToPNG();

            Object.DestroyImmediate(texture);

            File.WriteAllBytes(assetPath, pngData);

            AssetDatabase.Refresh();

            TextureImporter importer =
                AssetImporter.GetAtPath(assetPath) as TextureImporter;

            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Repeat;

                importer.SaveAndReimport();
            }

            Selection.activeObject =
                AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);

            EditorGUIUtility.PingObject(Selection.activeObject);

            Debug.Log(
                $"Random texture generated: {assetPath}"
            );
        }

        private Color GeneratePixel()
        {
            switch (colorMode)
            {
                case ColorMode.Gray:
                    {
                        float value = Random.value;

                        return new Color(
                            value,
                            value,
                            value,
                            1f
                        );
                    }

                case ColorMode.WhiteBlack:
                    {
                        float value = Random.value < 0.5f ? 0f : 1f;

                        return new Color(
                            value,
                            value,
                            value,
                            1f
                        );
                    }

                case ColorMode.RGB:
                default:
                    {
                        return new Color(
                            Random.value,
                            Random.value,
                            Random.value,
                            1f
                        );
                    }
            }
        }
    }
}