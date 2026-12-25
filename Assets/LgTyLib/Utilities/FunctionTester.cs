using LgTyLib.Modules.DataPersistence;
using System.Collections.Generic;
using UnityEngine;

public class FunctionTester : MonoBehaviour
{
    [ContextMenu("GetAllSaves")]
    public void DebugSavedFiles()
    {
        var files = DataPersistenceManager.Instance.GetAllSaves();
        foreach(string playthrough in files.Keys)
        {
            foreach(string file in files[playthrough])
            {
                Debug.Log(playthrough + "===" + file);
            }
        }
    }
    public void DebugString(string text)
    {
        Debug.Log(text);
    }

    public void DebugBool(bool value)
    {
        Debug.Log(value);
    }

    public void DebugFloat(float value)
    {
        Debug.Log(value);
    }
}