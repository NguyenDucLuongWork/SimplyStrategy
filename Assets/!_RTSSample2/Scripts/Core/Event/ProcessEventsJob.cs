using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;


[BurstCompile]
public struct ProcessEventsJob : IJobParallelFor
{
    public NativeArray<EventRegistration> eventRegistrations;
    public NativeArray<bool> eventsToInvoke;
    public NativeArray<bool> eventsToRemove;

    [ReadOnly]
    public GameDateTime currentDateTime;

    [BurstCompile]
    public void Execute(int index)
    {
        EventRegistration registration = eventRegistrations[index];
        if (registration.occurrenceTime == currentDateTime)
        {
            eventsToInvoke[index] = true;

            switch (registration.recurringType)
            {
                case RecurringType.None:
                    eventsToRemove[index] = true;
                    break;
                case RecurringType.Daily:
                    GameDateTime newTimeDaily = registration.occurrenceTime;
                    GameDateUtils.AddDays(ref newTimeDaily, 1);
                    registration.occurrenceTime = newTimeDaily;
                    eventRegistrations[index] = registration;
                    break;
                case RecurringType.Monthly:
                    GameDateTime newTimeMonthly = registration.occurrenceTime;
                    GameDateUtils.AddMonths(ref newTimeMonthly, 1);

                    registration.occurrenceTime = newTimeMonthly;
                    eventRegistrations[index] = registration;
                    break;
                case RecurringType.Yearly:
                    GameDateTime newTimeYearly = registration.occurrenceTime;
                    GameDateUtils.AddYears(ref newTimeYearly, 1);

                    registration.occurrenceTime = newTimeYearly;
                    eventRegistrations[index] = registration;
                    break;
                default:
                    return;
            }
        }
        else
        {
            eventsToInvoke[index] = false;
        }

    }
}