using System;

namespace LgTyLib.Modules.DataPersistence
{
    [Serializable]
    public class SaveMetadata
    {
        public string playthroughId;
        public string slotName;
        public string lastSavedAt;  // ISO 8601
        public float totalPlayTime; // seconds

        public SaveMetadata() { }

        public SaveMetadata(SaveSlotId slot, string lastSavedAt, float totalPlayTime)
        {
            playthroughId = slot.playthroughId;
            slotName = slot.slotName;
            this.lastSavedAt = lastSavedAt;
            this.totalPlayTime = totalPlayTime;
        }

        public DateTime LastSavedAtDateTime =>
            DateTime.TryParse(lastSavedAt, out var dt) ? dt : DateTime.MinValue;
    }
}