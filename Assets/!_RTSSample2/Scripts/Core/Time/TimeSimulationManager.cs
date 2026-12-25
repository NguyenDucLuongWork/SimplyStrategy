using System;
using System.Collections;
using LgTyLib.Core;
using LgTyLib.Modules.DataPersistence;
using Unity.Burst;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

[RequireComponent(typeof(EventSystem))]
[BurstCompile]
public class TimeSimulationManager : BaseSingleton<TimeSimulationManager>, IDataPersistence
{
    [Header("Time Settings")]
    [SerializeField]
    private GameDateTime startingDateTime = new GameDateTime(0, 1, 1, 1);

    [Header("Speed Settings")]

    [SerializeField]
    private float baseTimeSpeed = 2f;

    [SerializeField]
    private int timeScale = 1;
    public int TimeScale => timeScale;

    [SerializeField]
    public readonly int maxTimeScale = 16;

    [SerializeField]
    public readonly int minTimeScale = 1;

    private float duration;

    [SerializeField]
    private bool isPaused = false;
    public bool IsPaused => isPaused;

    [Header("Current Date(Read Only)")]

    [SerializeField]
    private GameDateTime currentDateTime;
    public GameDateTime CurrentDate => currentDateTime;

    public UnityEvent<GameDateTime> OnHourChanged;
    public UnityEvent<GameDateTime> OnDayChanged;
    public UnityEvent<GameDateTime> OnMonthChanged;
    public UnityEvent<GameDateTime> OnYearChanged;
    public Action<int> OnTimeScaleChanged;
    public Action<bool> OnPauseStateChanged;

    public EventSystem eventSystem { get; private set; }

    private Coroutine timeCoroutine;

    private GameDateTime previousDateTime;

    private float hourProgress; // 0..1 towards the next hour

    /// <summary>How much of the current day has passed, 0..1. Used to move armies smoothly.</summary>
    public float DayProgress => Mathf.Clamp01((currentDateTime.hour + hourProgress) / 24f);


    protected override void Awake()
    {
        base.Awake();

        eventSystem = GetComponent<EventSystem>();
    }

    protected override void OnDestroy()
    {
        StopTimeSimulation();

        base.OnDestroy();
    }

    private void Start()
    {
        SetTimeScale(timeScale);

        InitializeTime();

        StartTimeSimulation();
    }

    private void InitializeTime()
    {
        GameDateUtils.ValidateAndClampDate(ref startingDateTime);
        currentDateTime = startingDateTime;
        previousDateTime = currentDateTime;
    }

    public void StartTimeSimulation()
    {
        if (timeCoroutine != null)
        {
            StopCoroutine(timeCoroutine);
        }

        timeCoroutine = StartCoroutine(TimeUpdateCoroutine());
    }

    public void StopTimeSimulation()
    {
        if (timeCoroutine != null)
        {
            StopCoroutine(timeCoroutine);
            timeCoroutine = null;
        }
    }

    public void SetTimeScale(int newTimeScale)
    {
        if (newTimeScale == 0)
        {
            PauseTime();
            return;
        }
        ResumeTime();
        timeScale = Mathf.Clamp(newTimeScale, minTimeScale, maxTimeScale);
        duration = 1f / (timeScale * baseTimeSpeed);
        OnTimeScaleChanged?.Invoke(timeScale);
    }

    public void SetDate(GameDateTime gameDateTime)
    {
        startingDateTime = gameDateTime;

        InitializeTime();

        StartTimeSimulation();
    }

    public void PauseTime()
    {
        if (!isPaused)
        {
            isPaused = true;
            OnPauseStateChanged?.Invoke(isPaused);
        }
    }

    public void ResumeTime()
    {
        if (isPaused)
        {
            isPaused = false;
            OnPauseStateChanged?.Invoke(isPaused);
        }
    }

    public void TogglePause()
    {
        if (isPaused)
        {
            ResumeTime();
        }
        else
        {
            PauseTime();
        }
    }
    IEnumerator TimeUpdateCoroutine()
    {
        while (true)
        {
            yield return null;
            if (isPaused) continue;

            // Never simulate more than two days in one frame, even after a hitch.
            hourProgress += Mathf.Min(Time.deltaTime / duration, 48f);
            while (hourProgress >= 1f && !isPaused)
            {
                hourProgress -= 1f;
                IncrementDay();
            }
        }
    }

    private void IncrementDay()
    {
        previousDateTime = currentDateTime;

        GameDateUtils.IncrementHour(ref currentDateTime);

        OnHourChanged?.Invoke(currentDateTime);
        eventSystem.ProcessEvents(currentDateTime);

        if (currentDateTime.day != previousDateTime.day)
        {
            OnDayChanged?.Invoke(currentDateTime);
        }

        if (currentDateTime.month != previousDateTime.month)
        {
            OnMonthChanged?.Invoke(currentDateTime);
        }

        if (currentDateTime.year != previousDateTime.year)
        {
            OnYearChanged?.Invoke(currentDateTime);
        }
    }





    public void LoadGame(GameData gameData)
    {
        SetTimeScale(gameData.timeScale);
        SetDate(gameData.currentDate);
    }

    public void SaveGame(ref GameData gameData)
    {
        gameData.currentDate = currentDateTime;
        gameData.timeScale = timeScale;
    }
}
