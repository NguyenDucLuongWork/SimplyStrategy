// DataSyncer.cs
using System;

public abstract class DataSyncer<T>
{
    private readonly Action<Action> _subscribe;
    private readonly Action<Action> _unsubscribe;

    protected DataSyncer(
        Action<Action> subscribe,
        Action<Action> unsubscribe)
    {
        _subscribe = subscribe;
        _unsubscribe = unsubscribe;
    }

    protected abstract T GetData();          // © subclass provides data
    protected abstract void SetData(T data);

    private void OnUpdated() => SetData(GetData());

    public void StartSync()
    {
        SetData(GetData());
        _subscribe(OnUpdated);
    }

    public void StopSync()
    {
        _unsubscribe(OnUpdated);
    }
}