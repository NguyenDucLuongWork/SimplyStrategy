using System.Collections.Generic;
using UnityEngine;

public partial class GameplayManager
{
    public const float MaxArmySize = 10000f;
    private const float MinArmySize = 150f;
    // Battles: share of the men that hit something each day, and morale lost each day at even odds.
    private const float DailyCasualties = 0.015f;
    private const float DailyMoraleLoss = 0.042f;
    // Extra damage for every army more than the enemy has in the battle.
    private const float BonusPerExtraArmy = 0.2f;
    private const float MaxArmyBonus = 0.6f;
    private const float SiegeDays = 6f;
    private const float CapitalSiegeDays = 20f;

    private int[] _siegeBy;
    private float[] _siegeDays;
    private readonly Dictionary<int, List<Army>> _armiesAt = new();
    private readonly Stack<List<Army>> _listPool = new();

    public List<Army> ArmiesAt(int province) => _armiesAt.TryGetValue(province, out var l) ? l : null;

    private Army AddArmy(int nation, int province, float men)
    {
        var a = new Army { id = _nextArmyId++, nation = nation, province = province, men = men, maxMen = men };
        armies.Add(a);
        IndexArmy(a);
        return a;
    }

    private void IndexArmy(Army a)
    {
        if (!_armiesAt.TryGetValue(a.province, out var list))
            _armiesAt[a.province] = list = _listPool.Count > 0 ? _listPool.Pop() : new List<Army>(4);
        list.Add(a);
    }

    private void ReindexArmies()
    {
        foreach (var l in _armiesAt.Values) { l.Clear(); _listPool.Push(l); }
        _armiesAt.Clear();
        foreach (Army a in armies) IndexArmy(a);
    }

    // ── Movement ───────────────────────────────────────────────────

    /// <summary>Armies may only stand in their own land or in land of a country they are at war with.</summary>
    public bool CanEnter(int nation, int province)
    {
        if (graph.kind[province] != ProvinceKind.Land) return false;
        int o = _owner[province], c = _controller[province];
        return o == nation || c == nation || AtWar(nation, o) || AtWar(nation, c);
    }

    public bool OrderMove(Army a, int target)
    {
        if (a.fighting || a.retreating || !IsLand(target)) return false;
        if (target == a.province) { a.path.Clear(); a.legProgress = 0f; NotifyChanged(); return true; }
        if (!CanEnter(a.nation, target)) return false;
        List<int> path = graph.FindNearest(a.province, p => CanEnter(a.nation, p), p => p == target);
        if (path == null) return false;
        SetPath(a, path);
        if (a.nation == playerIndex) NotifyChanged();
        return true;
    }

    private void SetPath(Army a, List<int> path)
    {
        // Keep the progress of the current step when the first stop stays the same.
        bool sameLeg = a.path.Count > 0 && path.Count > 0 && a.path[0] == path[0];
        a.path = path;
        a.legDays = path.Count > 0 ? graph.Days(a.province, path[0]) : 0f;
        if (!sameLeg) a.legProgress = 0f;
    }

    public float DaysToArrive(Army a)
    {
        if (a.path.Count == 0) return 0f;
        float days = a.legDays - a.legProgress;
        for (int i = 1; i < a.path.Count; i++) days += graph.Days(a.path[i - 1], a.path[i]);
        return days;
    }

    private void TickMilitary()
    {
        ReindexArmies();
        foreach (Army a in armies) { a.fighting = false; a.battleSide = 0; a.battleBonus = 0f; a.siege = 0f; }

        foreach (var kv in _armiesAt)
            if (kv.Value.Count > 1) TickBattle(kv.Key, kv.Value);

        foreach (Army a in armies)
        {
            if (a.men < MinArmySize || a.fighting) continue;
            if (a.path.Count > 0) Advance(a);
            else
            {
                TickSiege(a);
                a.morale = Mathf.Min(1f, a.morale + (_controller[a.province] == a.nation ? 0.03f : 0.012f));
            }
        }
        armies.RemoveAll(a => a.men < MinArmySize);
        ReindexArmies();
    }

    private void Advance(Army a)
    {
        int next = a.path[0];
        if (!CanEnter(a.nation, next)) { a.path.Clear(); a.legProgress = 0f; a.retreating = false; return; }
        a.legProgress += 1f;
        if (a.legProgress < a.legDays) return;
        a.province = next;
        a.path.RemoveAt(0);
        a.legProgress = 0f;
        if (a.path.Count > 0) a.legDays = graph.Days(a.province, a.path[0]);
        else a.retreating = false;
    }

    private void TickSiege(Army a)
    {
        int p = a.province;
        if (!AtWar(a.nation, _controller[p])) return;
        if (_siegeBy[p] != a.nation) { _siegeBy[p] = a.nation; _siegeDays[p] = 0f; }
        Nation owner = nations[_owner[p]];
        float needed = owner.capital == p ? CapitalSiegeDays : SiegeDays;
        _siegeDays[p] += Mathf.Clamp(a.men / 4000f, 0.35f, 2f);
        a.siege = Mathf.Clamp01(_siegeDays[p] / needed);
        if (_siegeDays[p] < needed) return;
        _siegeBy[p] = -1;
        _siegeDays[p] = 0f;
        int enemy = _controller[p];
        SetController(p, a.nation);
        // Undefended provinces next door give up as well, so large countries do not take forever.
        foreach (WorldGraph.Edge e in graph.Edges(p))
            if (!e.sea && _controller[e.to] == enemy && nations[_owner[e.to]].capital != e.to && !HasEnemies(a.nation, e.to))
                SetController(e.to, a.nation);
    }

    // ── Battles ────────────────────────────────────────────────────

    private readonly List<Army> _sideA = new();
    private readonly List<Army> _sideB = new();

    private void TickBattle(int province, List<Army> here)
    {
        // The first two hostile nations in the province start the battle.
        int na = -1, nb = -1;
        for (int i = 0; i < here.Count && na < 0; i++)
            for (int j = i + 1; j < here.Count; j++)
                if (!here[i].retreating && !here[j].retreating && AtWar(here[i].nation, here[j].nation))
                { na = here[i].nation; nb = here[j].nation; break; }
        if (na < 0) return;

        // Every other army joins the side whose enemy it is fighting too. Whoever is at war with both waits.
        _sideA.Clear(); _sideB.Clear();
        foreach (Army a in here) if (!a.retreating && a.nation == na) _sideA.Add(a);
        foreach (Army a in here) if (!a.retreating && a.nation == nb) _sideB.Add(a);
        foreach (Army a in here)
        {
            if (a.retreating || a.nation == na || a.nation == nb) continue;
            if (IsHostileTo(a, _sideB) && !IsHostileTo(a, _sideA)) _sideA.Add(a);
            else if (IsHostileTo(a, _sideA) && !IsHostileTo(a, _sideB)) _sideB.Add(a);
        }

        float menA = Men(_sideA), menB = Men(_sideB);
        float biggest = 0f;
        foreach (Army a in _sideA) biggest = Mathf.Max(biggest, a.men);
        foreach (Army a in _sideB) biggest = Mathf.Max(biggest, a.men);
        int extra = CountForBonus(_sideA, biggest) - CountForBonus(_sideB, biggest);
        float bonusA = Mathf.Clamp(extra * BonusPerExtraArmy, 0f, MaxArmyBonus);
        float bonusB = Mathf.Clamp(-extra * BonusPerExtraArmy, 0f, MaxArmyBonus);
        LineUp(_sideA, -1, bonusA);
        LineUp(_sideB, 1, bonusB);

        float powerA = menA * (1f + bonusA) * (Defends(_sideA, province) ? 1.15f : 1f);
        float powerB = menB * (1f + bonusB) * (Defends(_sideB, province) ? 1.15f : 1f);
        bool aBroken = Hit(_sideA, menA, powerB * DailyCasualties * Random.Range(0.6f, 1.4f), menB * (1f + bonusB) / Mathf.Max(1f, menA));
        bool bBroken = Hit(_sideB, menB, powerA * DailyCasualties * Random.Range(0.6f, 1.4f), menA * (1f + bonusA) / Mathf.Max(1f, menB));
        if (!aBroken && !bBroken) return;

        bool aLost = aBroken && (!bBroken || menA <= menB);
        List<Army> losers = aLost ? _sideA : _sideB, winners = aLost ? _sideB : _sideA;
        ScoreBattle(winners, losers, Mathf.Min(menA, menB));
        foreach (Army a in losers) Retreat(a);
        foreach (Army a in winners) { a.fighting = false; a.morale = Mathf.Min(1f, a.morale + 0.2f); }

        if (winners.Exists(a => a.nation == playerIndex)) Say($"Victory against {NameOf(losers[0].nation)}.");
        if (losers.Exists(a => a.nation == playerIndex)) Say($"Defeat against {NameOf(winners[0].nation)}. The army retreats.");
    }

    private bool IsHostileTo(Army a, List<Army> side)
    {
        foreach (Army b in side) if (AtWar(a.nation, b.nation)) return true;
        return false;
    }

    private bool Defends(List<Army> side, int province)
    {
        foreach (Army a in side) if (a.nation == _owner[province]) return true;
        return false;
    }

    private static float Men(List<Army> side)
    {
        float sum = 0f;
        foreach (Army a in side) sum += a.men;
        return sum;
    }

    /// <summary>Tiny armies do not count, or splitting one army into crumbs would be the best attack.</summary>
    private static int CountForBonus(List<Army> side, float biggest)
    {
        int count = 0;
        foreach (Army a in side) if (a.men >= biggest / 3f) count++;
        return Mathf.Max(1, count);
    }

    private static void LineUp(List<Army> side, int sign, float bonus)
    {
        for (int i = 0; i < side.Count; i++)
        {
            Army a = side[i];
            a.fighting = true;
            a.battleSide = sign;
            a.battleSlot = i - (side.Count - 1) * 0.5f;
            a.battleBonus = bonus;
            a.legProgress = 0f;
        }
    }

    private readonly HashSet<War> _scored = new();

    /// <summary>The battle counts once in every war that was fought out in it.</summary>
    private void ScoreBattle(List<Army> winners, List<Army> losers, float size)
    {
        _scored.Clear();
        foreach (Army w in winners)
            foreach (Army l in losers)
            {
                War war = FindWar(w.nation, l.nation);
                if (war == null || !_scored.Add(war)) continue;
                float swing = Mathf.Clamp(size / Mathf.Max(1f, nations[l.nation].soldiers) * 12f, 0.5f, 8f);
                war.battleScore = Mathf.Clamp(war.battleScore + (war.attacker == w.nation ? swing : -swing), -25f, 25f);
            }
    }

    private static bool Hit(List<Army> side, float total, float losses, float odds)
    {
        bool broken = true;
        float moraleHit = Mathf.Clamp(DailyMoraleLoss * odds, 0.014f, 0.17f) * Random.Range(0.7f, 1.3f);
        foreach (Army a in side)
        {
            a.men -= losses * a.men / Mathf.Max(1f, total);
            a.morale -= moraleHit;
            if (a.morale > 0f && a.men >= MinArmySize) broken = false;
        }
        return broken;
    }

    private void Retreat(Army a)
    {
        a.fighting = false;
        a.morale = 0.2f;
        List<int> path = graph.FindNearest(a.province, p => CanEnter(a.nation, p),
            p => _controller[p] == a.nation && !HasEnemies(a.nation, p), 400);
        if (path == null) { a.men = 0f; return; } // surrounded
        a.retreating = true;
        a.path.Clear();
        SetPath(a, path);
    }

    private bool HasEnemies(int nation, int province)
    {
        var here = ArmiesAt(province);
        if (here == null) return false;
        foreach (Army a in here) if (AtWar(nation, a.nation)) return true;
        return false;
    }

    // ── Player actions on armies ───────────────────────────────────

    public Army Split(Army a)
    {
        if (a.fighting || a.retreating || a.maxMen < RegimentSize * 2) return null;
        float half = Mathf.Floor(a.maxMen / RegimentSize / 2f) * RegimentSize;
        float share = half / a.maxMen;
        Army b = AddArmy(a.nation, a.province, a.men * share);
        b.maxMen = half; b.morale = a.morale;
        a.men -= b.men; a.maxMen -= half;
        NotifyChanged();
        return b;
    }

    public bool CanMerge(Army a)
    {
        var here = ArmiesAt(a.province);
        if (here == null || a.fighting || a.IsMoving || a.maxMen + RegimentSize > MaxArmySize) return false;
        foreach (Army b in here) if (b != a && b.nation == a.nation && !b.IsMoving && !b.fighting) return true;
        return false;
    }

    /// <summary>
    /// Fills an army up from the others waiting in the same province, never above the maximum size.
    /// With wholeOnly, armies that do not fit completely are left alone.
    /// </summary>
    public void Merge(Army a, bool wholeOnly = false)
    {
        var here = ArmiesAt(a.province);
        if (here == null || a.fighting || a.IsMoving) return;
        for (int i = here.Count - 1; i >= 0; i--)
        {
            Army b = here[i];
            if (b == a || b.nation != a.nation || b.IsMoving || b.fighting) continue;
            float room = Mathf.Floor((MaxArmySize - a.maxMen) / RegimentSize) * RegimentSize;
            if (room <= 0f) break;
            bool whole = b.maxMen <= room;
            if (!whole && wholeOnly) continue;
            float moved = whole ? b.maxMen : room, men = whole ? b.men : b.men * room / b.maxMen;
            a.morale = (a.morale * a.men + b.morale * men) / Mathf.Max(1f, a.men + men);
            a.men += men; a.maxMen += moved;
            b.men -= men; b.maxMen -= moved;
            if (!whole) continue;
            armies.Remove(b);
            here.RemoveAt(i);
        }
        if (a.nation == playerIndex) NotifyChanged();
    }

    /// <summary>Saves from before the size limit can hold bigger armies. They are divided up.</summary>
    private void SplitOversizedArmies()
    {
        for (int i = armies.Count - 1; i >= 0; i--)
        {
            Army a = armies[i];
            while (a.maxMen > MaxArmySize)
            {
                float share = MaxArmySize / a.maxMen;
                Army b = AddArmy(a.nation, a.province, a.men * share);
                b.maxMen = MaxArmySize; b.morale = a.morale; b.autoAdvance = a.autoAdvance;
                a.men -= b.men; a.maxMen -= MaxArmySize;
            }
        }
    }

    public void Disband(Army a)
    {
        if (a.fighting) return;
        nations[a.nation].manpower += a.men * 0.5f;
        armies.Remove(a);
        ReindexArmies();
        RecountNations();
        NotifyChanged();
    }
}
