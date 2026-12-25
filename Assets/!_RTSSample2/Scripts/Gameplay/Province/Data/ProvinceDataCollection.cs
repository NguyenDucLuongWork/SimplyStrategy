using Unity.Collections;
using Unity.Mathematics;

public struct ProvinceDataCollection
{
    // Map data;
    public NativeParallelMultiHashMap<int, int> neighbors;
    public NativeArray<float3> centers;

    public NativeArray<FixedString64Bytes> countryStringID;

    public NativeArray<int> countryIndex;      // who owns the province
    public NativeArray<int> controllerIndex;   // who holds it right now (differs during a war)
    public NativeArray<float> development;

    public ProvincePopulationMetrics populationMetrics;



    public void Init(int provinceCount)
    {
        neighbors = new NativeParallelMultiHashMap<int, int>(provinceCount,  Allocator.Persistent);
        centers = new NativeArray<float3>(provinceCount, Allocator.Persistent);

        countryStringID = new NativeArray<FixedString64Bytes>(provinceCount, Allocator.Persistent);
        countryIndex = new NativeArray<int>(provinceCount, Allocator.Persistent);
        controllerIndex = new NativeArray<int>(provinceCount, Allocator.Persistent);
        development = new NativeArray<float>(provinceCount, Allocator.Persistent);
        
        populationMetrics.Init(provinceCount);
    }

    public void Dispose()
    {
        neighbors.Dispose();
        centers.Dispose();
        countryStringID.Dispose();
        countryIndex.Dispose();
        controllerIndex.Dispose();
        development.Dispose();

        populationMetrics.Dispose();
    }

    public ProvinceGameData GetProvinceGameData(int provinceIndex)
    {
        return new ProvinceGameData
        {
            index = provinceIndex,
            countryIndex = countryIndex[provinceIndex],
            population = populationMetrics.population[provinceIndex],
            populationChange = populationMetrics.populationChange[provinceIndex]
        };
    }

    public ProvinceData GetProvinceData(int provinceIndex)
    {
        return new ProvinceData
        {
            index = provinceIndex,
            countryIndex = countryIndex[provinceIndex],
            population = populationMetrics.population[provinceIndex],
            populationChange = populationMetrics.populationChange[provinceIndex]
        };
    }
}