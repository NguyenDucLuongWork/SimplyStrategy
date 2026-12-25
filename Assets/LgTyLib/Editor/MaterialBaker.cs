using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Reflection;

namespace LgTyTools
{
    public class MaterialBaker : EditorWindow
    {
        private enum RenderMode
        {
            Auto,
            CameraQuad,
            Blit
        }

        private Material materialToBake;

        private int width = 512;
        private int height = 512;

        private RenderMode renderMode = RenderMode.Auto;
        private int blitPass = -1;
        private bool includeAlpha = false;

        private string outputDirectory =
            "Assets/LgTyToolsOutput/MaterialBaker";

        private string fileName = "BakedMaterial";

        [MenuItem("LgTyTools/Bake Material to Image")]
        private static void OpenWindow()
        {
            GetWindow<MaterialBaker>("Bake Material");
        }

        // ------------------------------------------------------------
        // GUI
        // ------------------------------------------------------------

        private void OnGUI()
        {
            GUILayout.Label("Bake Material to Image", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            materialToBake = (Material)EditorGUILayout.ObjectField(
                "Material", materialToBake, typeof(Material), false);

            width = EditorGUILayout.IntField("Width", width);
            height = EditorGUILayout.IntField("Height", height);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Render", EditorStyles.boldLabel);

            renderMode = (RenderMode)EditorGUILayout.EnumPopup(
                "Render Mode", renderMode);

            if (renderMode == RenderMode.Blit ||
                renderMode == RenderMode.Auto)
            {
                blitPass = EditorGUILayout.IntField(
                    new GUIContent(
                        "Blit Pass",
                        "-1 = all passes. Try 0 if the result looks wrong."),
                    blitPass);
            }

            includeAlpha = EditorGUILayout.Toggle(
                new GUIContent(
                    "Include Alpha",
                    "Off = opaque RGB PNG. On = keeps the material's alpha."),
                includeAlpha);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);

            outputDirectory = EditorGUILayout.TextField(
                "Directory", outputDirectory);

            if (GUILayout.Button("Choose Output Directory"))
            {
                string initialPath = Path.IsPathRooted(outputDirectory)
                    ? outputDirectory
                    : Path.GetFullPath(outputDirectory);

                if (!Directory.Exists(initialPath))
                    initialPath = Application.dataPath;

                string selectedPath = EditorUtility.OpenFolderPanel(
                    "Choose Output Directory", initialPath, "");

                if (!string.IsNullOrEmpty(selectedPath))
                {
                    string rel = FileUtil.GetProjectRelativePath(selectedPath);
                    outputDirectory =
                        string.IsNullOrEmpty(rel) ? selectedPath : rel;
                }
            }

            fileName = EditorGUILayout.TextField("File Name", fileName);
            EditorGUILayout.LabelField("Output File", GetOutputPath());

            EditorGUILayout.Space();

            if (GUILayout.Button("Bake"))
            {
                if (!Validate())
                    return;

                try
                {
                    BakeMaterial();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EditorUtility.DisplayDialog("Bake Failed", e.Message, "OK");
                }
            }
        }

        private bool Validate()
        {
            if (materialToBake == null)
                return Error("Please select a material to bake.");

            if (width <= 0 || height <= 0)
                return Error("Width and height must be positive integers.");

            if (width > 16384 || height > 16384)
                return Error("Maximum supported size is 16384.");

            if (string.IsNullOrWhiteSpace(outputDirectory))
                return Error("Please specify an output directory.");

            if (string.IsNullOrWhiteSpace(fileName))
                return Error("Please specify a file name.");

            return true;
        }

        private static bool Error(string message)
        {
            EditorUtility.DisplayDialog("Error", message, "OK");
            return false;
        }

        private string GetOutputPath()
        {
            string cleanFileName =
                Path.GetFileNameWithoutExtension((fileName ?? "").Trim());

            return Path.Combine(outputDirectory ?? "", cleanFileName + ".png")
                .Replace("\\", "/");
        }

        // ------------------------------------------------------------
        // Bake
        // ------------------------------------------------------------

        private void BakeMaterial()
        {
            string fullPath = Path.GetFullPath(GetOutputPath());
            string directory = Path.GetDirectoryName(fullPath);

            if (string.IsNullOrEmpty(directory))
                throw new IOException("Invalid output directory.");

            Directory.CreateDirectory(directory);

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D tex = null;
            string usedMode = "";

            try
            {
                // "Default" read/write follows the project color space:
                // sRGB target in Linear projects, plain in Gamma projects.
                rt = new RenderTexture(
                    width, height, 24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Default);

                rt.name = "MaterialBakeRT";
                rt.antiAliasing = 1;

                if (!rt.Create())
                    throw new Exception("Failed to create the bake RenderTexture.");

                switch (renderMode)
                {
                    case RenderMode.Blit:
                        RenderWithBlit(rt);
                        tex = ReadBack(rt);
                        usedMode = "Blit";
                        break;

                    case RenderMode.CameraQuad:
                        RenderWithCamera(rt);
                        tex = ReadBack(rt);
                        usedMode = "Camera";
                        break;

                    default: // Auto
                        RenderWithBlit(rt);
                        tex = ReadBack(rt);
                        usedMode = "Blit (auto)";

                        if (LooksEmpty(tex))
                        {
                            DestroyImmediate(tex);
                            tex = null;

                            RenderWithCamera(rt);
                            tex = ReadBack(rt);
                            usedMode = "Camera (auto fallback)";
                        }
                        break;
                }

                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;

                if (rt != null)
                {
                    rt.Release();
                    DestroyImmediate(rt);
                }

                if (tex != null)
                    DestroyImmediate(tex);
            }

            ImportAsset(fullPath);

            Debug.Log("Material baked (" + usedMode + "): " + fullPath);

            EditorUtility.DisplayDialog(
                "Success",
                "Material baked using " + usedMode + " to:\n" + fullPath,
                "OK");
        }

        // ------------------------------------------------------------
        // Render methods
        // ------------------------------------------------------------

        private void RenderWithBlit(RenderTexture rt)
        {
            RenderTexture.active = null;
            Graphics.Blit(null, rt, materialToBake, blitPass);
        }

        private void RenderWithCamera(RenderTexture rt)
        {
            GameObject quad = null;
            GameObject camObj = null;

            try
            {
                int layer = FindFreeLayer();

                quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "TempMaterialBakeQuad";
                quad.hideFlags = HideFlags.HideAndDontSave;
                quad.layer = layer;
                quad.transform.position = Vector3.zero;
                quad.transform.rotation = Quaternion.identity;

                float aspect = (float)width / height;
                quad.transform.localScale = new Vector3(aspect, 1f, 1f);

                Collider col = quad.GetComponent<Collider>();
                if (col != null)
                    DestroyImmediate(col);

                MeshRenderer mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = materialToBake;
                mr.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                camObj = new GameObject("TempMaterialBakeCamera");
                camObj.hideFlags = HideFlags.HideAndDontSave;

                Camera cam = camObj.AddComponent<Camera>();
                cam.transform.position = new Vector3(0f, 0f, -2f);
                cam.transform.rotation = Quaternion.identity;

                cam.orthographic = true;
                cam.orthographicSize = 0.5f;
                cam.aspect = aspect;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 10f;

                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor =
                    includeAlpha ? Color.clear : Color.black;

                cam.cullingMask = 1 << layer;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.useOcclusionCulling = false;
                cam.targetTexture = rt;

                DisableUrpPostProcessing(camObj);

                cam.Render();
            }
            finally
            {
                if (quad != null)
                    DestroyImmediate(quad);

                if (camObj != null)
                    DestroyImmediate(camObj);
            }
        }

        // Uses reflection so this file compiles without the URP package.
        private static void DisableUrpPostProcessing(GameObject camObj)
        {
            Type dataType = Type.GetType(
                "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, " +
                "Unity.RenderPipelines.Universal.Runtime");

            if (dataType == null)
                return;

            Component data = camObj.GetComponent(dataType);
            if (data == null)
                data = camObj.AddComponent(dataType);

            SetProperty(data, "renderPostProcessing", false);
            SetProperty(data, "renderShadows", false);
        }

        private static void SetProperty(object target, string name, object value)
        {
            PropertyInfo p = target.GetType().GetProperty(
                name, BindingFlags.Public | BindingFlags.Instance);

            if (p != null && p.CanWrite)
                p.SetValue(target, value);
        }

        private static int FindFreeLayer()
        {
            for (int i = 31; i >= 8; i--)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i)))
                    return i;
            }

            return 31;
        }

        // ------------------------------------------------------------
        // Readback / helpers
        // ------------------------------------------------------------

        private Texture2D ReadBack(RenderTexture rt)
        {
            RenderTexture.active = rt;

            Texture2D tex = new Texture2D(
                width, height,
                includeAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24,
                false,
                false);

            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            tex.Apply(false, false);

            RenderTexture.active = null;
            return tex;
        }

        // Samples pixels to detect an all-black / all-empty result.
        private bool LooksEmpty(Texture2D tex)
        {
            var data = tex.GetRawTextureData<byte>();
            int bpp = includeAlpha ? 4 : 3;
            int pixelCount = data.Length / bpp;

            if (pixelCount == 0)
                return true;

            int step = Mathf.Max(1, pixelCount / 8192);

            for (int p = 0; p < pixelCount; p += step)
            {
                int i = p * bpp;

                if (data[i] > 2 || data[i + 1] > 2 || data[i + 2] > 2)
                    return false;
            }

            return true;
        }

        private void ImportAsset(string fullPath)
        {
            AssetDatabase.Refresh();

            string assetPath = FileUtil.GetProjectRelativePath(fullPath);

            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.Ordinal))
                return;

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.textureCompression =
                    TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize =
                    Mathf.Clamp(Mathf.Max(width, height), 32, 16384);
                importer.alphaSource = includeAlpha
                    ? TextureImporterAlphaSource.FromInput
                    : TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = includeAlpha;

                importer.SaveAndReimport();
            }
        }
    }
}