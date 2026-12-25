#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;

[CustomEditor(typeof(GradientData))]
public class GradientDataEditor : Editor
{
    private int imageWidth = 256;
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        GradientData gradientData = (GradientData)target;
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Gradient", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        Gradient newGradient = EditorGUILayout.GradientField("Gradient", gradientData.gradient);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(gradientData, "Change Gradient");
            gradientData.gradient = newGradient;
            EditorUtility.SetDirty(gradientData);
        }
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Generate Texture", EditorStyles.boldLabel);
        imageWidth = EditorGUILayout.IntField("Image Width", imageWidth);
        imageWidth = Mathf.Max(1, imageWidth);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save"))
            SaveGradientTexture(false);
        if (GUILayout.Button("Save As"))
            SaveGradientTexture(true);
        EditorGUILayout.EndHorizontal();
        serializedObject.ApplyModifiedProperties();
    }
    private void SaveGradientTexture(bool forceDialog)
    {
        GradientData gradientData = (GradientData)target;
        string path;
        if (forceDialog)
        {
            string assetPath = AssetDatabase.GetAssetPath(gradientData);
            string directory = Path.GetDirectoryName(assetPath);
            string osDirectory = Application.dataPath + (directory.Length > 6 ? directory.Substring(6) : "");
            string fullPath = EditorUtility.SaveFilePanel(
                "Save Gradient Texture",
                osDirectory,
                gradientData.name + "_Gradient.png",
                "png"
            );
            if (string.IsNullOrEmpty(fullPath)) return;
            if (!fullPath.StartsWith(Application.dataPath))
            {
                EditorUtility.DisplayDialog("Error", "Please save the texture inside the Assets folder.", "OK");
                return;
            }
            path = "Assets" + fullPath.Substring(Application.dataPath.Length);
            gradientData.lastSavedPath = path;
            EditorUtility.SetDirty(gradientData);
        }
        else
        {
            string assetPath = AssetDatabase.GetAssetPath(gradientData);
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogError("Could not find asset path.");
                return;
            }
            string directory = Path.GetDirectoryName(assetPath);
            string filename = gradientData.name + "_Gradient.png";
            path = Path.Combine(directory, filename).Replace("\\", "/");
            gradientData.lastSavedPath = path;
            EditorUtility.SetDirty(gradientData);
        }
        Texture2D texture = new Texture2D(imageWidth, 1, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] colors = new Color[imageWidth];
        for (int i = 0; i < imageWidth; i++)
        {
            float t = i / (float)(imageWidth - 1);
            Color c = gradientData.Evaluate(t);
            // Convert from linear to gamma so the saved PNG matches
            // what the Gradient editor displays
            colors[i] = c.gamma;
        }
        texture.SetPixels(colors);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        AssetDatabase.Refresh();
        // After refresh, mark the texture as sRGB so Unity
        // converts it back to linear at import time correctly
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }
        Debug.Log("Gradient texture saved to: " + path);
        DestroyImmediate(texture);
    }
}
#endif