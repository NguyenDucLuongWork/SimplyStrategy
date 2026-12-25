using System.IO;
using UnityEditor;
using UnityEngine;

namespace LgTyTools
{
    public class TextureCombiner : EditorWindow
    {
        private enum Channel
        {
            R,
            G,
            B,
            A
        }

        private enum ChannelInputType
        {
            Texture,
            Float
        }

        private enum OutputType
        {
            Asset,
            PNG
        }

        private Texture2D rTexture;
        private Texture2D gTexture;
        private Texture2D bTexture;
        private Texture2D aTexture;

        private Channel rChannelSource = Channel.R;
        private Channel gChannelSource = Channel.G;
        private Channel bChannelSource = Channel.B;
        private Channel aChannelSource = Channel.A;

        private ChannelInputType rInputType = ChannelInputType.Texture;
        private ChannelInputType gInputType = ChannelInputType.Texture;
        private ChannelInputType bInputType = ChannelInputType.Texture;
        private ChannelInputType aInputType = ChannelInputType.Texture;

        private float rFloatValue = 1f;
        private float gFloatValue = 1f;
        private float bFloatValue = 1f;
        private float aFloatValue = 1f;

        private OutputType outputType = OutputType.Asset;

        private string savePath =
            "Assets/LgTyToolsOutput/TextureCombiner/";

        private string fileName = "CombinedTexture";

        private TextureFormat textureFormat =
            TextureFormat.RGBA32;

        private FilterMode filterMode =
            FilterMode.Point;

        private TextureWrapMode wrapMode =
            TextureWrapMode.Repeat;

        [MenuItem("LgTyTools/Texture Combiner")]
        public static void ShowWindow()
        {
            GetWindow<TextureCombiner>("Texture Combiner");
        }

        private void OnGUI()
        {
            GUILayout.Label(
                "Texture Combiner",
                EditorStyles.boldLabel
            );

            EditorGUILayout.Space();

            DrawChannel(
                "R Channel",
                ref rTexture,
                ref rChannelSource,
                ref rInputType,
                ref rFloatValue
            );

            DrawChannel(
                "G Channel",
                ref gTexture,
                ref gChannelSource,
                ref gInputType,
                ref gFloatValue
            );

            DrawChannel(
                "B Channel",
                ref bTexture,
                ref bChannelSource,
                ref bInputType,
                ref bFloatValue
            );

            DrawChannel(
                "A Channel",
                ref aTexture,
                ref aChannelSource,
                ref aInputType,
                ref aFloatValue
            );

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(
                "Output",
                EditorStyles.boldLabel
            );

            // Radio buttons
            outputType = (OutputType)GUILayout.Toolbar(
                (int)outputType,
                new string[]
                {
                    ".asset",
                    ".png"
                }
            );

            EditorGUILayout.Space();

            savePath = EditorGUILayout.TextField(
                "Save Path",
                savePath
            );

            fileName = EditorGUILayout.TextField(
                "File Name",
                fileName
            );

            EditorGUILayout.Space();

            if (outputType == OutputType.Asset)
            {
                textureFormat =
                    (TextureFormat)EditorGUILayout.EnumPopup(
                        "Texture Format",
                        textureFormat
                    );
            }

            filterMode =
                (FilterMode)EditorGUILayout.EnumPopup(
                    "Filter Mode",
                    filterMode
                );

            wrapMode =
                (TextureWrapMode)EditorGUILayout.EnumPopup(
                    "Wrap Mode",
                    wrapMode
                );

            EditorGUILayout.Space();

            if (GUILayout.Button(
                    "Combine and Save",
                    GUILayout.Height(30)))
            {
                CombineTextures();
            }
        }

        private void DrawChannel(
            string label,
            ref Texture2D texture,
            ref Channel channel,
            ref ChannelInputType inputType,
            ref float floatValue)
        {
            EditorGUILayout.BeginVertical(
                EditorStyles.helpBox
            );

            EditorGUILayout.BeginHorizontal();

            GUILayout.Label(
                label,
                GUILayout.Width(80)
            );

            inputType = (ChannelInputType)GUILayout.Toolbar(
                (int)inputType,
                new string[]
                {
                    "Texture",
                    "Float"
                }
            );

            EditorGUILayout.EndHorizontal();

            if (inputType == ChannelInputType.Texture)
            {
                EditorGUILayout.BeginHorizontal();

                texture = (Texture2D)EditorGUILayout.ObjectField(
                    texture,
                    typeof(Texture2D),
                    false
                );

                channel = (Channel)EditorGUILayout.EnumPopup(
                    channel,
                    GUILayout.Width(60)
                );

                EditorGUILayout.EndHorizontal();
            }
            else
            {
                floatValue = EditorGUILayout.Slider(
                    "Value",
                    floatValue,
                    0f,
                    1f
                );
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(2);
        }

        private void CombineTextures()
        {
            if (!ValidateInputs(
                    out int width,
                    out int height))
            {
                return;
            }

            Color[] rPixels = GetPixels(
                rTexture,
                width,
                height
            );

            Color[] gPixels = GetPixels(
                gTexture,
                width,
                height
            );

            Color[] bPixels = GetPixels(
                bTexture,
                width,
                height
            );

            Color[] aPixels = GetPixels(
                aTexture,
                width,
                height
            );

            Color[] combinedPixels =
                new Color[width * height];

            for (int i = 0; i < combinedPixels.Length; i++)
            {
                combinedPixels[i] = new Color(
                    GetInputValue(
                        rPixels,
                        i,
                        rInputType,
                        rChannelSource,
                        rFloatValue
                    ),

                    GetInputValue(
                        gPixels,
                        i,
                        gInputType,
                        gChannelSource,
                        gFloatValue
                    ),

                    GetInputValue(
                        bPixels,
                        i,
                        bInputType,
                        bChannelSource,
                        bFloatValue
                    ),

                    GetInputValue(
                        aPixels,
                        i,
                        aInputType,
                        aChannelSource,
                        aFloatValue
                    )
                );
            }

            if (outputType == OutputType.Asset)
            {
                SaveAsAsset(
                    combinedPixels,
                    width,
                    height
                );
            }
            else
            {
                SaveAsPNG(
                    combinedPixels,
                    width,
                    height
                );
            }
        }

        private bool ValidateInputs(
            out int width,
            out int height)
        {
            width = 0;
            height = 0;

            Texture2D[] textures =
            {
                rTexture,
                gTexture,
                bTexture,
                aTexture
            };

            ChannelInputType[] inputTypes =
            {
                rInputType,
                gInputType,
                bInputType,
                aInputType
            };

            for (int i = 0; i < textures.Length; i++)
            {
                if (inputTypes[i] != ChannelInputType.Texture)
                    continue;

                if (textures[i] == null)
                {
                    EditorUtility.DisplayDialog(
                        "Error",
                        "Every channel using Texture input must have a texture assigned.",
                        "OK"
                    );

                    return false;
                }
            }

            // Find dimensions from the first texture input.
            for (int i = 0; i < textures.Length; i++)
            {
                if (inputTypes[i] != ChannelInputType.Texture)
                    continue;

                width = textures[i].width;
                height = textures[i].height;
                break;
            }

            // All-float input is allowed.
            if (width == 0 || height == 0)
            {
                EditorUtility.DisplayDialog(
                    "Error",
                    "At least one channel must use a texture so the output size can be determined.",
                    "OK"
                );

                return false;
            }

            // Check dimensions.
            for (int i = 0; i < textures.Length; i++)
            {
                if (inputTypes[i] != ChannelInputType.Texture)
                    continue;

                if (textures[i].width != width ||
                    textures[i].height != height)
                {
                    EditorUtility.DisplayDialog(
                        "Error",
                        "All texture inputs must have the same dimensions.",
                        "OK"
                    );

                    return false;
                }
            }

            return true;
        }

        private Color[] GetPixels(
            Texture2D texture,
            int width,
            int height)
        {
            if (texture == null)
                return null;

            return texture.GetPixels();
        }

        private float GetInputValue(
            Color[] pixels,
            int index,
            ChannelInputType inputType,
            Channel channel,
            float floatValue)
        {
            if (inputType == ChannelInputType.Float)
                return floatValue;

            return GetChannelValue(
                pixels[index],
                channel
            );
        }

        private float GetChannelValue(
            Color color,
            Channel channel)
        {
            switch (channel)
            {
                case Channel.R:
                    return color.r;

                case Channel.G:
                    return color.g;

                case Channel.B:
                    return color.b;

                case Channel.A:
                    return color.a;

                default:
                    return 0f;
            }
        }

        private void SaveAsAsset(
            Color[] pixels,
            int width,
            int height)
        {
            EnsureDirectory();

            Texture2D texture = new Texture2D(
                width,
                height,
                textureFormat,
                false
            );

            texture.filterMode = filterMode;
            texture.wrapMode = wrapMode;

            texture.SetPixels(pixels);
            texture.Apply();

            string fullPath =
                Path.Combine(
                    savePath,
                    fileName + ".asset"
                );

            fullPath = fullPath.Replace(
                "\\",
                "/"
            );

            AssetDatabase.CreateAsset(
                texture,
                fullPath
            );

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = texture;

            EditorGUIUtility.PingObject(texture);

            Debug.Log(
                "Texture combined and saved:\n" +
                fullPath
            );
        }

        private void SaveAsPNG(
            Color[] pixels,
            int width,
            int height)
        {
            EnsureDirectory();

            // PNG uses 8-bit RGBA.
            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false
            );

            texture.SetPixels(pixels);
            texture.Apply();

            byte[] pngData =
                texture.EncodeToPNG();

            Object.DestroyImmediate(texture);

            string fullPath =
                Path.Combine(
                    savePath,
                    fileName + ".png"
                );

            fullPath = fullPath.Replace(
                "\\",
                "/"
            );

            File.WriteAllBytes(
                fullPath,
                pngData
            );

            AssetDatabase.Refresh();

            TextureImporter importer =
                AssetImporter.GetAtPath(
                    fullPath
                ) as TextureImporter;

            if (importer != null)
            {
                importer.filterMode = filterMode;
                importer.wrapMode = wrapMode;

                importer.textureType =
                    TextureImporterType.Default;

                importer.SaveAndReimport();
            }

            Texture2D result =
                AssetDatabase.LoadAssetAtPath<Texture2D>(
                    fullPath
                );

            Selection.activeObject = result;

            EditorGUIUtility.PingObject(result);

            Debug.Log(
                "Texture combined and saved:\n" +
                fullPath
            );
        }

        private void EnsureDirectory()
        {
            if (!Directory.Exists(savePath))
            {
                Directory.CreateDirectory(
                    savePath
                );
            }
        }
    }
}
