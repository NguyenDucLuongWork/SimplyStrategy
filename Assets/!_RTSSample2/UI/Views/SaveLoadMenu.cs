using LgTyLib.Modules.DataPersistence;
using UnityEngine;

public class SaveLoadMenu : MonoBehaviour
{
    public string playName;
    public SaveSlotId saveSlotId;

    public void NewGame()
    {
        DataPersistenceManager.Instance.NewGame(playName);
        saveSlotId = new SaveSlotId(
            DataPersistenceManager.Instance.CurrentPlaythroughId,
            Time.timeSinceLevelLoad.ToString()
        );
    }
    public void Load()
    {
        DataPersistenceManager.Instance.LoadGame(saveSlotId);

    }
    public void Save()
    {
        DataPersistenceManager.Instance.SaveGame();
    }
}
