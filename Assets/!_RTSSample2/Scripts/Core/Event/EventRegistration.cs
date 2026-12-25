using System;

[Serializable]
public struct EventRegistration
{
    public int systemID;
    public GameDateTime occurrenceTime;
    public RecurringType recurringType;
}

public enum RecurringType
{
    None,
    Daily,
    Monthly,
    Yearly
}

[Serializable]
public struct RegularDailyRegistration
{
    public int hour;
}

[Serializable]
public struct RegularMonthlyRegistration
{
    public int hour;
    public int day;
}

[Serializable]
public struct RegularYearlyRegistration
{
    public int hour;
    public int day;
    public int month;
}