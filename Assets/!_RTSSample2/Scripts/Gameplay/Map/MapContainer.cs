using UnityEngine;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Burst;
using Unity.Mathematics;
using Unity.VisualScripting;
using LgTyLib.Core;
using System.Linq;
using Unity.Jobs;
using System;

public class MapContainer : BaseSingleton<MapContainer>, IInteractable
{
    [Header("MapSize")]
    [SerializeField] public float mapWidth;
    [SerializeField] public float mapLength;
    [SerializeField] public int mapTextureWidth;
    [SerializeField] public int mapTextureHeight;

    [SerializeField] public Vector3 mapTexturePivotPointInWorld;
    [SerializeField] public Texture2D provinceIndexTexture;

    /// <summary>Raised with the province index, or -1 when the sea was clicked.</summary>
    public event Action<int> OnProvinceClicked;
    private Color[] highlightPixels;

    [SerializeField] private Texture2D interactingTexuture;
    [SerializeField] private Texture2D provinceDataBindingTexture;
    [SerializeField] private Texture2D countryDataBindingTexture;

    protected override void Awake()
    {
        base.Awake();
        
    }

    private void Start()
    {
        UpdateProvinceCountryToTexture();
        UpdateCountryColorToTexture();

        ProvinceDataManager.Instance.OnCountryOfProvincesChanged +=
            UpdateProvinceCountryToTexture;
        ProvinceDataManager.Instance.OnCountryOfProvincesChanged +=
            UpdateCountryColorToTexture;
    }
    public InteractableType GetInteractableType()
    {
        return InteractableType.Map;
    }

    public Vector3 GetInteractedPosition()
    {
        throw new System.NotImplementedException();
    }

    public void OnInteract(InteractionType interactionType)
    {
        throw new System.NotImplementedException();
    }

    public void OnInteract(InteractionType interactionType, Vector3 pos)
    {
        if (interactionType == InteractionType.ShowProvinceInfo)
        {
            int provinceIndex = (int)GetProvinceIndex(pos);
            if(provinceIndex >= GlobalDefine._provinceCount)
            {
                Debug.LogWarning("Index out of range of province array");
                return;
            }
            OnProvinceClicked?.Invoke(GameplayManager.Instance.IsLand(provinceIndex) ? provinceIndex : -1);
        }
    }

    [BurstCompile]
    public float GetProvinceIndex(Vector3 position)
    {
        // The map is drawn twice side by side, so wrap around the world.
        float u = Mathf.Repeat((position.x - mapTexturePivotPointInWorld.x) / mapWidth, 1f);
        float v = Mathf.Clamp01((position.z - mapTexturePivotPointInWorld.z) / mapLength);
        int x = Mathf.Min((int)(u * mapTextureWidth), mapTextureWidth - 1);
        int y = Mathf.Min((int)(v * mapTextureHeight), mapTextureHeight - 1);
        return ColorIDUtilities.ColorToInt(provinceIndexTexture.GetPixel(x, y));
    }

    [BurstCompile]
    public Vector3 ToMap(int2 pixel)
    {
        float x = mapWidth * pixel.x / mapTextureWidth;
        float z = mapLength * pixel.y / mapTextureHeight;
        return new Vector3(x, 0, z) + mapTexturePivotPointInWorld;
    }

    [BurstCompile]
    public Vector3 ToMap(Vector2 value)
    {
        float x = mapWidth * value.x / mapTextureWidth;
        float z = mapLength * value.y / mapTextureHeight;
        return new Vector3(x, 0, z) + mapTexturePivotPointInWorld;
    }

    [BurstCompile]
    public Vector3 ToMap(float2 value)
    {
        float x = mapWidth * value.x / mapTextureWidth;
        float z = mapLength * value.y / mapTextureHeight;
        return new Vector3(x, 0, z) + mapTexturePivotPointInWorld;
    }

    public void InitTextureSize()
    {
        mapTextureWidth = provinceIndexTexture.width;
        mapTextureHeight = provinceIndexTexture.height;
    }

    public void Init()
    {
        InitTextureSize();
        Vector3 mapPos = transform.position;
        mapTexturePivotPointInWorld = new Vector3(mapPos.x - mapWidth / 2, mapPos.y, mapPos.z - mapLength / 2);
        int width = interactingTexuture.width;
        int height = interactingTexuture.height;

        Color[] colors = new Color[width * height];

        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = Color.black;
        }

        interactingTexuture.SetPixels(colors);
        interactingTexuture.Apply();
        Debug.Log("Done");

    }

    /// <summary>Makes one province glow on the map. Pass -1 to clear it.</summary>
    public void Highlight(int index)
    {
        highlightPixels ??= new Color[interactingTexuture.width * interactingTexuture.height];
        for (int i = 0; i < highlightPixels.Length; i++) highlightPixels[i] = Color.black;
        if (index >= 0) highlightPixels[index] = Color.white;
        interactingTexuture.SetPixels(highlightPixels);
        interactingTexuture.Apply();
    }

    public int2 IndexToMultiRowUV(int index, Vector2 textureSize) {
        int2 uv;
        float W = textureSize.x;
        float H = textureSize.y;

        uv.x = (int)(index % W); 
        uv.y = (int)Mathf.Floor(index / W);


        return uv;
    }
    
    public Vector3 MapToWorldPosition(Vector2 mapPos)
    {
        Vector3 offsetToPivot = new Vector3(
            mapPos.x / provinceIndexTexture.width * mapWidth, 
            0,
            mapPos.y / provinceIndexTexture.height * mapLength);

        return mapTexturePivotPointInWorld + offsetToPivot;
    }

    public void UpdateProvinceCountryToTexture()
    {
        provinceDataBindingTexture.SetPixels(
            ProvinceDataManager.Instance.
            GetCountryOfProvincesInColorWithDataSize(GlobalDefine._provinceCapacity).ToArray()
            );

        provinceDataBindingTexture.Apply();
    }

    public void UpdateCountryColorToTexture()
    {
        // Country numbers are stored in the province texture with an offset of 5.
        NativeArray<Color> colors = CountryDataManager.Instance.countryDataCollection.colors;
        // The shader reads this texture row by row, so fill all of it, not only the first row.
        Color[] pixels = new Color[countryDataBindingTexture.width * countryDataBindingTexture.height];
        for (int i = 0; i < colors.Length && i + 5 < pixels.Length; i++) pixels[i + 5] = colors[i];
        countryDataBindingTexture.SetPixels(pixels);

        countryDataBindingTexture.Apply();
    }

}