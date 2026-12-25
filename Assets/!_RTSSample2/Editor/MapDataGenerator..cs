using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class MapDataGenerator : EditorWindow
{
    private Texture2D provinceColorMap;
    private ProvinceMapDataDataHolderSO dataHolderSO;

    [MenuItem("Tools/Province Map Data Generator")]
    public static void ShowWindow()
    {
        GetWindow<MapDataGenerator>("Province Map Generator");
    }

    private void OnGUI()
    {
        GUILayout.Label("Province Map Data Generator", EditorStyles.boldLabel);

        provinceColorMap = (Texture2D)EditorGUILayout.ObjectField(
            "Province Color Map (Texture2D)",
            provinceColorMap,
            typeof(Texture2D),
            false);

        dataHolderSO = (ProvinceMapDataDataHolderSO)EditorGUILayout.ObjectField(
            "Output Data Holder SO",
            dataHolderSO,
            typeof(ProvinceMapDataDataHolderSO),
            false);

        EditorGUILayout.Space();

        if (GUILayout.Button("Generate Province Data", GUILayout.Height(40)))
        {
            if (provinceColorMap == null)
            {
                EditorUtility.DisplayDialog("Error", "Please assign a Province Color Map Texture2D.", "OK");
                return;
            }

            if (dataHolderSO == null)
            {
                EditorUtility.DisplayDialog("Error", "Please assign a ProvinceMapDataDataHolderSO to save the generated data.", "OK");
                return;
            }

            if (!provinceColorMap.isReadable)
            {
                EditorUtility.DisplayDialog("Error",
                    "The texture must have 'Read/Write Enabled' checked in its Import Settings.\n\n" +
                    "Select the texture → Inspector → Read/Write Enabled → Apply",
                    "OK");
                return;
            }

            GenerateData();
        }
    }

    private void GenerateData()
    {
        MapContainer mapContainer = MapContainer.Instance;
        if (mapContainer == null)
        {
            EditorUtility.DisplayDialog("Error",
                "No MapContainer found in the current scene.\n\n" +
                "Make sure the MapContainer GameObject is present and active before generating.",
                "OK");
            return;
        }

        int w = provinceColorMap.width;
        int h = provinceColorMap.height;
        Color32[] pixels = provinceColorMap.GetPixels32();

        // Step 1: Convert texture to 2D index map
        int[,] indexMap = new int[h, w];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                indexMap[y, x] = ColorIDUtilities.Color32ToInt(pixels[x + y * w]);
            }
        }

        // Find biggest index (needed for list length)
        int maxIndex = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int id = ColorIDUtilities.Color32ToInt(pixels[i]);
            if (id > maxIndex) maxIndex = id;
        }

        int listSize = maxIndex + 1;

        // Step 2: Compute centers only for provinces that actually exist
        var countDict = new Dictionary<int, int>();
        var sumXDict = new Dictionary<int, long>();
        var sumYDict = new Dictionary<int, long>();

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int id = indexMap[y, x];
                if (!countDict.ContainsKey(id))
                {
                    countDict[id] = 0;
                    sumXDict[id] = 0L;
                    sumYDict[id] = 0L;
                }
                countDict[id]++;
                sumXDict[id] += x;
                sumYDict[id] += y;
            }
        }

        var centers = new Dictionary<int, Vector2>();
        foreach (var id in countDict.Keys)
        {
            if (countDict[id] > 0)
            {
                float mx = sumXDict[id] / (float)countDict[id];
                float my = sumYDict[id] / (float)countDict[id];
                centers[id] = new Vector2(mx, my);
            }
        }

        // Step 3: Find neighbors (8-direction)
        var neighDict = new Dictionary<int, HashSet<int>>();
        int[] dxs = { -1, -1, -1, 0, 0, 1, 1, 1 };
        int[] dys = { -1, 0, 1, -1, 1, -1, 0, 1 };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int id = indexMap[y, x];
                for (int d = 0; d < 8; d++)
                {
                    int nx = x + dxs[d];
                    int ny = y + dys[d];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                    {
                        int nid = indexMap[ny, nx];
                        if (nid != id)
                        {
                            if (!neighDict.ContainsKey(id))
                                neighDict[id] = new HashSet<int>();
                            neighDict[id].Add(nid);
                        }
                    }
                }
            }
        }

        // Step 4: Build list — length = maxIndex + 1, blank slots for missing indices
        List<ProvinceMapData> dataList = new List<ProvinceMapData>(listSize);
        for (int i = 0; i < listSize; i++)
        {
            dataList.Add(new ProvinceMapData { index = i });
        }

        int raycastMissCount = 0;
        int mapLayerMask = LayerMask.GetMask("Map");

        // Fill only indices that actually exist in the color map
        foreach (int id in countDict.Keys)
        {
            ProvinceMapData pData = dataList[id];

            pData.color = ColorIDUtilities.IntToColor32(id);
            pData.center = centers.ContainsKey(id) ? centers[id] : Vector2.zero;
            pData.neighbors = neighDict.ContainsKey(id) ? neighDict[id].ToList() : new List<int>();

            // Raycast top-down from y=10 to find the true terrain height on the Map layer
            Vector3 flatWorldPos = mapContainer.ToMap(pData.center);
            Vector3 rayOrigin = new Vector3(flatWorldPos.x, 10f, flatWorldPos.z);

            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20f, mapLayerMask))
            {
                pData.worldCenter = hit.point;
            }
            else
            {
                pData.worldCenter = flatWorldPos; // fallback: y stays 0
                raycastMissCount++;
                Debug.LogWarning($"[MapDataGenerator] Raycast missed for province index {id} " +
                                 $"at world XZ ({flatWorldPos.x:F1}, {flatWorldPos.z:F1}). " +
                                 $"Falling back to y=0. Check Map layer assignment or mesh coverage.");
            }
        }

        // Save to ScriptableObject
        if (dataHolderSO.provinceMapDataWrapper == null)
            dataHolderSO.provinceMapDataWrapper = new ProvinceMapDataWrapper();

        dataHolderSO.provinceMapDataWrapper.provinceMapDataList = dataList;

        EditorUtility.SetDirty(dataHolderSO);
        AssetDatabase.SaveAssets();

        Debug.Log($"✅ Generated province list of length {listSize} (max index = {maxIndex}). " +
                  $"{countDict.Count} real provinces, rest are blank slots. " +
                  $"Raycast misses: {raycastMissCount}");

        EditorUtility.DisplayDialog("Success",
            $"Generated data list of size {listSize} (biggest index + 1).\n\n" +
            $"• Real provinces: {countDict.Count}\n" +
            $"• Blank slots: {listSize - countDict.Count}\n" +
            $"• Raycast misses (y=0 fallback): {raycastMissCount}\n\n" +
            $"Check the Console for warnings on any missed provinces.",
            "OK");
    }
}