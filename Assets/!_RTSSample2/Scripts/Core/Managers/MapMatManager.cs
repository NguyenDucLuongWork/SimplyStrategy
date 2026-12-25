using LgTyLib.Core;
using System.Collections.Generic;
using UnityEngine;

public class MapMatManager : BaseSingleton<MapMatManager>
{
    [SerializeField]
    private const string mapModeProp = "_MapMode";
    [SerializeField]
    private List<Material> mapMats;

    public void SetMapMode(int mapMode)
    {
        foreach (var mat in mapMats) { 
            mat.SetFloat(mapModeProp, mapMode);
        }
    }
}
