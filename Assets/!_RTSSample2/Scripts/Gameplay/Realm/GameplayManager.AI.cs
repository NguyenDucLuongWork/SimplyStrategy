using System.Collections.Generic;
using UnityEngine;

public partial class GameplayManager
{
    [Header("AI")]
    [Tooltip("Chance per month that a country at peace looks for a victim.")]
    [Range(0f, 0.1f)] public float aggression = 0.008f;
    [Tooltip("Nobody attacks the player before this many days have passed.")]
    public int playerProtectionDays = 365;

    // Men already on their way to a province, by nation and province.
    private readonly Dictionary<int, float> _claimed = new();
    private readonly List<Army> _group = new();
    private float _groupMen;
    private readonly List<int> _candidates = new();

    private void TickAiMonth()
    {
        foreach (Nation n in nations)
        {
            if (!n.IsAlive || n.index == playerIndex) continue;
            bool war = IsAtWar(n.index);

            int wanted = war ? n.forceLimit : Mathf.CeilToInt(n.forceLimit * 0.75f);
            for (int i = 0; i < 1 + n.provinceCount / 40 && n.regiments < wanted; i++)
                if (!Recruit(n, SafeProvince(n))) break;

            // Rich countries build in several places at once instead of hoarding gold.
            float reserve = 40f + n.upkeep * 6f;
            for (int i = 0; i < 12 && !war && n.gold > reserve; i++) Develop(n, n.provinces[Random.Range(0, n.provinces.Count)]);
            if (!war && Random.value < aggression) LookForVictim(n);
        }
    }

    private int SafeProvince(Nation n)
    {
        if (_controller[n.capital] == n.index && !HasEnemies(n.index, n.capital)) return n.capital;
        for (int i = 0; i < 12; i++)
        {
            int p = n.provinces[Random.Range(0, n.provinces.Count)];
            if (_controller[p] == n.index) return p;
        }
        return n.capital;
    }

    private void LookForVictim(Nation n)
    {
        if (n.soldiers < n.forceLimit * RegimentSize * 0.4f) return;
        _candidates.Clear();
        foreach (int o in n.neighbors)
        {
            if (o == playerIndex && today < playerProtectionDays) continue;
            if (WhyNotDeclareWar(n.index, o) != null) continue;
            if (n.Strength > nations[o].Strength * 1.35f) _candidates.Add(o);
        }
        if (_candidates.Count > 0) DeclareWar(n.index, _candidates[Random.Range(0, _candidates.Count)]);
    }

    /// <summary>Every nation at war thinks about its armies once every three days.</summary>
    private void TickAiArmies()
    {
        if (wars.Count == 0) return;
        _claimed.Clear();
        foreach (Army a in armies)
            if (a.path.Count > 0) Claim(a, 1f);

        for (int i = armies.Count - 1; i >= 0; i--)
        {
            if (i >= armies.Count) continue;
            Army a = armies[i];
            if ((a.id + today) % 3 != 0) continue;
            if (a.nation == playerIndex) { AutoAdvance(a); continue; }
            if (a.fighting || a.retreating || !IsAtWar(a.nation)) continue;
            if (a.path.Count > 0 && a.path.Count < 4) continue;                        // about to arrive
            if (a.path.Count == 0 && AtWar(a.nation, _controller[a.province])) continue; // sieging
            Merge(a, true);
            if (IsWorn(a))
            {
                // Rest and reinforce at home before going back.
                Gather(a, false);
                if (a.path.Count == 0 && _controller[a.province] != a.nation)
                    TrySend(a, p => _controller[p] == a.nation && _owner[p] == a.nation, 300);
                continue;
            }
            Gather(a, true);
            if (TrySend(a, p => IsTarget(a, p), 700) || a.path.Count > 0) continue;
            // Too weak alone: join the others, and attack together next time.
            TrySend(a, p => IsMeetingPoint(a, p), 300);
        }
    }

    /// <summary>
    /// A waiting player army keeps occupying the enemy land it stands on, and drives enemies out of
    /// your own land. It never starts an attack on another country by itself.
    /// </summary>
    private void AutoAdvance(Army a)
    {
        if (!a.autoAdvance || a.fighting || a.path.Count > 0 || a.morale < 0.5f) return;
        if (!IsAtWar(a.nation) || AtWar(a.nation, _controller[a.province])) return;
        Gather(a, false);
        if (AtWar(a.nation, _owner[a.province])) TrySend(a, p => IsTarget(a, p), 700);
        else TrySend(a, p => _owner[p] == a.nation && IsTarget(a, p), 400);
    }

    private static bool IsWorn(Army a) => a.morale < 0.45f || a.men < a.maxMen * 0.35f;

    private static int ClaimKey(int nation, int province) => nation * 16384 + province;

    private float Claimed(int nation, int province) => _claimed.TryGetValue(ClaimKey(nation, province), out float men) ? men : 0f;

    private void Claim(Army a, float sign)
    {
        int target = a.path[a.path.Count - 1];
        _claimed[ClaimKey(a.nation, target)] = Mathf.Max(0f, Claimed(a.nation, target) + a.men * sign);
    }

    /// <summary>Collects the armies that would attack together: this one, and its neighbours in the province.</summary>
    private void Gather(Army a, bool withOthers)
    {
        _group.Clear();
        _group.Add(a);
        _groupMen = a.men;
        var here = withOthers && a.path.Count == 0 ? ArmiesAt(a.province) : null;
        if (here == null) return;
        foreach (Army b in here)
        {
            if (b == a || b.nation != a.nation || b.path.Count > 0 || b.fighting || b.retreating || IsWorn(b)) continue;
            _group.Add(b);
            _groupMen += b.men;
        }
    }

    private float EnemiesAt(int nation, int p)
    {
        var here = ArmiesAt(p);
        if (here == null) return 0f;
        float enemies = 0f;
        foreach (Army b in here) if (AtWar(nation, b.nation)) enemies += b.men;
        return enemies;
    }

    private bool IsTarget(Army a, int p)
    {
        float enemies = EnemiesAt(a.nation, p), coming = Claimed(a.nation, p);
        if (enemies > 0f) return coming < enemies * 1.5f && _groupMen + coming > enemies * 0.9f;
        return coming <= 0f && AtWar(a.nation, _controller[p]);
    }

    /// <summary>Armies gather around the one with the lowest id, so that two never swap places.</summary>
    private bool IsMeetingPoint(Army a, int p)
    {
        var here = p == a.province ? null : ArmiesAt(p);
        if (here == null) return false;
        foreach (Army b in here)
            if (b.nation == a.nation && b.id < a.id && b.path.Count == 0 && !b.fighting && !b.retreating) return true;
        return false;
    }

    /// <summary>Sends the army to the nearest goal. Against defended places the whole group goes.</summary>
    private bool TrySend(Army a, System.Func<int, bool> goal, int budget)
    {
        // Its own march must not count as somebody else's.
        if (a.path.Count > 0) Claim(a, -1f);
        List<int> path = graph.FindNearest(a.province, p => CanEnter(a.nation, p) && !TooStrong(a, p), goal, budget);
        if (path == null || path.Count == 0)
        {
            if (a.path.Count > 0) Claim(a, 1f);
            return false;
        }
        bool defended = EnemiesAt(a.nation, path[path.Count - 1]) > 0f;
        foreach (Army b in _group)
        {
            if (b != a && !defended) continue;
            SetPath(b, b == a ? path : new List<int>(path));
            Claim(b, 1f);
        }
        return true;
    }

    private bool TooStrong(Army a, int p) => EnemiesAt(a.nation, p) > (_groupMen + Claimed(a.nation, p)) * 1.15f;
}
