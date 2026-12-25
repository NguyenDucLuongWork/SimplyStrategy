using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Which provinces armies can walk between. Uses the province neighbours from the map data and adds
/// sea crossings, because otherwise every island would be unreachable.
/// </summary>
public class WorldGraph
{
    public struct Edge { public int to; public float days; public bool sea; }

    public const float MapWidth = 360f;
    private const float LandSpeed = 0.28f; // map units per day
    private const float SeaSpeed = 0.9f;
    private const float StraitDistance = 7f;

    public ProvinceKind[] kind;
    public Vector3[] center;
    private Edge[][] _edges;

    public Edge[] Edges(int province) => _edges[province];

    public static float WrapDelta(float dx)
    {
        if (dx > MapWidth * 0.5f) return dx - MapWidth;
        if (dx < -MapWidth * 0.5f) return dx + MapWidth;
        return dx;
    }

    public static float Distance(Vector3 a, Vector3 b)
    {
        float dx = WrapDelta(b.x - a.x), dz = b.z - a.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public void Build(ProvinceDataCollection data, List<ProvinceMapData> map)
    {
        int n = data.centers.Length;
        kind = new ProvinceKind[n];
        center = new Vector3[n];
        var lists = new List<Edge>[n];

        for (int i = 0; i < n; i++)
        {
            float3 c = data.centers[i];
            center[i] = new Vector3(c.x, c.y, c.z);
            lists[i] = new List<Edge>(8);
            // Provinces that never got a pixel on the map have their centre at (0,0).
            bool placed = map[i].center.x > 0.5f || map[i].center.y > 0.5f;
            kind[i] = data.countryStringID[i].Length == 0 ? ProvinceKind.Ocean
                    : placed ? ProvinceKind.Land : ProvinceKind.Invalid;
        }

        var seen = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            if (kind[i] != ProvinceKind.Land) continue;
            seen.Clear();
            foreach (int j in data.neighbors.GetValuesForKey(i))
                if (j != i && kind[j] == ProvinceKind.Land && seen.Add(j))
                    lists[i].Add(MakeEdge(i, j, false));
        }

        AddSeaCrossings(lists);

        _edges = new Edge[n][];
        for (int i = 0; i < n; i++) _edges[i] = lists[i].ToArray();
    }

    private Edge MakeEdge(int a, int b, bool sea)
    {
        float d = Distance(center[a], center[b]);
        return new Edge { to = b, sea = sea, days = Mathf.Max(1f, d / (sea ? SeaSpeed : LandSpeed) + (sea ? 3f : 0f)) };
    }

    private void AddSeaCrossings(List<Edge>[] lists)
    {
        int n = lists.Length;

        // 1. Label every landmass.
        var mass = new int[n];
        Array.Fill(mass, -1);
        var members = new List<List<int>>();
        var stack = new Stack<int>();
        for (int i = 0; i < n; i++)
        {
            if (kind[i] != ProvinceKind.Land || mass[i] >= 0) continue;
            var list = new List<int>();
            mass[i] = members.Count;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int x = stack.Pop();
                list.Add(x);
                foreach (Edge e in lists[x])
                    if (mass[e.to] < 0) { mass[e.to] = mass[i]; stack.Push(e.to); }
            }
            members.Add(list);
        }
        int count = members.Count;
        if (count < 2) return;

        int biggest = 0;
        for (int m = 1; m < count; m++) if (members[m].Count > members[biggest].Count) biggest = m;

        // 2. Shortest crossing from every smaller landmass to every other one.
        var links = new List<(float d, int a, int b)>();
        var best = new Dictionary<int, (float d, int a, int b)>();
        var land = new List<int>();
        for (int i = 0; i < n; i++) if (kind[i] == ProvinceKind.Land) land.Add(i);

        for (int m = 0; m < count; m++)
        {
            if (m == biggest) continue;
            best.Clear();
            foreach (int a in members[m])
            {
                Vector3 ca = center[a];
                foreach (int b in land)
                {
                    int mb = mass[b];
                    if (mb == m) continue;
                    float dx = Mathf.Abs(ca.x - center[b].x);
                    if (dx > MapWidth * 0.5f) dx = MapWidth - dx;
                    float dz = ca.z - center[b].z;
                    float d = dx * dx + dz * dz;
                    if (!best.TryGetValue(mb, out var cur) || d < cur.d) best[mb] = (d, a, b);
                }
            }
            foreach (var kv in best) links.Add(kv.Value);
        }
        links.Sort((x, y) => x.d.CompareTo(y.d));

        // 3. Keep all straits, plus whatever is needed to connect the whole world.
        var root = new int[count];
        for (int i = 0; i < count; i++) root[i] = i;
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }

        var used = new HashSet<long>();
        foreach (var (d, a, b) in links)
        {
            int ra = Find(mass[a]), rb = Find(mass[b]);
            bool strait = d < StraitDistance * StraitDistance;
            if (!strait && ra == rb) continue;
            if (!used.Add(Math.Min(a, b) * 100000L + Math.Max(a, b))) continue;
            root[ra] = rb;
            lists[a].Add(MakeEdge(a, b, true));
            lists[b].Add(MakeEdge(b, a, true));
        }
    }

    // ── Shortest paths ─────────────────────────────────────────────

    private float[] _dist;
    private int[] _prev;
    private int[] _stamp;
    private int _run;
    private readonly List<(float key, int node)> _heap = new();

    private void Push(float key, int node)
    {
        _heap.Add((key, node));
        int i = _heap.Count - 1;
        while (i > 0)
        {
            int p = (i - 1) / 2;
            if (_heap[p].key <= _heap[i].key) break;
            (_heap[p], _heap[i]) = (_heap[i], _heap[p]);
            i = p;
        }
    }

    private (float key, int node) Pop()
    {
        var top = _heap[0];
        int last = _heap.Count - 1;
        _heap[0] = _heap[last];
        _heap.RemoveAt(last);
        int i = 0;
        while (true)
        {
            int l = i * 2 + 1, r = l + 1, s = i;
            if (l < last && _heap[l].key < _heap[s].key) s = l;
            if (r < last && _heap[r].key < _heap[s].key) s = r;
            if (s == i) break;
            (_heap[s], _heap[i]) = (_heap[i], _heap[s]);
            i = s;
        }
        return top;
    }

    /// <summary>
    /// Walks outwards from start in travel-time order. Returns the path to the first province
    /// that isGoal accepts, or null.
    /// </summary>
    public List<int> FindNearest(int start, Func<int, bool> canEnter, Func<int, bool> isGoal, int maxVisited = 20000)
    {
        int n = kind.Length;
        _dist ??= new float[n]; _prev ??= new int[n]; _stamp ??= new int[n];
        _run++;
        _heap.Clear();
        _dist[start] = 0f; _prev[start] = -1; _stamp[start] = _run;
        Push(0f, start);
        int visited = 0;
        while (_heap.Count > 0)
        {
            var (key, x) = Pop();
            if (key > _dist[x]) continue;
            if (x != start && isGoal(x))
            {
                var path = new List<int>();
                for (int p = x; p != start; p = _prev[p]) path.Add(p);
                path.Reverse();
                return path;
            }
            if (++visited > maxVisited) return null;
            foreach (Edge e in _edges[x])
            {
                if (!canEnter(e.to)) continue;
                float d = key + e.days;
                if (_stamp[e.to] == _run && _dist[e.to] <= d) continue;
                _stamp[e.to] = _run; _dist[e.to] = d; _prev[e.to] = x;
                Push(d, e.to);
            }
        }
        return null;
    }

    public float Days(int from, int to)
    {
        foreach (Edge e in _edges[from]) if (e.to == to) return e.days;
        return 1f;
    }
}
