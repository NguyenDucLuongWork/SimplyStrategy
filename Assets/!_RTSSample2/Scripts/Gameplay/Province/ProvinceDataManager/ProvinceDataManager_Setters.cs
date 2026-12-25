using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

public partial class ProvinceDataManager
{
    public Action OnCountryOfProvincesChanged;
    public Action OnCountryLabelDataChanged;

    public void UpdateCountryIndexOfProvincesByCountryStringID()
    {
        var job = new UpdateCountryIndexOfProvincesJob
        {
            countryStringID = CountryDataManager.Instance.countryDataCollection.stringID,
            countryIndices = CountryDataManager.Instance.countryDataCollection.indices.AsArray(),
            provinceCountryStringID = provinceDataCollection.countryStringID,
            provinceCountryIndex = provinceDataCollection.countryIndex
        };
        job.Schedule(GlobalDefine._provinceCount, 64).Complete();
    }
    public void UpdateCountryOfProvinces(NativeList<int> provinceIndices, NativeList<int> newCountries)
    {
        NativeList<int> oldCountries = new NativeList<int>(provinceIndices.Length, Allocator.TempJob);
        NativeList<int> changedCountries = new NativeList<int>(Allocator.Temp);

        for (int i = 0; i < provinceIndices.Length; i++)
        {
            int oldCountry = provinceDataCollection.countryIndex[provinceIndices[i]];
            int newCountry = newCountries[i];

            oldCountries.Add(oldCountry);

            if (!changedCountries.Contains(oldCountry)) changedCountries.Add(oldCountry);
            if (!changedCountries.Contains(newCountry)) changedCountries.Add(newCountry);
        }

        var job = new UpdateCountryOfProvincesJob
        {
            provincesToChange = provinceIndices,
            newCountries = newCountries,
            oldCountries = oldCountries,
            countryOfProvinces = provinceDataCollection.countryIndex,
            provincesOfCountry = CountryDataManager.Instance.countryDataCollection.provinces,
            occupiedIndices = CountryDataManager.Instance.countryDataCollection.occupiedIndices,
            indices = CountryDataManager.Instance.countryDataCollection.indices,
        };
        job.Schedule().Complete();

        oldCountries.Dispose();

        UpdateCountryLabelsData(changedCountries);
        OnCountryOfProvincesChanged?.Invoke();
        OnCountryLabelDataChanged?.Invoke();
        changedCountries.Dispose();
    }

    public void UpdateCountryLabelsData(NativeList<int> countryIndices)
        => UpdateCountryLabelsData(countryIndices.AsArray());

    public void UpdateCountryLabelsData(NativeArray<int> countryIndices)
    {
        NativeArray<LabelData> labels = CountryDataManager.Instance.countryDataCollection.labels;

        for (int i = 0; i < countryIndices.Length; i++)
        {
            int countryIndex = countryIndices[i];

            NativeArray<int> provincesAlias = CountryDataManager.Instance.GetProvincesByIndex(countryIndex).AsArray();
            NativeArray<int> provinces = new NativeArray<int>(provincesAlias, Allocator.TempJob); // ← owned copy

            NativeArray<int> neighborProvinces = CountryDataManager.Instance.GetNeighborProvincesByIndex(countryIndex).ToArray(Allocator.TempJob);

            NativeReference<LabelData> result =
                new NativeReference<LabelData>(Allocator.TempJob);

            new LabelSpineJobGraph
            {
                all_ProvincesCenters = provinceDataCollection.centers,
                all_ProvincesNeighbors = provinceDataCollection.neighbors,
                countryProvinces = provinces,
                neighborProvinces = neighborProvinces,
                result = result,
            }.Schedule().Complete();

            labels[countryIndex] = result.Value;
            neighborProvinces.Dispose();
            result.Dispose();
            provinces.Dispose();         
        }

        OnCountryLabelDataChanged?.Invoke();
    }
    public void RemoveEmptyCountries()
    {
        CountryDataCollection cdc = CountryDataManager.Instance.countryDataCollection;

        for (int i = cdc.indices.Length - 1; i >= 0; i--)
        {
            int countryIndex = cdc.indices[i];
            if (!cdc.provinces.ContainsKey(countryIndex))
            {
                cdc.occupiedIndices[countryIndex] = 0;
                cdc.indices.RemoveAtSwapBack(i);
            }
        }
    }
}