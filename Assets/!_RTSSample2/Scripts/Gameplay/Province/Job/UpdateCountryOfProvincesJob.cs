using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

[BurstCompile]
public struct UpdateCountryOfProvincesJob : IJob
{
    public NativeList<int> provincesToChange;
    public NativeList<int> newCountries;
    [ReadOnly] public NativeList<int> oldCountries;
    public NativeArray<int> countryOfProvinces;
    public NativeParallelMultiHashMap<int, int> provincesOfCountry;
    public NativeArray<byte> occupiedIndices;
    public NativeList<int> indices;

    public void Execute()
    {
        // Step 1: Transfer all provinces
        for (int i = 0; i < provincesToChange.Length; i++)
        {
            int province = provincesToChange[i];
            int oldCountry = oldCountries[i];
            int newCountry = newCountries[i];

            if (oldCountry == newCountry) continue;

            // Validate: province must currently belong to oldCountry
            if (countryOfProvinces[province] != oldCountry) continue;

            provincesOfCountry.Remove(oldCountry, province);
            provincesOfCountry.Add(newCountry, province);
            countryOfProvinces[province] = newCountry;
        }

        // Step 2: Check old countries for death (must be after Step 1 is fully done)
        for (int i = 0; i < oldCountries.Length; i++)
        {
            int oldCountry = oldCountries[i];

            // Guard: already marked dead, skip
            if (occupiedIndices[oldCountry] == 0) continue;

            // If no provinces remain, deactivate
            if (!provincesOfCountry.ContainsKey(oldCountry))
            {
                occupiedIndices[oldCountry] = 0;

                int idx = indices.IndexOf(oldCountry);
                if (idx >= 0)
                    indices.RemoveAtSwapBack(idx);
            }
        }
    }
}