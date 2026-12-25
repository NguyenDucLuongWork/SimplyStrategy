using LgTyLib.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LgTyLib.Modules.DataPersistence
{
    public class DataPersistenceManager : BaseSingleton<DataPersistenceManager>
    {
        [Header("File Storage Config")]
        [SerializeField] private string savesFolderName = "Saves";

        private FileDataHandler fileDataHandler;
        private GameData gameData;
        private List<IDataPersistence> dataPersistenceList;
        private SaveSlotId? activeSlot;
        private float sessionStartTime;
        private float totalPlayTime;

        // Only holds a playthrough id before the first save (before activeSlot exists).
        // Once activeSlot is set, CurrentPlaythroughId reads from it directly.
        private string pendingPlaythroughId;

        public float CurrentPlayTime => totalPlayTime;
        public string CurrentPlaythroughId => activeSlot?.playthroughId ?? pendingPlaythroughId;

        // ── Events ───────────────────────────────────────────────────
        public static event Action OnNewGame;
        public static event Action<SaveSlotId> OnGameLoaded;
        public static event Action<SaveSlotId> OnGameSaved;
        public static event Action<SaveSlotId> OnSaveDeleted;
        public static event Action<string> OnPlaythroughDeleted;

        // ── Lifecycle ────────────────────────────────────────────────
        protected override void Awake()
        {
            base.Awake();
        }

        private void Start()
        {
            string rootPath = System.IO.Path.Combine(Application.persistentDataPath, savesFolderName);
            fileDataHandler = new FileDataHandler(rootPath);
            dataPersistenceList = FindAllDataPersistences();
            sessionStartTime = Time.realtimeSinceStartup;
            //NewGame();
        }

        // ── In-memory state ──────────────────────────────────────────

        /// <summary>Starts a brand new playthrough. No slot exists until the first Save.</summary>
        public void NewGame()
        {
            NewGame(Guid.NewGuid().ToString("N"));
        }

        public void NewGame(string playthroughId)
        {
            gameData = new GameData();
            totalPlayTime = 0f;
            pendingPlaythroughId = playthroughId;
            activeSlot = null;
            Debug.Log($"New game initialized. Playthrough: {CurrentPlaythroughId}");
            OnNewGame?.Invoke();
        }
        // ── Load ─────────────────────────────────────────────────────

        public void LoadGame(SaveSlotId slot)
        {
            Debug.Log($"Loading {slot}...");

            gameData = fileDataHandler.Load(slot);

            if (gameData == null)
            {
                Debug.Log($"No save found for {slot}. Starting fresh.");
                NewGame();
                return;
            }

            var meta = fileDataHandler.LoadMeta(slot);
            totalPlayTime = meta?.totalPlayTime ?? 0f;

            activeSlot = slot;
            pendingPlaythroughId = null;

            foreach (var dp in dataPersistenceList)
                dp.LoadGame(gameData);

            Debug.Log($"Loaded {slot} successfully.");
            OnGameLoaded?.Invoke(slot);
        }


        // ── Save ─────────────────────────────────────────────────────

        /// <summary>
        /// Quicksave: overwrites the active slot if one exists,
        /// otherwise creates a new slot in the current playthrough.
        /// </summary>
        public void SaveGame()
        {
            if (gameData == null)
            {
                Debug.LogWarning("No active game data. Call NewGame() or LoadGame() first.");
                return;
            }

            if (activeSlot.HasValue)
                SaveGame(activeSlot.Value);
            else
                SaveAsNewSlot();
        }

        /// <summary>Creates a new slot in the current playthrough (or a name you give it).</summary>
        public void SaveAsNewSlot(string slotName = null)
        {
            if (gameData == null)
            {
                Debug.LogWarning("gameData is null. Aborting save.");
                return;
            }

            string playthroughId = CurrentPlaythroughId;
            if (string.IsNullOrEmpty(playthroughId))
                playthroughId = Guid.NewGuid().ToString("N");

            slotName ??= $"Slot_{DateTime.Now:yyyyMMdd_HHmmss}";

            SaveGame(new SaveSlotId(playthroughId, slotName));
        }

        /// <summary>Saves to a specific slot (creates it if new, overwrites if it exists) and makes it active.</summary>
        public void SaveGame(SaveSlotId slot)
        {
            if (gameData == null)
            {
                Debug.LogWarning("gameData is null. Aborting save.");
                return;
            }

            Debug.Log($"Saving to {slot}...");

            foreach (var dp in dataPersistenceList)
                dp.SaveGame(ref gameData);

            totalPlayTime += Time.realtimeSinceStartup - sessionStartTime;
            sessionStartTime = Time.realtimeSinceStartup;

            string lastSavedAt = DateTime.Now.ToString("o");

            fileDataHandler.Save(slot, gameData);
            fileDataHandler.SaveMeta(slot, new SaveMetadata(slot, lastSavedAt, totalPlayTime));

            activeSlot = slot;
            pendingPlaythroughId = null;

            Debug.Log($"Saved to {slot} successfully.");
            OnGameSaved?.Invoke(slot);
        }

        // ── Delete ───────────────────────────────────────────────────

        public void DeleteSave(SaveSlotId slot)
        {
            fileDataHandler.Delete(slot);

            if (activeSlot.HasValue && activeSlot.Value.Equals(slot))
                activeSlot = null;

            Debug.Log($"Deleted save {slot}.");
            OnSaveDeleted?.Invoke(slot);
        }

        public void DeletePlaythrough(string playthroughId)
        {
            fileDataHandler.DeletePlaythrough(playthroughId);

            if (activeSlot.HasValue && activeSlot.Value.playthroughId == playthroughId)
                activeSlot = null;

            Debug.Log($"Deleted playthrough {playthroughId}.");
            OnPlaythroughDeleted?.Invoke(playthroughId);
        }

        // ── Query ────────────────────────────────────────────────────

        public string[] GetAllSlots(string playthroughId) =>
            fileDataHandler.GetAllSlots(playthroughId);

        public string[] GetAllPlaythroughs() =>
            fileDataHandler.GetAllPlaythroughs();

        public bool SaveExists(SaveSlotId slot) =>
            fileDataHandler.SaveExists(slot);

        public SaveSlotId? ActiveSlot => activeSlot;

        public Dictionary<string, List<string>> GetAllSaves() =>
            fileDataHandler.GetAllSaves();

        // ── Internal ─────────────────────────────────────────────────

        private List<IDataPersistence> FindAllDataPersistences()
        {
            return FindObjectsByType<MonoBehaviour>()
                .OfType<IDataPersistence>()
                .ToList();
        }
    }
}