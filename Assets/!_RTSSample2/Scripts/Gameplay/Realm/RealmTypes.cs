using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A country taking part in the game. Index matches CountryDataCollection.</summary>
[Serializable]
public class Nation
{
    public int index;
    public string name;
    public float gold;
    public float manpower;
    public int capital = -1;

    // Recomputed from provinces, never saved.
    [NonSerialized] public Color color;
    [NonSerialized] public int provinceCount;
    [NonSerialized] public float development;
    [NonSerialized] public float income;
    [NonSerialized] public float upkeep;
    [NonSerialized] public float maxManpower;
    [NonSerialized] public int forceLimit;
    [NonSerialized] public int regiments;
    [NonSerialized] public float soldiers;
    [NonSerialized] public readonly HashSet<int> neighbors = new();
    [NonSerialized] public readonly List<int> provinces = new();

    public bool IsAlive => provinceCount > 0;
    public float Strength => soldiers + manpower * 0.3f;
}

[Serializable]
public class Army
{
    public int id;
    public int nation;
    public int province;
    public float men;
    public float maxMen;
    public float morale = 1f;
    public List<int> path = new();
    public float legDays;
    public float legProgress;
    public bool retreating;
    public bool autoAdvance = true; // the player's armies keep occupying enemy land by themselves

    [NonSerialized] public bool fighting;
    [NonSerialized] public int battleSide;    // -1 or +1, only used to place the two lines
    [NonSerialized] public float battleSlot;  // place in that line, 0 is the middle
    [NonSerialized] public float battleBonus; // extra damage for outnumbering the enemy, 0.2 = 20%
    [NonSerialized] public float siege;    // 0..1, for display

    public bool IsMoving => path.Count > 0 && !fighting;
}

[Serializable]
public class War
{
    public int attacker;
    public int defender;
    public int days;
    public float battleScore;  // positive = attacker
    public int nextOfferDay;

    [NonSerialized] public float occupiedByAttacker; // 0..1 share of the defender's development
    [NonSerialized] public float occupiedByDefender;

    public bool Involves(int nation) => attacker == nation || defender == nation;
    public int Enemy(int nation) => attacker == nation ? defender : attacker;

    /// <summary>-100..100 from the point of view of the given nation.</summary>
    public float ScoreFor(int nation)
    {
        float s = Mathf.Clamp((occupiedByAttacker - occupiedByDefender) * 100f + battleScore, -100f, 100f);
        return attacker == nation ? s : -s;
    }
}

[Serializable]
public class Truce { public int a; public int b; public int untilDay; }

[Serializable]
public class RecruitOrder { public int nation; public int province; public int daysLeft; }

public enum ProvinceKind { Invalid, Land, Ocean }
