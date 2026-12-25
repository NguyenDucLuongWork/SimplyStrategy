using System;

[Flags]
public enum ProvinceEffect : int
{
    None = 0,
    Bombed = 1 << 0,
    Unstable = 1 << 1,
    Resistance = 1 << 2,
    Occupied = 1 << 3,
    Blockaded = 1 << 4,
    SevereWeather = 1 << 5,
}