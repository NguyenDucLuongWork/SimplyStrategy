using UnityEngine;
using UnityEditor;
using System.IO;

namespace LgTyTools
{
    public class GradientTextureTool : ScriptableWizard
    {
        public Texture2D inputTexture;
        public Gradient gradient = new Gradient();
        public string outputPath = "Assets/OutputTexture.asset";
        public InputSource source = InputSource.Grayscale;

        public enum InputSource { Red, Green, Blue, Alpha, Grayscale }

        [MenuItem("LgTyTools/Gradient Texture")]
        static void CreateWizard()
        {
            ScriptableWizard.DisplayWizard<GradientTextureTool>("Gradient Texture Tool", "Create");
        }

        void OnWizardGUI()
        {
            inputTexture = (Texture2D)EditorGUILayout.ObjectField("Input Texture", inputTexture, typeof(Texture2D), false);
            gradient = EditorGUILayout.GradientField("Gradient", gradient);
            source = (InputSource)EditorGUILayout.EnumPopup("Input Channel (or All as Grayscale)", source);

            EditorGUILayout.BeginHorizontal();
            outputPath = EditorGUILayout.TextField("Output Path", outputPath);
            if (GUILayout.Button("Browse"))
            {
                string path = EditorUtility.SaveFilePanelInProject("Save Output Texture", "OutputTexture", "asset", "Choose output location");
                if (!string.IsNullOrEmpty(path))
                {
                    outputPath = path;
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        void OnWizardCreate()
        {
            if (inputTexture == null || string.IsNullOrEmpty(outputPath))
            {
                Debug.LogError("Input texture or output path is not set.");
                return;
            }

            // Create a readable copy of the input texture
            Texture2D readableInput = GetReadableTexture(inputTexture);

            int width = readableInput.width;
            int height = readableInput.height;

            Texture2D outputTex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            Color[] pixels = readableInput.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                float val = 0f;

                switch (source)
                {
                    case InputSource.Red:
                        val = c.r;
                        break;
                    case InputSource.Green:
                        val = c.g;
                        break;
                    case InputSource.Blue:
                        val = c.b;
                        break;
                    case InputSource.Alpha:
                        val = c.a;
                        break;
                    case InputSource.Grayscale:
                        val = c.grayscale;
                        break;
                }

                Color newColor = gradient.Evaluate(val);
                newColor.a = c.a; // Preserve original alpha
                pixels[i] = newColor;
            }

            outputTex.SetPixels(pixels);
            outputTex.Apply();

            // Ensure the directory exists
            string directory = Path.GetDirectoryName(outputPath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            AssetDatabase.CreateAsset(outputTex, outputPath);
            AssetDatabase.Refresh();

            // Clean up temporary texture
            Object.DestroyImmediate(readableInput);
        }

        private Texture2D GetReadableTexture(Texture2D source)
        {
            RenderTexture renderTex = RenderTexture.GetTemporary(
                source.width,
                source.height,
                0,
                RenderTextureFormat.Default,
                RenderTextureReadWrite.Linear);

            Graphics.Blit(source, renderTex);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = renderTex;
            Texture2D readableTex = new Texture2D(source.width, source.height);
            readableTex.ReadPixels(new Rect(0, 0, renderTex.width, renderTex.height), 0, 0);
            readableTex.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTex);
            return readableTex;
        }
    }
}