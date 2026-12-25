using Unity.Burst;
using Unity.Jobs;

/// <summary>Daily population growth. populationChange is the growth rate per year.</summary>
[BurstCompile]
public struct UpdateProvincePopulationJob : IJobParallelFor
{
    public ProvincePopulationMetrics provincePopulationMetrics;

    public void Execute(int index)
    {
        provincePopulationMetrics.population[index] *=
            1f + provincePopulationMetrics.populationChange[index] / 365f;
    }
}
