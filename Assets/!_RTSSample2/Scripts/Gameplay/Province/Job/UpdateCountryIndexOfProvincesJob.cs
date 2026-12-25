using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

[BurstCompile]
public struct UpdateCountryIndexOfProvincesJob : IJobParallelFor
{
    [ReadOnly] public NativeArray<FixedString64Bytes> countryStringID;
    [ReadOnly] public NativeArray<int> countryIndices;
    [ReadOnly] public NativeArray<FixedString64Bytes> provinceCountryStringID;
    public NativeArray<int> provinceCountryIndex;

    public void Execute(int i)
    {
        FixedString64Bytes countryOfProvince = provinceCountryStringID[i];
        bool found = false;
        for (int j = 0; j < countryIndices.Length; j++)
        {
            int countryIndex = countryIndices[j];
            if (countryOfProvince == countryStringID[countryIndex])
            {
                provinceCountryIndex[i] = countryIndex;
                found = true;
                break;
            }
        }
        if (!found)
            provinceCountryIndex[i] = -1;
    }
}

