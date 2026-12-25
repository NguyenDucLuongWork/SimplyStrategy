using LgTyLib.Core;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[BurstCompile]
public class CountryDataManager : BaseSingleton<CountryDataManager>
{
    public CountryDataCollection countryDataCollection;
    [SerializeField] private CountryDataViewSO countryDataViewSO;

    private void Start()
    {
        
    }

    protected override void OnDestroy()
    {
        countryDataCollection.Dispose();
        base.OnDestroy();
    }


    public void Init()
    {

        Test_InitCountryData();
    }

    [BurstCompile]
    [System.Obsolete("Testing Function", false)]
    public void Test_InitCountryData()
    {
        NativeArray<FixedString64Bytes> countryStringIDEachProvinces = ProvinceDataManager.Instance.provinceDataCollection.countryStringID;
        NativeArray<int> countryOfProvince = ProvinceDataManager.Instance.provinceDataCollection.countryIndex;
        countryDataCollection = new CountryDataCollection();
        
        NativeList<FixedString64Bytes> countryStringIDList = ProvinceDataManager.Instance.GetCountryStringIDList();
        countryDataCollection.Init(GlobalDefine._countryCapacity);
        for (int provinceIndex = 0; provinceIndex < countryStringIDList.Length; provinceIndex++) {
            NativeList<int>  provinces = ProvinceDataManager.Instance.
                GetProvincesByCountryStringID(countryStringIDList[provinceIndex]);
            CreateCountryFromProvince(countryStringIDList[provinceIndex], provinces);
            
        }

        ProvinceDataManager.Instance.UpdateCountryIndexOfProvincesByCountryStringID();
    }

    [BurstCompile]
    public void CreateCountryFromProvince(FixedString64Bytes stringID, NativeList<int> provinces)
    {
        int index = OccupyIndex();

        // Save index to list
        countryDataCollection.indices.Add(index);

        // Id
        countryDataCollection.stringID[index]=stringID;

        // Color
        countryDataCollection.colors[index] = 
            stringID.Length == 0
                ? new Color(0.03f, 0.07f, 0.12f) // the sea
                : ColorIDUtilities.NationColor(index);

        // Provinces
        foreach (int provinceIndex in provinces)
        {
            countryDataCollection.provinces.Add(index, provinceIndex);
        }

        // NeighborProvinces
        UpdateProvinceNeighborByIDAndProvinces(index,  provinces);
        
    }

    [BurstCompile]
    public void UpdateProvinceNeighborByIDAndProvinces(int intID, NativeList<int> provinces)
    {
        NativeList<int> dataToAdd = ProvinceDataManager.Instance.GetNeightborsByIndices(provinces);
        NativeParallelMultiHashMap<int, int> neighborProvinces = countryDataCollection.neighborProvinces;
        if (neighborProvinces.ContainsKey(intID)) { 
            neighborProvinces.Remove(intID);
        }
        foreach (int province in dataToAdd) { 
            neighborProvinces.Add(intID, province); 
        }
    }

    [BurstCompile]
    private int OccupyIndex()
    {
        var occupiedIndex = countryDataCollection.occupiedIndices;
        for(int i = 0; i < occupiedIndex.Length; i++)
        {
            if(occupiedIndex[i] == 0)
            {
                occupiedIndex[i] = 1;
                return i;
            }
        }

        return 8192;
    }

    public void ViewCountryDataByIndex(int index)
    {
        countryDataViewSO.SetData(
                index,
                countryDataCollection.stringID[index].ToString(),
                countryDataCollection.colors[index],
                countryDataCollection.labels[index],
                GetProvincesByIndex(index).AsArray().ToArray(),
                GetNeighborProvincesByIndex(index).AsArray().ToArray()
            );
    }

    [BurstCompile]
    public NativeList<int> GetProvincesByIndex(int index)
    {
        var countryProvince = countryDataCollection.provinces;
        NativeList<int> provinceOfCountry = new NativeList<int>(512, Allocator.Temp);

        foreach (var province in countryProvince.GetValuesForKey(index))
        {
            provinceOfCountry.Add(province);
        }
        
        return provinceOfCountry;
    }

    [BurstCompile]
    public NativeList<int> GetNeighborProvincesByIndex(int index)
    {
        var neighborProvinces = countryDataCollection.neighborProvinces;
        NativeList<int> neighbors = new NativeList<int>(512, Allocator.Temp);

        foreach (var province in neighborProvinces.GetValuesForKey(index))
        {
            neighbors.Add(province);
        }

        return neighbors;
    }

    public void RandomCountryOccupyRandomNeighborProvince()
    {
        NativeArray<int> provinceCountry = ProvinceDataManager.Instance.provinceDataCollection.countryIndex;
        NativeList<int> provinceIndices = new NativeList<int>(Allocator.TempJob);
        NativeList<int> newCountries = new NativeList<int>(Allocator.TempJob);
        NativeList<int> oldCountries = new NativeList<int>(Allocator.TempJob);
        for (int t = 0; t < 50; t++)
        {
            int provinceToChange = Random.Range(0, GlobalDefine._provinceCount-1);
            NativeList<int> neighbors = ProvinceDataManager.Instance.GetNeighborsByIndex(provinceToChange);
            int countryIndexToSet = provinceCountry[provinceToChange];

            for (int i = 0; i < neighbors.Length; i++)
            {
                if (neighbors[i] == GlobalDefine._provinceCount -1) continue;
                provinceIndices.Add(neighbors[i]);
                newCountries.Add(countryIndexToSet);
            }
        }

        ProvinceDataManager.Instance.
            UpdateCountryOfProvinces(provinceIndices, newCountries);

        provinceIndices.Dispose();
        newCountries.Dispose();
        oldCountries.Dispose();
    }
}