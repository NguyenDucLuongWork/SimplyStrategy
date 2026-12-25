using System;

[Flags]
public enum ProvinceTrait : int
{
    None = 0,
    HasOil = 1 << 0,
    Coastal = 1 << 1,
    River = 1 << 2,
    Strait = 1 << 3,
    Canal = 1 << 4,
    MountainPass = 1 << 5,
    Chokepoint = 1 << 6,
    Capital = 1 << 7,
    SupplyHub = 1 << 8,
}