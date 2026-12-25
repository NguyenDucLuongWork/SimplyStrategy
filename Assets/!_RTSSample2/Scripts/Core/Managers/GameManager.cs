using System;
using LgTyLib.Core;
using UnityEngine;

public class GameManager : BaseSingleton<GameManager>
{

    [field: SerializeField]
    public bool isDebugging { get; private set; }

    [SerializeField] private int targetFrameRate = 600;

    [field:SerializeField] public bool isSetup { get; private set; }

    public Action OnSetupFinished;


    protected override void Awake()
    {
        base.Awake();
        GameSettings.ApplyFrameLimit(targetFrameRate);
        Setup();
    }

    private void Setup()
    {
        isSetup = false;

        MapContainer.Instance.Init();
        ProvinceDataManager.Instance.Init();
        ProvinceVisualManager.Instance.Init();
        CountryDataManager.Instance.Init();
        LabelManager.Instance.Init();
        GameplayManager.Instance.Init();

        isSetup = true;
        OnSetupFinished?.Invoke();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }
}