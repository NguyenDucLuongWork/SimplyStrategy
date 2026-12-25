using LgTyLib.Core;
using UnityEngine;

public class ContentManager : BaseSingleton<ContentManager>
{
    [field: SerializeField]
    public ProvinceMapDataDataHolderSO provinceMapDataDataHolderSO 
        { get; private set; }

    [field: SerializeField]
    public TextAsset provinceStateData;
}