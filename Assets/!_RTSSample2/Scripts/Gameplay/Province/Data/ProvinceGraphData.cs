using System.Collections.Generic;
using Unity.Collections;

public struct ProvinceGraphData
{
    public NativeArray<int> provincesNeighbors;
    public NativeArray<int> provincesNeighborsStartingIndex;

    public void Init(NativeParallelMultiHashMap<int, int> neighborMap, int provinceCount)
    {
        provincesNeighborsStartingIndex = new NativeArray<int>(
            provinceCount + 1, Allocator.Persistent);

        // pass 1 — count neighbors per province
        for (int i = 0; i < provinceCount; i++)
            provincesNeighborsStartingIndex[i + 1] = neighborMap.CountValuesForKey(i);

        // pass 2 — prefix sum to get starts
        for (int i = 1; i <= provinceCount; i++)
            provincesNeighborsStartingIndex[i] += provincesNeighborsStartingIndex[i - 1];

        // now [provinceCount] = total neighbor count, use it
        int totalNeighbors = provincesNeighborsStartingIndex[provinceCount];
        provincesNeighbors = new NativeArray<int>(totalNeighbors, Allocator.Persistent);

        // pass 3 — fill flat array
        var cursor = new NativeArray<int>(provinceCount, Allocator.Temp);
        for (int i = 0; i < provinceCount; i++)
        {
            if (!neighborMap.TryGetFirstValue(i, out int neighbor, out var it))
                continue;
            do
            {
                int pos = provincesNeighborsStartingIndex[i] + cursor[i];
                provincesNeighbors[pos] = neighbor;
                cursor[i]++;
            }
            while (neighborMap.TryGetNextValue(out neighbor, ref it));
        }
        cursor.Dispose();
    }

    // overload for Dictionary<int, List<int>> if building from managed side
    public void Init(Dictionary<int, List<int>> neighborMap, int provinceCount)
    {
        provincesNeighborsStartingIndex = new NativeArray<int>(
            provinceCount + 1, Allocator.Persistent);

        for (int i = 0; i < provinceCount; i++)
            provincesNeighborsStartingIndex[i + 1] =
                neighborMap.TryGetValue(i, out var list) ? list.Count : 0;

        for (int i = 1; i <= provinceCount; i++)
            provincesNeighborsStartingIndex[i] += provincesNeighborsStartingIndex[i - 1];

        int totalNeighbors = provincesNeighborsStartingIndex[provinceCount];
        provincesNeighbors = new NativeArray<int>(totalNeighbors, Allocator.Persistent);

        for (int i = 0; i < provinceCount; i++)
        {
            if (!neighborMap.TryGetValue(i, out var list)) continue;
            int start = provincesNeighborsStartingIndex[i];
            for (int j = 0; j < list.Count; j++)
                provincesNeighbors[start + j] = list[j];
        }
    }

    public void Dispose()
    {
        provincesNeighbors.Dispose();
        provincesNeighborsStartingIndex.Dispose();
    }

    public void GetNeighborsRange(int provinceIndex, out int startIndex, out int endIndex)
    {
        startIndex = provincesNeighborsStartingIndex[provinceIndex];
        endIndex = provincesNeighborsStartingIndex[provinceIndex + 1];
    }
}

public static class ProvinceGraphDataUtils
{
    public static NativeArray<int> GetNeighborsByIndex(
        in ProvinceGraphData data,
        int provinceIndex,
        Allocator allocator)
    {
        data.GetNeighborsRange(provinceIndex, out int start, out int end);
        int length = end - start;
        var neighbors = new NativeArray<int>(length, allocator);
        for (int i = 0; i < length; i++)
            neighbors[i] = data.provincesNeighbors[start + i];
        return neighbors;
    }
}