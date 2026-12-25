using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

/// <summary>
/// Label placement for complex/non-convex country shapes.
///
/// Algorithm:
///   0. BFS → largest connected component (LCC).
///   1. Compute the PCA axis (eigenvector of the 2x2 covariance matrix of province
///      centers). This is always the true visual "long axis", even for blobs like
///      Burkina Faso where graph diameter picks two random peripheral nodes.
///   2. As a tiebreaker / non-convex correction, also run the double-BFS diameter
///      axis. Pick whichever axis produces a larger best score.
///   3. For the chosen axis, project all LCC centers and all neighbor centers.
///   4. Single sliding-window search that records bestPerpMid inline so the
///      world center is computed correctly (no duplicate loop).
///   5. safeHW is computed as the minimum distance from the window's perpMid to
///      any NEIGHBOR center that falls inside the axial window — strictly, no
///      soft tolerance. LCC provinces are never shrinking factors.
/// </summary>
[BurstCompile]
public struct LabelSpineJobGraph : IJob
{
    [ReadOnly] public NativeArray<float3> all_ProvincesCenters;
    [ReadOnly] public NativeParallelMultiHashMap<int, int> all_ProvincesNeighbors;
    [ReadOnly] public NativeArray<int> countryProvinces;
    [ReadOnly] public NativeArray<int> neighborProvinces;
    public NativeReference<LabelData> result;

    public void Execute()
    {
        int n = countryProvinces.Length;
        if (n == 0) { result.Value = default; return; }

        // ── 0. Largest connected component ───────────────────────────────────
        NativeArray<int> lccIndices = GetLargestComponent(n);
        int lccN = lccIndices.Length;

        NativeArray<float2> pts = new NativeArray<float2>(lccN, Allocator.Temp);
        NativeHashSet<int> lccSet = new NativeHashSet<int>(lccN, Allocator.Temp);
        NativeHashMap<int, int> globalToLccLocal = new NativeHashMap<int, int>(lccN, Allocator.Temp);
        float peakY = 0f;
        float2 centroid = float2.zero;

        for (int i = 0; i < lccN; i++)
        {
            int gi = lccIndices[i];
            float3 c = all_ProvincesCenters[gi];
            pts[i] = Xz(c);
            peakY += c.y;
            centroid += pts[i];
            lccSet.Add(gi);
            globalToLccLocal[gi] = i;
        }
        peakY /= lccN;
        centroid /= lccN;

        // Neighbor projections (shared across both axis candidates)
        int nb = neighborProvinces.Length;
        NativeArray<float2> nbPts = new NativeArray<float2>(nb, Allocator.Temp);
        for (int i = 0; i < nb; i++)
            nbPts[i] = Xz(all_ProvincesCenters[neighborProvinces[i]]);

        // ── 1. PCA axis ───────────────────────────────────────────────────────
        float2 pcaAxis = ComputePcaAxis(pts, lccN, centroid);

        // ── 2. Graph-diameter axis ────────────────────────────────────────────
        int endA = BfsFarthest(0, lccIndices, lccN, globalToLccLocal, lccSet);
        int endB = BfsFarthest(endA, lccIndices, lccN, globalToLccLocal, lccSet);
        float2 diamVec = pts[endB] - pts[endA];
        float diamLen = math.length(diamVec);
        float2 diamAxis = diamLen > 1e-4f ? diamVec / diamLen : pcaAxis;

        // ── 3. Evaluate both axes, keep best ──────────────────────────────────
        LabelData pcaResult = EvaluateAxis(pcaAxis, centroid, pts, lccN, nbPts, nb, peakY);
        LabelData diamResult = EvaluateAxis(diamAxis, pts[endA], pts, lccN, nbPts, nb, peakY);

        float pcaScore = pcaResult.worldLength * pcaResult.worldHeight;
        float diamScore = diamResult.worldLength * diamResult.worldHeight;

        result.Value = pcaScore >= diamScore ? pcaResult : diamResult;

        // Cleanup
        lccIndices.Dispose();
        pts.Dispose();
        lccSet.Dispose();
        globalToLccLocal.Dispose();
        nbPts.Dispose();
    }

    // ── Evaluate one axis candidate, return best LabelData ────────────────────
    private LabelData EvaluateAxis(float2 axisDir, float2 spineOrigin,
                                   NativeArray<float2> pts, int lccN,
                                   NativeArray<float2> nbPts, int nb,
                                   float peakY)
    {
        // Ensure axisDir points to positive X half (deterministic orientation)
        if (axisDir.x < 0f || (axisDir.x == 0f && axisDir.y < 0f))
            axisDir = -axisDir;

        float2 perpDir = new float2(-axisDir.y, axisDir.x);

        // Project LCC provinces
        NativeArray<float> axialPos = new NativeArray<float>(lccN, Allocator.Temp);
        NativeArray<float> perpPos = new NativeArray<float>(lccN, Allocator.Temp);
        float axialMin = float.MaxValue, axialMax = float.MinValue;

        for (int i = 0; i < lccN; i++)
        {
            float2 d = pts[i] - spineOrigin;
            axialPos[i] = math.dot(d, axisDir);
            perpPos[i] = math.dot(d, perpDir);
            if (axialPos[i] < axialMin) axialMin = axialPos[i];
            if (axialPos[i] > axialMax) axialMax = axialPos[i];
        }

        // Project neighbors
        NativeArray<float> nbAxial = new NativeArray<float>(nb, Allocator.Temp);
        NativeArray<float> nbPerp = new NativeArray<float>(nb, Allocator.Temp);
        for (int i = 0; i < nb; i++)
        {
            float2 d = nbPts[i] - spineOrigin;
            nbAxial[i] = math.dot(d, axisDir);
            nbPerp[i] = math.dot(d, perpDir);
        }

        float totalSpan = axialMax - axialMin;
        if (totalSpan < 1e-4f) totalSpan = 1f;

        const int HlSteps = 8;
        const int NumSteps = 64;   // more candidates → better coverage for large countries

        float bestScore = -1f;
        float bestHL = 0.5f;
        float bestHW = 0.5f;
        float bestCenter = (axialMin + axialMax) * 0.5f;
        float bestPerpMid = 0f;

        for (int hlStep = 1; hlStep <= HlSteps; hlStep++)
        {
            float candidateHL = totalSpan * (hlStep / (float)HlSteps) * 0.5f;

            for (int step = 0; step < NumSteps; step++)
            {
                float t = step / (float)(NumSteps - 1);
                // Allow the window center to range from axialMin+HL to axialMax-HL
                float centerA = axialMin + candidateHL + (totalSpan - 2f * candidateHL) * t;
                float windowLo = centerA - candidateHL;
                float windowHi = centerA + candidateHL;

                // Safety clamp (floating-point rounding)
                if (windowLo < axialMin - 1e-3f) continue;
                if (windowHi > axialMax + 1e-3f) continue;

                // Perp range of LCC provinces in this window
                float perpMin = float.MaxValue, perpMax = float.MinValue;
                int countInWindow = 0;
                for (int i = 0; i < lccN; i++)
                {
                    if (axialPos[i] < windowLo || axialPos[i] > windowHi) continue;
                    countInWindow++;
                    if (perpPos[i] < perpMin) perpMin = perpPos[i];
                    if (perpPos[i] > perpMax) perpMax = perpPos[i];
                }
                if (countInWindow == 0) continue;

                float perpMid = (perpMin + perpMax) * 0.5f;
                float innerHW = (perpMax - perpMin) * 0.5f;

                // Safe half-width = minimum distance from perpMid to any NEIGHBOR
                // whose axial position falls inside the window.
                // We start from innerHW (the actual extent of LCC provinces) and
                // only shrink when a neighbor is closer than that.
                float safeHW = innerHW;
                for (int i = 0; i < nb; i++)
                {
                    if (nbAxial[i] < windowLo || nbAxial[i] > windowHi) continue;
                    float dist = math.abs(nbPerp[i] - perpMid);
                    if (dist < safeHW) safeHW = dist;
                }
                safeHW = math.max(safeHW, 0.05f);

                float score = candidateHL * safeHW;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestHL = candidateHL;
                    bestHW = safeHW;
                    bestCenter = centerA;
                    bestPerpMid = perpMid;
                }
            }
        }

        float2 worldCenter2D = spineOrigin
                             + axisDir * bestCenter
                             + perpDir * bestPerpMid;

        axialPos.Dispose();
        perpPos.Dispose();
        nbAxial.Dispose();
        nbPerp.Dispose();

        return new LabelData
        {
            worldCenter = new float3(worldCenter2D.x, peakY, worldCenter2D.y),
            worldDirection = math.normalize(new float3(axisDir.x, 0f, axisDir.y)),
            worldLength = bestHL * 2f,
            worldHeight = bestHW * 2f,
        };
    }

    // ── PCA: eigenvector for the largest eigenvalue of the 2×2 covariance ────
    // Uses the power iteration trick: for a 2×2 symmetric matrix the principal
    // eigenvector can be found analytically from the off-diagonal element.
    private static float2 ComputePcaAxis(NativeArray<float2> pts, int n, float2 centroid)
    {
        float cxx = 0f, czz = 0f, cxz = 0f;
        for (int i = 0; i < n; i++)
        {
            float2 d = pts[i] - centroid;
            cxx += d.x * d.x;
            czz += d.y * d.y;
            cxz += d.x * d.y;
        }
        // Analytic eigenvector of [[cxx,cxz],[cxz,czz]]
        // λ = (cxx+czz)/2 ± sqrt(((cxx-czz)/2)^2 + cxz^2)
        float diff = (cxx - czz) * 0.5f;
        float lambda = (cxx + czz) * 0.5f + math.sqrt(diff * diff + cxz * cxz);
        float2 v = math.normalize(new float2(cxz, lambda - cxx));
        // Degenerate: perfectly circular cluster
        if (!math.any(math.isfinite(v))) v = new float2(1f, 0f);
        return v;
    }

    // ── BFS: find the farthest node from a start local index ─────────────────
    private int BfsFarthest(int startLocal, NativeArray<int> lccIndices, int lccN,
                             NativeHashMap<int, int> globalToLocal,
                             NativeHashSet<int> lccSet)
    {
        NativeArray<bool> visited = new NativeArray<bool>(lccN, Allocator.Temp);
        NativeArray<int> queue = new NativeArray<int>(lccN, Allocator.Temp);
        visited[startLocal] = true;
        queue[0] = startLocal;
        int head = 0, tail = 1, farthest = startLocal;

        while (head < tail)
        {
            int localIdx = queue[head++];
            int globalIdx = lccIndices[localIdx];
            farthest = localIdx;

            if (all_ProvincesNeighbors.TryGetFirstValue(globalIdx, out int nbGlobal, out var it))
            {
                do
                {
                    if (!lccSet.Contains(nbGlobal)) continue;
                    if (!globalToLocal.TryGetValue(nbGlobal, out int nbLocal)) continue;
                    if (visited[nbLocal]) continue;
                    visited[nbLocal] = true;
                    queue[tail++] = nbLocal;
                }
                while (all_ProvincesNeighbors.TryGetNextValue(out nbGlobal, ref it));
            }
        }

        visited.Dispose();
        queue.Dispose();
        return farthest;
    }

    // ── Largest connected component (BFS) ─────────────────────────────────────
    private NativeArray<int> GetLargestComponent(int n)
    {
        NativeArray<int> compId = new NativeArray<int>(n, Allocator.Temp);
        NativeArray<int> compSize = new NativeArray<int>(n, Allocator.Temp);
        NativeHashSet<int> countrySet = new NativeHashSet<int>(n, Allocator.Temp);
        NativeHashMap<int, int> g2l = new NativeHashMap<int, int>(n, Allocator.Temp);

        for (int i = 0; i < n; i++) compId[i] = -1;
        for (int i = 0; i < n; i++) { countrySet.Add(countryProvinces[i]); g2l[countryProvinces[i]] = i; }

        NativeArray<int> queue = new NativeArray<int>(n, Allocator.Temp);
        int numComps = 0;

        for (int start = 0; start < n; start++)
        {
            if (compId[start] != -1) continue;
            int cid = numComps++;
            int head = 0, tail = 0;
            compId[start] = cid;
            queue[tail++] = start;

            while (head < tail)
            {
                int localIdx = queue[head++];
                int globalIdx = countryProvinces[localIdx];

                if (all_ProvincesNeighbors.TryGetFirstValue(globalIdx, out int nbGlobal, out var it))
                {
                    do
                    {
                        if (!countrySet.Contains(nbGlobal)) continue;
                        if (!g2l.TryGetValue(nbGlobal, out int nbLocal)) continue;
                        if (compId[nbLocal] != -1) continue;
                        compId[nbLocal] = cid;
                        queue[tail++] = nbLocal;
                    }
                    while (all_ProvincesNeighbors.TryGetNextValue(out nbGlobal, ref it));
                }
            }

            int sz = 0;
            for (int i = 0; i < n; i++) if (compId[i] == cid) sz++;
            compSize[cid] = sz;
        }

        int bestComp = 0, bestSz = 0;
        for (int c = 0; c < numComps; c++)
            if (compSize[c] > bestSz) { bestSz = compSize[c]; bestComp = c; }

        NativeArray<int> res = new NativeArray<int>(bestSz, Allocator.Temp);
        int idx = 0;
        for (int i = 0; i < n; i++)
            if (compId[i] == bestComp) res[idx++] = countryProvinces[i];

        queue.Dispose(); compId.Dispose(); compSize.Dispose();
        countrySet.Dispose(); g2l.Dispose();
        return res;
    }

    private static float2 Xz(float3 v) => new float2(v.x, v.z);
}