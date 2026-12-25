using Unity.Collections;

public struct ProvincePopulationMetrics
{
    public NativeArray<float> population;
    public NativeArray<float> populationChange;

    public void Init(int provinceCount)
    {
        population = new NativeArray<float>(provinceCount, Allocator.Persistent);
        populationChange = new NativeArray<float>(provinceCount, Allocator.Persistent);
    }

    public void Dispose()
    {
        population.Dispose();
        populationChange.Dispose();
    }
}