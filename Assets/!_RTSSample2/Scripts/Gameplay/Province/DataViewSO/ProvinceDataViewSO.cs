using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

[CreateAssetMenu(fileName = "ProvinceDataViewSO", menuName = "Scriptable Objects/Data View/ProvinceDataViewSO")]
public class ProvinceDataViewSO : ScriptableObject
{
    public ProvinceData provinceData;

    public void SetData(ProvinceData provinceData)
    {
        this.provinceData = provinceData;
    }
}