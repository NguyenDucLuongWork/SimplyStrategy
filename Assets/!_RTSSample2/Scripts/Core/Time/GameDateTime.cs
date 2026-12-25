using System;
using Unity.Burst;
using UnityEngine;
using Unity.Mathematics;
using JetBrains.Annotations;

[Serializable]
public struct GameDateTime : IEquatable<GameDateTime>, IComparable<GameDateTime>
{
    public int hour;
    public int day;
    public int month;
    public int year;

    public GameDateTime(int hour, int day, int month, int year)
    {
        this.hour = hour;
        this.day = day;
        this.month = month;
        this.year = year;
    }

    public int CompareTo(GameDateTime other)
    {
        return GameDateUtils.CompareDates(this, other);
    }

    public bool Equals(GameDateTime other)
    {
        return hour == other.hour && day == other.day && month == other.month && year == other.year;
    }

    public override bool Equals(object obj)
    {
        return obj is GameDateTime other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(hour, day, month, year);
    }

    public override string ToString()
    {
        return $"{hour:D2}:00/{day:D2}/{month:D2}/{year}";
    }

    public static bool operator ==(in GameDateTime left, in GameDateTime right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(in GameDateTime left, in GameDateTime right)
    {
        return !left.Equals(right);
    }
}

[BurstCompile]
public static class GameDateUtils
{
    private readonly static int[] DaysInMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    [BurstCompile]
    public static bool IsLeapYear(int year)
    {
        return (year % 4 == 0 && year % 100 != 0) || (year % 400 == 0);
    }

    [BurstCompile]
    public static int GetDaysInMonth(int month, int year)
    {
        if (month == 2 && IsLeapYear(year))
        {
            return 29;
        }
        return DaysInMonth[month - 1];
    }

    [BurstCompile]
    public static void ValidateAndClampDate(ref GameDateTime date)
    {
        date.hour = math.clamp(date.hour, 0, 23);
        date.month = math.clamp(date.month, 1, 12);
        int maxDays = GetDaysInMonth(date.month, date.year);
        date.day = math.clamp(date.day, 1, maxDays);
    }

    [BurstCompile]
    public static void IncrementHour(ref GameDateTime date)
    {
        date.hour++;
        if (date.hour > 23)
        {
            date.hour = 0;
            IncrementDay(ref date);
        }
    }

    [BurstCompile]
    public static void IncrementDay(ref GameDateTime date)
    {
        date.day++;
        int maxDays = GetDaysInMonth(date.month, date.year);
        if (date.day > maxDays)
        {
            date.day = 1;
            IncrementMonth(ref date);
        }
    }

    [BurstCompile]
    public static void IncrementMonth(ref GameDateTime date)
    {
        date.month++;
        if (date.month > 12)
        {
            date.month = 1;
            date.year++;
        }
    }

    [BurstCompile]
    public static void AddHours(ref GameDateTime date, int amount)
    {
        if (amount == 0) return;

        int daysToAdd = amount / 24;
        int remainingHours = amount % 24;

        date.hour += remainingHours;

        if (date.hour >= 24)
        {
            date.hour -= 24;
            daysToAdd++;
        }
        else if (date.hour < 0)
        {
            date.hour += 24;
            daysToAdd--;
        }

        AddDays(ref date, daysToAdd);
    }

    [BurstCompile]
    public static void AddDays(ref GameDateTime date, int amount)
    {
        if (amount == 0) return;

        // Calculate total days since a reference point (year 0, month 1, day 1)
        int totalDays = date.day - 1;
        for (int m = 1; m < date.month; m++)
        {
            totalDays += GetDaysInMonth(m, date.year);
        }
        for (int y = 0; y < date.year; y++)
        {
            totalDays += IsLeapYear(y) ? 366 : 365;
        }

        // Add the requested days
        totalDays += amount;

        // Handle negative total days
        if (totalDays < 0)
        {
            date.year = 0;
            date.month = 1;
            date.day = 1;
            ValidateAndClampDate(ref date);
            return;
        }

        // Calculate new year
        date.year = 0;
        while (totalDays >= (IsLeapYear(date.year) ? 366 : 365))
        {
            totalDays -= IsLeapYear(date.year) ? 366 : 365;
            date.year++;
        }

        // Calculate new month
        date.month = 1;
        while (totalDays >= GetDaysInMonth(date.month, date.year))
        {
            totalDays -= GetDaysInMonth(date.month, date.year);
            date.month++;
            if (date.month > 12)
            {
                date.month = 1;
                date.year++;
            }
        }

        // Set new day
        date.day = totalDays + 1; // Convert back to 1-based day

        // Clamp day to max days in the month
        int maxDays = GetDaysInMonth(date.month, date.year);
        if (date.day > maxDays)
        {
            date.day = maxDays;
        }
    }

    [BurstCompile]
    public static void AddMonths(ref GameDateTime date, int amount)
    {
        if (amount == 0) return;

        int totalMonths = date.year * 12 + date.month - 1 + amount;

        date.year = totalMonths / 12;
        date.month = (totalMonths % 12) + 1;

        if (date.month <= 0)
        {
            date.month += 12;
            date.year--;
        }

        int maxDays = GetDaysInMonth(date.month, date.year);
        if (date.day > maxDays)
        {
            date.day = maxDays;
        }
    }

    [BurstCompile]
    public static void AddYears(ref GameDateTime date, int amount)
    {
        date.year += amount;

        if (date.month == 2 && date.day == 29 && !IsLeapYear(date.year))
        {
            date.day = 28;
        }
    }

    [BurstCompile]
    private static void DecrementMonth(ref GameDateTime date)
    {
        date.month--;
        if (date.month < 1)
        {
            date.month = 12;
            date.year--;
        }
    }

    [BurstCompile]
    public static int CompareDates(in GameDateTime date1, in GameDateTime date2)
    {
        if (date1.year != date2.year)
        {
            return date1.year.CompareTo(date2.year);
        }
        if (date1.month != date2.month)
        {
            return date1.month.CompareTo(date2.month);
        }
        if (date1.day != date2.day)
        {
            return date1.day.CompareTo(date2.day);
        }
        return date1.hour.CompareTo(date2.hour);
    }
}