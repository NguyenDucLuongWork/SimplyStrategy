using LgTyLib.Core;
using UnityEngine;

public class UIManager : BaseSingleton<UIManager>
{
    [field:SerializeField]
    public DisplayAreaConfig displayAreaConfig;

    public TimeDataViewSO timeDataViewSO;
    public ProvinceGameDataViewSO provinceGameDataViewSO;

    public PanelController provinceInfoPanel;

    public void ShowProvinceData(int provinceIndex)
    {
        provinceGameDataViewSO.provinceGameDataView.SetSyncData(provinceIndex);
        provinceGameDataViewSO.provinceGameDataView.StartSync();
        provinceInfoPanel.Show();
    }

    public void StopShowProvinceData()
    {
        provinceGameDataViewSO.provinceGameDataView.StopSync();
        provinceInfoPanel.Hide();
    }

    public void Log(string msg)
    {
        Debug.Log(msg);
    }
}