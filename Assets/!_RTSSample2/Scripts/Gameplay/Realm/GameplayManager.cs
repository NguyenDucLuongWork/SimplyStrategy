using System;
using System.Collections.Generic;
using LgTyLib.Core;
using LgTyLib.Modules.DataPersistence;
using Unity.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The game rules on top of the map: nations, economy, armies, wars, AI and the end of the game.
/// Everything advances once per in-game day, driven by TimeSimulationManager.
/// </summary>
public partial class GameplayManager : BaseSingleton<GameplayManager>, IDataPersistence
{
    [Header("Goal")]
    [Range(0.05f, 1f)] public float worldShareToWin = 0.25f;
    public int endYear = 2075;

    public WorldGraph graph { get; private set; }
    public Nation[] nations { get; private set; }
    public readonly List<Army> armies = new();
    public readonly List<War> wars = new();
    public readonly List<Truce> truces = new();
    public readonly List<RecruitOrder> recruits = new();

    public int playerIndex { get; private set; } = -1;
    public Nation player => playerIndex >= 0 ? nations[playerIndex] : null;
    /// <summary>Nobody plays: the computer runs every country and the world is only watched.</summary>
    public bool isObserver { get; private set; }
    public bool hasStarted => playerIndex >= 0 || isObserver;
    public bool isOver { get; private set; }
    public bool isEndless { get; private set; } // the player chose to keep playing after the end
    public int today { get; private set; }
    public float worldDevelopment { get; private set; }

    /// <summary>Raised after every simulated day and after every player action.</summary>
    public event Action OnChanged;
    public event Action<string> OnMessage;
    public event Action<War, bool> OnPeaceOffer;          // war, true = the enemy demands land
    public event Action<bool, string> OnGameOver;         // won, text

    private NativeArray<int> _owner;
    private NativeArray<int> _controller;
    private NativeArray<float> _development;
    private NativeArray<float> _population; // thousands
    private int _nextArmyId = 1;
    private bool _mapDirty;

    public int Owner(int p) => _owner[p];
    public int Controller(int p) => _controller[p];
    public float Development(int p) => _development[p];
    public float Population(int p) => _population[p];
    public bool IsLand(int p) => p >= 0 && p < graph.kind.Length && graph.kind[p] == ProvinceKind.Land;
    public Nation NationAt(int p) => nations[_owner[p]];

    // ── Setup ──────────────────────────────────────────────────────

    public void Init()
    {
        ProvinceDataCollection data = ProvinceDataManager.Instance.provinceDataCollection;
        _owner = data.countryIndex;
        _controller = data.controllerIndex;
        _development = data.development;
        _population = data.populationMetrics.population;
        NativeArray<float> growth = data.populationMetrics.populationChange;

        graph = new WorldGraph();
        graph.Build(data, ContentManager.Instance.provinceMapDataDataHolderSO.provinceMapDataWrapper.provinceMapDataList);

        CountryDataCollection countries = CountryDataManager.Instance.countryDataCollection;
        nations = new Nation[GlobalDefine._countryCapacity];
        for (int i = 0; i < nations.Length; i++)
            nations[i] = new Nation { index = i, name = countries.stringID[i].ToString(), color = countries.colors[i] };

        var rng = new System.Random(1337); // same world every new game
        for (int p = 0; p < _owner.Length; p++)
        {
            _controller[p] = _owner[p];
            _development[p] = 1f + (float)(rng.NextDouble() * rng.NextDouble()) * 5f;
            _population[p] = _development[p] * (15f + (float)rng.NextDouble() * 30f);
            growth[p] = 0.002f + (float)rng.NextDouble() * 0.014f; // per year
            if (graph.kind[p] == ProvinceKind.Invalid)
                countries.provinces.Remove(_owner[p], p); // keeps them out of the country labels
        }

        RecountNations();
        foreach (Nation n in nations)
        {
            if (!n.IsAlive) continue;
            n.capital = PickCapital(n);
            _development[n.capital] += 6f;
        }
        RecountNations();
        foreach (Nation n in nations)
        {
            if (!n.IsAlive) continue;
            n.gold = 20f + n.income * 6f;
            n.manpower = n.maxManpower;
            SpawnStartingArmies(n, rng);
        }
        RecountNations();
        _siegeBy = new int[_owner.Length];
        _siegeDays = new float[_owner.Length];
        Array.Fill(_siegeBy, -1);
    }

    private void Start()
    {
        TimeSimulationManager.Instance.OnDayChanged.AddListener(HandleDay);
        TimeSimulationManager.Instance.OnMonthChanged.AddListener(HandleMonth);
        TimeSimulationManager.Instance.PauseTime();
        _mapDirty = true;
    }

    private void LateUpdate()
    {
        if (!_mapDirty) return;
        _mapDirty = false;
        MapContainer.Instance.UpdateProvinceCountryToTexture();
    }

    /// <summary>The province closest to the middle of the country's biggest cluster.</summary>
    private int PickCapital(Nation n)
    {
        int best = n.provinces[0];
        float bestScore = float.MinValue;
        foreach (int p in n.provinces)
        {
            float score = _development[p] * 0.4f;
            foreach (var e in graph.Edges(p)) if (!e.sea && _owner[e.to] == n.index) score += 1f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    private void SpawnStartingArmies(Nation n, System.Random rng)
    {
        int regiments = Mathf.Max(1, Mathf.RoundToInt(n.forceLimit * 0.55f));
        bool first = true;
        while (regiments > 0)
        {
            int size = Mathf.Min(regiments, (int)MaxArmySize / RegimentSize);
            int p = first ? n.capital : n.provinces[rng.Next(n.provinces.Count)];
            AddArmy(n.index, p, size * RegimentSize);
            regiments -= size;
            first = false;
        }
    }

    public void StartGame(int nationIndex)
    {
        playerIndex = nationIndex;
        isObserver = false;
        isOver = isEndless = false;
        DataPersistenceManager.Instance.NewGame(SaveSlot.playthroughId);
        Say($"You lead {player.name}.");
        NotifyChanged();
    }

    public void StartObserving()
    {
        playerIndex = -1;
        isObserver = true;
        isOver = isEndless = false;
        Say("You are watching the world.");
        NotifyChanged();
    }

    /// <summary>Armies worth pointing out: the player's enemies, or everybody at war while observing.</summary>
    public bool IsActiveForeign(int nation) => isObserver ? IsAtWar(nation) : AtWar(nation, playerIndex);

    // ── Day and month ──────────────────────────────────────────────

    private void HandleDay(GameDateTime date)
    {
        if (!hasStarted || isOver) return;
        today++;
        TickRecruits();
        TickMilitary();
        TickWars();
        TickAiArmies();
        ProvinceDataManager.Instance.UpdateData();
        CheckGameOver(date);
        NotifyChanged();
    }

    private void HandleMonth(GameDateTime date)
    {
        if (!hasStarted || isOver) return;
        RecountNations();
        TickEconomy();
        TickAiMonth();
        NotifyChanged();
    }

    private void CheckGameOver(GameDateTime date)
    {
        if (isObserver) return; // there is nobody to win or lose
        if (!player.IsAlive)
        {
            isOver = true;
            OnGameOver?.Invoke(false, $"{player.name} no longer exists.");
        }
        else if (isEndless) return;
        else if (WorldShare(player) >= worldShareToWin)
        {
            isOver = true;
            OnGameOver?.Invoke(true, $"{player.name} controls {WorldShare(player) * 100f:0}% of the world.");
        }
        else if (date.year >= endYear)
        {
            isOver = true;
            int rank = Rank(player);
            OnGameOver?.Invoke(rank == 1, $"{endYear} has arrived. {player.name} is ranked number {rank} in the world.");
        }
        if (isOver) TimeSimulationManager.Instance.PauseTime();
    }

    public void KeepPlaying()
    {
        isEndless = true;
        isOver = false;
    }

    public float WorldShare(Nation n) => worldDevelopment <= 0f ? 0f : n.development / worldDevelopment;

    public int Rank(Nation n)
    {
        int rank = 1;
        foreach (Nation o in nations) if (o.development > n.development) rank++;
        return rank;
    }

    private void NotifyChanged() => OnChanged?.Invoke();
    private void Say(string message) => OnMessage?.Invoke(message);

    /// <summary>News about other countries is only worth reading when it concerns you or a neighbour.</summary>
    private void SayNews(int a, int b, string message)
    {
        if (isObserver)
        {
            // Small wars happen all the time. Only the larger countries make the news.
            if (Mathf.Max(nations[a].provinceCount, nations[b].provinceCount) >= 60) Say(message);
            return;
        }
        if (a == playerIndex || b == playerIndex || player.neighbors.Contains(a) || player.neighbors.Contains(b)) Say(message);
    }

    private string NameOf(int nation) => nations[nation].name;

    private static void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
