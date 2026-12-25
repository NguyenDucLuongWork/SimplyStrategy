using Unity.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "ProvinceDataDebuggerSO", menuName = "Scriptable Objects/Debugger/ProvinceDataDebuggerSO")]
public class ProvinceDataDebuggerSO : ScriptableObject
{
    public string[] countryStringID;
    public byte[] occupied;

    [ContextMenu("Read data")]
    public void SetData()
    {
        NativeArray<FixedString64Bytes> tempStringID = 
            CountryDataManager.Instance.countryDataCollection.stringID;

        countryStringID = new string[tempStringID.Length];
        for(int i = 0; i < tempStringID.Length; i++)
        {
            countryStringID[i] = tempStringID[i].ToString();
        }
    }
}