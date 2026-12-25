using System.Collections.Generic;
using System.Linq;
using LgTyLib.Modules.DataPersistence;
using UnityEngine;

public partial class GameplayManager
{
    public static readonly SaveSlotId SaveSlot = new("campaign", "save");

    public bool HasSave => DataPersistenceManager.Instance.SaveExists(SaveSlot);
    public void Save()
    {
        if (!hasStarted || isObserver || isOver) return; // watching never replaces the saved game
        DataPersistenceManager.Instance.SaveGame(SaveSlot);
        Say("Game saved.");
    }

    public void Load()
    {
        if (!HasSave) return;
        DataPersistenceManager.Instance.LoadGame(SaveSlot);
        TimeSimulationManager.Instance.PauseTime();
        if (player == null) return; // the save did not fit this map
        Say($"Welcome back to {player.name}.");
        NotifyChanged();
    }

    public void SaveGame(ref GameData data)
    {
        data.player = playerIndex;
        data.today = today;
        data.endless = isEndless;
        data.nextArmyId = _nextArmyId;
        data.owners = _owner.ToArray();
        data.controllers = _controller.ToArray();
        data.development = _development.ToArray();
        data.population = _population.ToArray();
        data.nations = nations.Where(n => n.capital >= 0).ToList();
        data.armies = armies;
        data.wars = wars;
        data.truces = truces.Where(t => t.untilDay > today).ToList();
        data.recruits = recruits;
    }

    public void LoadGame(GameData data)
    {
        if (data.owners == null || data.owners.Length != _owner.Length)
        {
            Debug.LogWarning("This save was made with a different map and cannot be loaded.");
            return;
        }
        isOver = false;
        isEndless = data.endless;
        playerIndex = data.player;
        isObserver = false;
        today = data.today;
        _nextArmyId = data.nextArmyId;

        foreach (Nation s in data.nations)
        {
            Nation n = nations[s.index];
            n.gold = s.gold; n.manpower = s.manpower; n.capital = s.capital;
        }
        Replace(armies, data.armies);
        Replace(wars, data.wars);
        Replace(truces, data.truces);
        Replace(recruits, data.recruits);
        _warPairs.Clear();
        foreach (War w in wars) _warPairs.Add(Pair(w.attacker, w.defender));
        for (int i = 0; i < _siegeBy.Length; i++) { _siegeBy[i] = -1; _siegeDays[i] = 0f; }
        _development.CopyFrom(data.development);
        _population.CopyFrom(data.population);

        var changed = new List<int>();
        for (int p = 0; p < _owner.Length; p++)
            if (graph.kind[p] == ProvinceKind.Land && _owner[p] != data.owners[p]) changed.Add(p);
        TransferProvinces(changed, p => data.owners[p]);
        _controller.CopyFrom(data.controllers);

        ReindexArmies();
        SplitOversizedArmies();
        RecountNations();
        _mapDirty = true;
    }

    private static void Replace<T>(List<T> target, List<T> source)
    {
        var copy = new List<T>(source ?? new List<T>());
        target.Clear();
        target.AddRange(copy);
    }
}
