using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public partial class GameplayManager
{
    public const int RegimentSize = 1000;
    public const float RegimentCost = 10f;
    public const float RegimentUpkeep = 0.25f;
    public const int RecruitDays = 20;

    private const float GoldPerDevelopment = 0.12f;
    private const float ManpowerPerThousandPeople = 3.6f;
    private const float MaxDevelopment = 20f;

    /// <summary>Rebuilds everything about a nation that follows from its provinces and armies.</summary>
    private void RecountNations()
    {
        foreach (Nation n in nations)
        {
            n.provinceCount = 0; n.development = 0f; n.income = 0f; n.maxManpower = 0f;
            n.regiments = 0; n.soldiers = 0f;
            n.provinces.Clear(); n.neighbors.Clear();
        }
        worldDevelopment = 0f;

        for (int p = 0; p < _owner.Length; p++)
        {
            if (graph.kind[p] != ProvinceKind.Land) continue;
            Nation n = nations[_owner[p]];
            float dev = _development[p];
            n.provinceCount++;
            n.provinces.Add(p);
            n.development += dev;
            worldDevelopment += dev;
            if (_controller[p] == n.index) // occupied land pays nobody
            {
                n.income += dev * GoldPerDevelopment;
                n.maxManpower += _population[p] * ManpowerPerThousandPeople;
            }
            foreach (var e in graph.Edges(p))
                if (_owner[e.to] != n.index) n.neighbors.Add(_owner[e.to]);
        }

        foreach (Army a in armies)
        {
            nations[a.nation].regiments += Mathf.CeilToInt(a.maxMen / RegimentSize);
            nations[a.nation].soldiers += a.men;
        }
        foreach (RecruitOrder r in recruits) nations[r.nation].regiments++;

        foreach (Nation n in nations)
        {
            // Very large countries are harder to run, which keeps small ones in the game.
            float efficiency = 1f / (1f + n.provinceCount / 700f);
            n.income *= efficiency;
            n.maxManpower *= efficiency;
            n.forceLimit = 3 + Mathf.FloorToInt(n.development * 0.12f * efficiency);
            float over = Mathf.Max(0, n.regiments - n.forceLimit) * RegimentUpkeep;
            n.upkeep = n.regiments * RegimentUpkeep + over;
        }
    }

    private void TickEconomy()
    {
        foreach (Nation n in nations)
        {
            if (!n.IsAlive) continue;
            n.gold += n.income - n.upkeep;
            n.manpower = Mathf.Min(n.maxManpower, n.manpower + n.maxManpower / 60f);
            if (n.gold < 0f)
            {
                n.gold = 0f; // unpaid soldiers lose heart
                foreach (Army a in armies) if (a.nation == n.index) a.morale = Mathf.Min(a.morale, 0.4f);
                if (n.index == playerIndex) Say("The treasury is empty. Army morale is falling.");
            }
        }

        // Reinforce armies that stand in their own land.
        foreach (Army a in armies)
        {
            Nation n = nations[a.nation];
            if (a.fighting || a.men >= a.maxMen || _controller[a.province] != a.nation) continue;
            float add = Mathf.Min(a.maxMen * 0.15f, a.maxMen - a.men, n.manpower);
            a.men += add;
            n.manpower -= add;
        }
    }

    // ── Actions used by the player and the AI ──────────────────────

    public string WhyNotRecruit(Nation n, int province)
    {
        if (_owner[province] != n.index) return "Not your province";
        if (_controller[province] != n.index) return "Occupied";
        if (n.gold < RegimentCost) return $"Needs {RegimentCost:0} gold";
        if (n.manpower < RegimentSize) return "Not enough manpower";
        return null;
    }

    public bool Recruit(Nation n, int province)
    {
        if (WhyNotRecruit(n, province) != null) return false;
        n.gold -= RegimentCost;
        n.manpower -= RegimentSize;
        n.regiments++;
        recruits.Add(new RecruitOrder { nation = n.index, province = province, daysLeft = RecruitDays });
        if (n.index == playerIndex) NotifyChanged();
        return true;
    }

    public float DevelopCost(int province) => Mathf.Round(8f + _development[province] * 5f);

    public string WhyNotDevelop(Nation n, int province)
    {
        if (_owner[province] != n.index) return "Not your province";
        if (_controller[province] != n.index) return "Occupied";
        if (_development[province] >= MaxDevelopment) return "Fully developed";
        if (n.gold < DevelopCost(province)) return $"Needs {DevelopCost(province):0} gold";
        return null;
    }

    public bool Develop(Nation n, int province)
    {
        if (WhyNotDevelop(n, province) != null) return false;
        n.gold -= DevelopCost(province);
        _development[province] += 1f;
        n.development += 1f;
        n.income += GoldPerDevelopment;
        if (n.index == playerIndex) NotifyChanged();
        return true;
    }

    public int RecruitsIn(int province)
    {
        int count = 0;
        foreach (RecruitOrder r in recruits) if (r.province == province) count++;
        return count;
    }

    private void TickRecruits()
    {
        for (int i = recruits.Count - 1; i >= 0; i--)
        {
            RecruitOrder r = recruits[i];
            if (_controller[r.province] != r.nation) { recruits.RemoveAt(i); continue; }
            if (--r.daysLeft > 0) continue;
            recruits.RemoveAt(i);

            Army host = null;
            foreach (Army a in armies)
                if (a.nation == r.nation && a.province == r.province && !a.IsMoving && !a.fighting && a.maxMen + RegimentSize <= MaxArmySize) { host = a; break; }
            if (host != null) { host.men += RegimentSize; host.maxMen += RegimentSize; }
            else AddArmy(r.nation, r.province, RegimentSize);
        }
    }

    // ── Changing owners ────────────────────────────────────────────

    /// <summary>Gives provinces to a new owner and refreshes borders and labels.</summary>
    private void TransferProvinces(List<int> provinces, System.Func<int, int> newOwnerOf)
    {
        if (provinces.Count == 0) return;
        CountryDataManager cdm = CountryDataManager.Instance;
        CountryDataCollection countries = cdm.countryDataCollection;
        var indices = new NativeList<int>(provinces.Count, Allocator.TempJob);
        var owners = new NativeList<int>(provinces.Count, Allocator.TempJob);
        foreach (int p in provinces)
        {
            int o = newOwnerOf(p);
            indices.Add(p);
            owners.Add(o);
            if (countries.occupiedIndices[o] == 0) // only happens when an old save brings a country back
            {
                countries.occupiedIndices[o] = 1;
                countries.indices.Add(o);
            }
        }
        ProvinceDataManager.Instance.UpdateCountryOfProvinces(indices, owners);
        indices.Dispose();
        owners.Dispose();

        RecountNations();
        foreach (Nation n in nations)
            if (n.IsAlive && (n.capital < 0 || _owner[n.capital] != n.index)) n.capital = PickCapital(n);
        _mapDirty = true;
    }

    private void SetController(int province, int nation)
    {
        if (_controller[province] == nation) return;
        _controller[province] = nation;
        _mapDirty = true;
    }
}
