using System;
using UnityEngine.Events;
using UnityEngine;

[Serializable]
public class ScheduledEvent
{
    public string eventID;
    public UnityEvent action;
    public ScheduledEvent(string eventID, UnityEvent action)
    {
        this.eventID = eventID;
        this.action = action;
    }

    public void Invoke()
    {
        action?.Invoke();
    }

}

