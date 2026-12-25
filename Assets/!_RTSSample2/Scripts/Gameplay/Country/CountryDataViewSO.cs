using System.Collections.Generic;
using TMPro;
using UnityEngine;

[CreateAssetMenu(fileName = "CountryDataViewSO", menuName = "Scriptable Objects/Data View/CountryDataViewSO")]
public class CountryDataViewSO : ScriptableObject
{
    public int index;
    public string id;
    public Color color;
    public LabelData label;
    public int[] provinces;
    public int[] neighborProvinces;

    public TextMeshProUGUI labelText;
    public void SetData(int index, string id, Color color, LabelData label, int[] provinces, int[] neighborProvinces)
    {
        this.index = index;
        this.id = id;
        this.color = color;
        this.label = label;
        this.provinces = provinces;
        this.neighborProvinces = neighborProvinces;
        
        labelText = LabelManager.Instance.GetLabelByCountryIndex(index);
    }
}
