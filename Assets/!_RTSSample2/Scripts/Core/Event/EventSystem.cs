using System;
using System.Collections.Generic;
using LgTyLib.Lib;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

[Serializable]
public class EventSystem : MonoBehaviour
{
    // Regular events occur at fixed intervals without a specific start time,
    // while recurring events are tied to a specific start time.
    [SerializeField] private SerializableMultiDictionary<RegularDailyRegistration, UnityEvent> regularDailyEvents;
    [SerializeField] private SerializableMultiDictionary<RegularMonthlyRegistration, UnityEvent> regularMonthlyEvents;
    [SerializeField] private SerializableMultiDictionary<RegularYearlyRegistration, UnityEvent> regularYearlyEvents;
    //Normal events, repeatable
    [SerializeField] private SerializableDictionary<int, ScheduledEvent> events;
    private NativeList<EventRegistration> registrationList;
    private void OnEnable()
    {
        events = new SerializableDictionary<int, ScheduledEvent>();
        registrationList = new NativeList<EventRegistration>(Allocator.Persistent);
    }

    private void OnDestroy()
    {
        registrationList.Dispose();
    }

    [BurstCompile]
    public void ProcessEvents(GameDateTime currentDateTime)
    {
        HandleRegularEvents(currentDateTime);
        HandleNormalEvents(currentDateTime);
    }

    private int GetAvailableSystemID()
    {
        while (true)
        {
            int id = Random.Range(int.MinValue, int.MaxValue);
            if (!events.ContainsKey(id))
            {
                return id;
            }
        }
    }

    public int AddEvent(ScheduledEvent scheduledEvent, GameDateTime occurrenceDate, RecurringType recurringType)
    {
        if (events.Count == (int.MaxValue))
        {
            Debug.LogError("The event pool is fulled, cannot add more");
            return 0;
        }
        int systemID = GetAvailableSystemID();

        events.Add(systemID, scheduledEvent);

        registrationList.Add(new EventRegistration
        {
            systemID = systemID,
            occurrenceTime = occurrenceDate,
            recurringType = recurringType
        });

        return systemID;
    }

    [BurstCompile]
    public void HandleNormalEvents(GameDateTime currentDateTime)
    {
        if (registrationList.Length == 0) return;
        NativeArray<bool> eventsToInvoke = new NativeArray<bool>(registrationList.Length, Allocator.TempJob);
        NativeArray<bool> eventsToRemove = new NativeArray<bool>(registrationList.Length, Allocator.TempJob);
        ProcessEventsJob processEventsJob = new ProcessEventsJob
        {
            eventRegistrations = registrationList.AsArray(),
            eventsToInvoke = eventsToInvoke,
            eventsToRemove = eventsToRemove,
            currentDateTime = currentDateTime

        };

        JobHandle jobHandle = processEventsJob.Schedule(registrationList.Length, 32);
        jobHandle.Complete();

        List<int> indicesToRemove = new List<int>();

        for (int i = 0; i < registrationList.Length; i++)
        {
            if (eventsToInvoke[i])
            {
                EventRegistration registration = registrationList[i];
                if (events.TryGetValue(registration.systemID, out ScheduledEvent scheduledEvent))
                {
                    // Invoke the event
                    scheduledEvent.Invoke();
                }
                else
                {
                    Debug.Log($"Missing event for id: {registration.systemID}");
                }
            }

            if (eventsToRemove[i])
            {
                indicesToRemove.Add(i);
            }
        }

        // Remove events marked for removal (iterate backwards to maintain indices)
        for (int i = indicesToRemove.Count - 1; i >= 0; i--)
        {
            int indexToRemove = indicesToRemove[i];
            EventRegistration registration = registrationList[indexToRemove];

            // Remove from events dictionary
            events.Remove(registration.systemID);

            // Remove from registration list
            registrationList.RemoveAtSwapBack(indexToRemove);
        }

        // Clean up native arrays
        eventsToInvoke.Dispose();
        eventsToRemove.Dispose();
    }

    public void HandleRegularEvents(GameDateTime currentDateTime)
    {
        RegularDailyRegistration condition = new RegularDailyRegistration
        {
            hour = currentDateTime.hour,
        };
        regularDailyEvents.TryGetValues(condition, out List<UnityEvent> regularDailyEventDefineList);
        foreach (UnityEvent eventToInvoke in regularDailyEventDefineList)
        {
            eventToInvoke?.Invoke();
        }
    }
}
