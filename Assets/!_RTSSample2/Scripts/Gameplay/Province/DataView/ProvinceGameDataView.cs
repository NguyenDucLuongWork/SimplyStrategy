// ProvinceGameDataView.cs
using System;
using UnityEngine;

[Serializable]
public class ProvinceGameDataView : DataSyncer<ProvinceGameData>
{
    private int _provinceIndex;
    public ProvinceGameData provinceGameData;

    public string provincePop;
    public string provincePopChange;
    public Color provincePopChangeColor;

    public ProvinceGameDataView()
        : base(
            cb => ProvinceDataManager.Instance.OnDataUpdated += cb,
            cb => ProvinceDataManager.Instance.OnDataUpdated -= cb)
    { }

    protected override ProvinceGameData GetData()           // ← reads _provinceIndex safely
        => ProvinceDataManager.Instance
            .provinceDataCollection.GetProvinceGameData(_provinceIndex);

    public void SetSyncData(int provinceIndex)
    {
        _provinceIndex = provinceIndex;
    }

    protected override void SetData(ProvinceGameData data)
    {
        provinceGameData = data;
        UpdateText();
    }

    private void UpdateText()
    {
        provincePop = provinceGameData.population.ToString("#.00");
        provincePopChange = provinceGameData.populationChange.ToString("#.00");
        if (provinceGameData.populationChange >= 0)
        {
            provincePopChange = "↑ " + provincePopChange;
            provincePopChangeColor = Color.green;
        }
        else {
            provincePopChange = "↓ " + provincePopChange;
            provincePopChangeColor = Color.red;
        }

    }
}