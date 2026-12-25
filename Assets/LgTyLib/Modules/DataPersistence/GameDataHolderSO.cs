using UnityEngine;

namespace LgTyLib.Modules.DataPersistence
{
    [CreateAssetMenu(fileName = "GameDataHolderSO", 
        menuName = "Scriptable Objects/DataPersistence/GameDataHolderSO")]
    public class GameDataHolderSO : ScriptableObject
    {
        public GameData gameData;
    }
}

