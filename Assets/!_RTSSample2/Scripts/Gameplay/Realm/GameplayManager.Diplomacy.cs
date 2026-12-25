using System.Collections.Generic;
using UnityEngine;

public partial class GameplayManager
{
    private const int TruceDays = 5 * 365;
    public const float DemandScore = 20f;

    private readonly HashSet<int> _warPairs = new();
    private static int Pair(int a, int b) => a < b ? a * 1024 + b : b * 1024 + a;

    public bool AtWar(int a, int b) => a != b && _warPairs.Contains(Pair(a, b));

    public War FindWar(int a, int b)
    {
        foreach (War w in wars) if (w.Involves(a) && w.Involves(b)) return w;
        return null;
    }

    public bool IsAtWar(int nation)
    {
        foreach (War w in wars) if (w.Involves(nation)) return true;
        return false;
    }

    private Truce FindTruce(int a, int b)
    {
        foreach (Truce t in truces) if ((t.a == a && t.b == b) || (t.a == b && t.b == a)) return t;
        return null;
    }

    public string WhyNotDeclareWar(int from, int to)
    {
        if (!nations[to].IsAlive) return "Gone";
        if (AtWar(from, to)) return "Already at war";
        if (!nations[from].neighbors.Contains(to)) return "No shared border";
        Truce t = FindTruce(from, to);
        if (t != null && t.untilDay > today) return $"Truce for {Mathf.CeilToInt((t.untilDay - today) / 30f)} months";
        return null;
    }

    public bool DeclareWar(int from, int to)
    {
        if (WhyNotDeclareWar(from, to) != null) return false;
        wars.Add(new War { attacker = from, defender = to, nextOfferDay = 180 });
        _warPairs.Add(Pair(from, to));
        if (from == playerIndex) Say($"You declared war on {NameOf(to)}.");
        else if (to == playerIndex)
        {
            Say($"{NameOf(from)} declared war on you!");
            TimeSimulationManager.Instance.PauseTime();
        }
        else if (isObserver || nations[from].provinceCount > 60 || player.neighbors.Contains(from) || player.neighbors.Contains(to))
            SayNews(from, to, $"{NameOf(from)} declared war on {NameOf(to)}.");
        NotifyChanged();
        return true;
    }

    private void TickWars()
    {
        if (wars.Count == 0) return;
        foreach (War w in wars) { w.days++; w.occupiedByAttacker = 0f; w.occupiedByDefender = 0f; }

        for (int p = 0; p < _owner.Length; p++)
        {
            int o = _owner[p], c = _controller[p];
            if (o == c || graph.kind[p] != ProvinceKind.Land) continue;
            War w = FindWar(o, c);
            if (w == null) { SetController(p, o); continue; }
            float share = _development[p] / Mathf.Max(1f, nations[o].development);
            if (w.attacker == c) w.occupiedByAttacker += share; else w.occupiedByDefender += share;
        }

        for (int i = wars.Count - 1; i >= 0; i--)
        {
            if (i >= wars.Count) continue;
            War w = wars[i];
            // A country with no land left under its control is annexed on the spot.
            if (w.occupiedByAttacker > 0.999f) { MakePeace(w, w.attacker); continue; }
            if (w.occupiedByDefender > 0.999f) { MakePeace(w, w.defender); continue; }
            if (w.Involves(playerIndex)) ConsiderOffer(w);
            else ConsiderAiPeace(w);
        }
    }

    // ── Peace ──────────────────────────────────────────────────────

    public int OccupiedCount(int occupier, int owner)
    {
        int count = 0;
        foreach (int p in nations[owner].provinces) if (_controller[p] == occupier) count++;
        return count;
    }

    /// <summary>Null when the AI enemy would hand over everything the player occupies.</summary>
    public string WhyNotDemand(War w)
    {
        if (OccupiedCount(playerIndex, w.Enemy(playerIndex)) == 0) return "Occupy land first";
        float score = w.ScoreFor(playerIndex);
        return score >= DemandScore ? null : $"Needs a war score of {DemandScore:0}";
    }

    public string WhyNotWhitePeace(War w)
    {
        if (w.ScoreFor(playerIndex) >= 5f) return null;
        if (w.days < 180) return "They want to keep fighting";
        return w.ScoreFor(playerIndex) >= -12f ? null : "They are winning";
    }

    /// <summary>Ends the war. The winner keeps what it occupies; -1 means nobody gains land.</summary>
    public void MakePeace(War w, int winner)
    {
        int loser = winner < 0 ? -1 : w.Enemy(winner);
        wars.Remove(w);
        _warPairs.Remove(Pair(w.attacker, w.defender));

        var taken = new List<int>();
        for (int p = 0; p < _owner.Length; p++)
        {
            int o = _owner[p], c = _controller[p];
            if (o == c || !w.Involves(o) || !w.Involves(c)) continue;
            if (o == loser && c == winner) taken.Add(p);
            else SetController(p, o);
        }
        if (winner >= 0)
        {
            TransferProvinces(taken, _ => winner);
            if (!nations[loser].IsAlive) Eliminate(loser, winner);
        }
        else RecountNations();

        Truce t = FindTruce(w.attacker, w.defender);
        if (t == null) truces.Add(t = new Truce { a = w.attacker, b = w.defender });
        t.untilDay = today + TruceDays;

        SendArmiesHome();

        bool mine = w.Involves(playerIndex);
        if (winner < 0) { if (mine) Say($"White peace with {NameOf(w.Enemy(playerIndex))}."); }
        else if (!nations[loser].IsAlive) SayNews(winner, loser, $"{NameOf(winner)} annexed {NameOf(loser)}.");
        else if (taken.Count > 0) SayNews(winner, loser, $"{NameOf(winner)} took {taken.Count} provinces from {NameOf(loser)}.");
        NotifyChanged();
    }

    private void Eliminate(int nation, int winner)
    {
        armies.RemoveAll(a => a.nation == nation);
        recruits.RemoveAll(r => r.nation == nation);
        for (int i = wars.Count - 1; i >= 0; i--)
        {
            if (!wars[i].Involves(nation)) continue;
            _warPairs.Remove(Pair(wars[i].attacker, wars[i].defender));
            wars.RemoveAt(i);
        }
        nations[winner].gold += nations[nation].gold;
        nations[nation].gold = 0f;
        ReindexArmies();
    }

    /// <summary>Armies left standing in land they may no longer enter go back to their own country.</summary>
    private void SendArmiesHome()
    {
        foreach (Army a in armies)
        {
            if (a.path.Count > 0 && !CanEnter(a.nation, a.path[a.path.Count - 1])) { a.path.Clear(); a.legProgress = 0f; a.retreating = false; }
            if (CanEnter(a.nation, a.province) || nations[a.nation].provinces.Count == 0) continue;
            Vector3 from = graph.center[a.province];
            float best = float.MaxValue;
            foreach (int p in nations[a.nation].provinces)
            {
                float d = WorldGraph.Distance(from, graph.center[p]);
                if (d < best) { best = d; a.province = p; }
            }
            a.path.Clear(); a.legProgress = 0f; a.retreating = false; a.fighting = false;
        }
        ReindexArmies();
    }

    private void ConsiderOffer(War w)
    {
        if (w.days < w.nextOfferDay) return;
        int enemy = w.Enemy(playerIndex);
        float enemyScore = w.ScoreFor(enemy);
        bool demands = enemyScore >= 25f && OccupiedCount(enemy, playerIndex) > 0;
        bool begs = enemyScore <= -35f && OccupiedCount(playerIndex, enemy) > 0;
        if (!demands && !begs) return;
        w.nextOfferDay = w.days + 120;
        TimeSimulationManager.Instance.PauseTime();
        OnPeaceOffer?.Invoke(w, demands);
    }

    private void ConsiderAiPeace(War w)
    {
        if (w.days % 30 != 0) return;
        float s = w.ScoreFor(w.attacker);
        float strength = Mathf.Abs(s);
        bool done = strength >= 55f || (strength >= 25f && w.days >= 360) || w.days >= 1000;
        if (!done) return;
        MakePeace(w, strength < 12f ? -1 : s > 0f ? w.attacker : w.defender);
    }
}
