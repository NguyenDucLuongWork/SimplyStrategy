using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

public partial class ProvinceDataManager
{
    [BurstCompile]
    public NativeList<int> GetNeighborsByIndex(int index)
    {
        NativeParallelMultiHashMap<int, int> neighbors = provinceDataCollection.neighbors;
        NativeList<int> result = new NativeList<int>(32, Allocator.Temp);

        // GetValuesForKey returns all values associated with the specific key
        foreach (int neighbor in neighbors.GetValuesForKey(index))
        {
            result.Add(neighbor);
        }

        return result;
    }

    [BurstCompile]
    public NativeList<int> GetNeightborsByIndices(NativeList<int> indices)
    {
        NativeList<int> neighbors = new NativeList<int>(256, Allocator.Temp);
        foreach (int index in indices)
        {
            NativeList<int> neighborOfThisIndex = GetNeighborsByIndex(index);
            foreach (int neighbor in neighborOfThisIndex)
            {
                if (!neighbors.Contains(neighbor) && !indices.Contains(neighbor))
                {
                    neighbors.Add(neighbor);
                }
            }
        }
        return neighbors;
    }

    [BurstCompile]
    public NativeList<int> GetProvincesByCountryStringID(FixedString64Bytes countryStringID) {
        NativeList<int> provinces =  new NativeList<int>(256, Allocator.Temp);
        NativeArray<FixedString64Bytes> countryStringIDList = provinceDataCollection.countryStringID;

        for (int i = 0; i < GlobalDefine._provinceCount; i++) { 
            if(countryStringID == countryStringIDList[i])
            {
                provinces.Add(i);
            }
        }
        return provinces;   
    }

    [BurstCompile]
    public NativeList<FixedString64Bytes> GetCountryStringIDList()
    {
        NativeList<FixedString64Bytes> countries = new NativeList<FixedString64Bytes>(GlobalDefine._countryCapacity, Allocator.Temp);
        NativeArray<FixedString64Bytes> countryEachProvince = provinceDataCollection.countryStringID;
        for(int i = 0; i < GlobalDefine._provinceCount; i++)
        {
            if (!countries.Contains(countryEachProvince[i])){
                countries.Add(countryEachProvince[i]);
            }
        }
        return countries;
    }

    [BurstCompile]
    public NativeArray<Color> GetCountryOfProvincesInColorWithDataSize(int dataSize)
    {
        NativeArray<int> countryOfProvince = 
            provinceDataCollection.controllerIndex; // the map shows who holds the land
        NativeArray<Color> countryOfProvincesInColor = 
            new NativeArray<Color>(dataSize, Allocator.Temp);

        for(int i = 0; i < GlobalDefine._provinceCount; i++)
        {
            countryOfProvincesInColor[i] = ColorIDUtilities.IntToColor(countryOfProvince[i]+5);
        }

        return countryOfProvincesInColor;
    }
}