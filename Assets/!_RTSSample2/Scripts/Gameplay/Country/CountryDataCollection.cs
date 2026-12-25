using Unity.Burst;
using Unity.Collections;
using UnityEngine;

[BurstCompile]
public struct CountryDataCollection
{
    public NativeArray<byte> occupiedIndices; //an array to save what index are in use

    public NativeList<int> indices;
    // Country data
    public NativeArray<FixedString64Bytes> stringID;
    public NativeArray<Color> colors;
    public NativeArray<LabelData> labels;
    public NativeParallelMultiHashMap<int, int> provinces;// <countryIndex, provinceIndex>;
    public NativeParallelMultiHashMap<int, int> neighborProvinces; //<countryIndex, provinceIndex>;
    public NativeParallelMultiHashMap<int, int> neighborCountries;

    [BurstCompile]
    public void Init(int countryCount)
    {
        occupiedIndices = new NativeArray<byte>(countryCount, Allocator.Persistent);
        for(int i = 0; i < occupiedIndices.Length; i++)
        {
            occupiedIndices[i] = 0;
        }
        indices = new NativeList<int>(countryCount, Allocator.Persistent);


        stringID =  new NativeArray<FixedString64Bytes>(countryCount, Allocator.Persistent);


        colors = new NativeArray<Color>(countryCount, Allocator.Persistent);
        labels = new NativeArray<LabelData>(countryCount, Allocator.Persistent);
        provinces = new NativeParallelMultiHashMap<int, int>(countryCount, Allocator.Persistent);
        neighborProvinces = new NativeParallelMultiHashMap<int, int>(countryCount, Allocator.Persistent); ;
    }

    [BurstCompile]
    public void Dispose()
    {
        occupiedIndices.Dispose();
        indices.Dispose();

        stringID.Dispose();

        colors.Dispose();
        labels.Dispose();
        provinces.Dispose();
        neighborProvinces.Dispose();
    }
} 