using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

[BurstCompile]
public struct GatherProvincePixelsJob : IJobParallelFor
{
    [ReadOnly] public NativeArray<int> provinceIndices;
    [ReadOnly] public NativeArray<int> writeOffsets;   // prefix sum per province
    [ReadOnly] public NativeArray<int> pixelData;
    [ReadOnly] public NativeArray<int> provinceOffsets;
    [ReadOnly] public NativeArray<int> pixelCounts;

    [NativeDisableParallelForRestriction]
    [WriteOnly] public NativeArray<int2> output;

    public void Execute(int i)
    {
        int provIndex = provinceIndices[i];
        int srcStart = provinceOffsets[provIndex];
        int count = pixelCounts[provIndex];
        int dstStart = writeOffsets[i];

        for (int p = 0; p < count; p++)
        {
            int packed = pixelData[srcStart + p];
            // Inline the UnpackPixel logic so Burst can fully vectorise it
            output[dstStart + p] = new int2(packed >> 16, packed & 0xFFFF);
        }
    }
}