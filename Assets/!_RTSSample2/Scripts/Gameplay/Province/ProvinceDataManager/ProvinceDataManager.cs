using System;
using System.Collections.Generic;
using LgTyLib.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

[BurstCompile]
public partial class ProvinceDataManager : BaseSingleton<ProvinceDataManager>
{
    public int provinceCount {  get; private set; }
    public ProvinceDataCollection provinceDataCollection;
    public ProvinceDataViewSO provinceDataViewSO;
    public MapContainer mapContainer;

    private ProvinceMapDataDataHolderSO provinceMapDataDataHolderSO;

    public Action OnDataUpdated;

    protected override void OnDestroy()
    {
        provinceDataCollection.Dispose();
        base.OnDestroy();
    }

    public void Init()
    {
        provinceMapDataDataHolderSO = ContentManager.Instance.provinceMapDataDataHolderSO;
        provinceCount = GlobalDefine._provinceCount;
        provinceDataCollection.Init(provinceCount);

        InitProvinceMapData(provinceCount);
        InitProvinceStateData(provinceCount, ContentManager.Instance.provinceStateData);

        Test_InitProvinceCenter();
    }

    private void Start()
    {
        RemoveEmptyCountries();
        UpdateCountryLabelsData(
            CountryDataManager.Instance.countryDataCollection.indices
            );

    }

    public void ViewProvinceDataByIndex(int index)
    {
        provinceDataViewSO.SetData(
            provinceDataCollection.GetProvinceData(index)
            );

        CountryDataManager.Instance.ViewCountryDataByIndex(provinceDataCollection.GetProvinceData(index).countryIndex);
    }

    public void InitProvinceMapData(int provinceCount)
    {
        NativeParallelMultiHashMap<int, int> neighbors = provinceDataCollection.neighbors;
        for (int i = 0; i < provinceCount; i++) { 
            List<int> neighborsList = provinceMapDataDataHolderSO.provinceMapDataWrapper.
                provinceMapDataList[i].neighbors;
            for(int j = 0; j < neighborsList.Count; j++)
            {
                neighbors.Add(i, neighborsList[j]);
            }            
        }
    }

    public void InitProvinceStateData(int provinceCount, TextAsset source)
    {
        List<ProvinceStateData> provinces = CSVRuntimeLoader.Load<ProvinceStateData>(source);
        NativeArray<int> countryID = provinceDataCollection.countryIndex;
        for (int i = 0; i < provinceCount; i++) {
            //countryID[i] = provinces[i].index;
            provinceDataCollection.countryStringID[i] = provinces[i].country;
        }
    }

    public void Test_InitProvinceCenter()
    {
        NativeArray<float3> centers = provinceDataCollection.centers;
        List<ProvinceMapData> provinceMapDatas = provinceMapDataDataHolderSO.provinceMapDataWrapper.provinceMapDataList;

        int mapLayerMask = LayerMask.GetMask("Map");

        for (int i = 0; i < GlobalDefine._provinceCount; i++)
        {
            // Base position from your map conversion
            float3 worldPos = MapContainer.Instance
                .MapToWorldPosition(provinceMapDatas[i].center);

            // Start raycast from above
            Vector3 rayOrigin = new Vector3(worldPos.x, worldPos.y + 20f, worldPos.z);

            Ray ray = new Ray(rayOrigin, Vector3.down);

            if (Physics.Raycast(ray, out RaycastHit hit, 50f, mapLayerMask))
            {
                centers[i] = hit.point;
            }
            else
            {
                // fallback (important to avoid garbage data)
                centers[i] = worldPos;
            }
        }
    }

    [Obsolete]
    public void Test_RandomPop()
    {
        var pop = provinceDataCollection.populationMetrics.population;
        var popChange = provinceDataCollection.populationMetrics.populationChange;
        for(int i = 0;i < provinceCount; i++)
        {
            pop[i] = Random.Range(0f, 100f);
            popChange[i] = Random.value;
        }
    }

    public void UpdateData()
    {
        // Update population
        var updatePopulationJob = new UpdateProvincePopulationJob
        {
            provincePopulationMetrics = provinceDataCollection.populationMetrics
        };
        updatePopulationJob.Schedule(provinceCount, 64).Complete();

        OnDataUpdated?.Invoke();   
    }
}


