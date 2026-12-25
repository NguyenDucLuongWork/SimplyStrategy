using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LgTyLib.Modules.DataPersistence
{
    public class FileDataHandler
    {
        private readonly string rootPath;

        public FileDataHandler(string rootPath)
        {
            this.rootPath = rootPath;
        }

        private string GetFullPath(SaveSlotId slot)
        {
            string slotFile = slot.slotName.EndsWith(".json")
                ? slot.slotName
                : slot.slotName + ".json";

            return Path.Combine(rootPath, slot.playthroughId, slotFile);
        }

        private string GetMetaPath(SaveSlotId slot)
        {
            string baseName = slot.slotName.EndsWith(".json")
                ? slot.slotName.Substring(0, slot.slotName.Length - 5)
                : slot.slotName;

            return Path.Combine(rootPath, slot.playthroughId, baseName + ".meta.json");
        }

        public bool SaveExists(SaveSlotId slot) => File.Exists(GetFullPath(slot));

        public GameData Load(SaveSlotId slot)
        {
            string fullPath = GetFullPath(slot);

            if (!File.Exists(fullPath))
                return null;

            try
            {
                string dataToLoad;
                using (var stream = new FileStream(fullPath, FileMode.Open))
                using (var reader = new StreamReader(stream))
                    dataToLoad = reader.ReadToEnd();

                return JsonUtility.FromJson<GameData>(dataToLoad);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error loading from {fullPath}\n{e}");
                return null;
            }
        }

        public void Save(SaveSlotId slot, GameData gameData)
        {
            string fullPath = GetFullPath(slot);

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

                string dataToStore = JsonUtility.ToJson(gameData, prettyPrint: true);

                using (var stream = new FileStream(fullPath, FileMode.Create))
                using (var writer = new StreamWriter(stream))
                    writer.Write(dataToStore);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error saving to {fullPath}\n{e}");
            }
        }

        public void SaveMeta(SaveSlotId slot, SaveMetadata metadata)
        {
            string fullPath = GetMetaPath(slot);

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

                string json = JsonUtility.ToJson(metadata, prettyPrint: true);

                using (var stream = new FileStream(fullPath, FileMode.Create))
                using (var writer = new StreamWriter(stream))
                    writer.Write(json);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error saving metadata to {fullPath}\n{e}");
            }
        }

        public SaveMetadata LoadMeta(SaveSlotId slot)
        {
            string fullPath = GetMetaPath(slot);

            if (!File.Exists(fullPath))
                return null;

            try
            {
                string json;
                using (var stream = new FileStream(fullPath, FileMode.Open))
                using (var reader = new StreamReader(stream))
                    json = reader.ReadToEnd();

                return JsonUtility.FromJson<SaveMetadata>(json);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error loading metadata from {fullPath}\n{e}");
                return null;
            }
        }

        public void Delete(SaveSlotId slot)
        {
            string fullPath = GetFullPath(slot);

            if (!File.Exists(fullPath))
            {
                Debug.LogWarning($"No save file found at: {fullPath}");
                return;
            }

            try
            {
                File.Delete(fullPath);

                string metaPath = GetMetaPath(slot);
                if (File.Exists(metaPath))
                    File.Delete(metaPath);

                Debug.Log($"Deleted save: {fullPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Error deleting {fullPath}\n{e}");
            }
        }

        /// <summary>Returns all slot names within a playthrough folder.</summary>
        public string[] GetAllSlots(string playthroughId)
        {
            string dir = Path.Combine(rootPath, playthroughId);

            if (!Directory.Exists(dir))
                return Array.Empty<string>();

            // Exclude .meta.json sidecar files from the slot listing
            var files = Directory.GetFiles(dir, "*.json")
                .Where(f => !f.EndsWith(".meta.json"))
                .ToArray();

            for (int i = 0; i < files.Length; i++)
                files[i] = Path.GetFileNameWithoutExtension(files[i]);

            return files;
        }

        /// <summary>Returns all playthrough folder names.</summary>
        public string[] GetAllPlaythroughs()
        {
            if (!Directory.Exists(rootPath))
                return Array.Empty<string>();

            var dirs = Directory.GetDirectories(rootPath);

            for (int i = 0; i < dirs.Length; i++)
                dirs[i] = Path.GetFileName(dirs[i]);

            return dirs;
        }

        /// <summary>Deletes an entire playthrough folder and all its saves.</summary>
        public void DeletePlaythrough(string playthroughId)
        {
            string dir = Path.Combine(rootPath, playthroughId);

            if (!Directory.Exists(dir))
            {
                Debug.LogWarning($"No playthrough folder found: {dir}");
                return;
            }

            try
            {
                Directory.Delete(dir, recursive: true);
                Debug.Log($"Deleted playthrough: {playthroughId}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Error deleting playthrough {dir}\n{e}");
            }
        }

        /// <summary>
        /// Returns every playthrough mapped to its slot names, each list sorted
        /// most-recent-first (using slot metadata; falls back to file write time
        /// for legacy saves with no .meta.json). Playthroughs are themselves
        /// ordered by their most recently saved slot.
        /// </summary>
        public Dictionary<string, List<string>> GetAllSaves()
        {
            var result = new Dictionary<string, List<string>>();

            var ordered = GetAllPlaythroughs()
                .Select(id => new
                {
                    id,
                    slots = GetAllSlots(id)
                        .Select(name => new SaveSlotId(id, name))
                        .OrderByDescending(GetSlotTime)
                        .Select(s => s.slotName)
                        .ToList()
                })
                .OrderByDescending(p => p.slots.Count > 0
                    ? GetSlotTime(new SaveSlotId(p.id, p.slots[0]))
                    : DateTime.MinValue);

            foreach (var p in ordered)
                result[p.id] = p.slots;

            return result;
        }

        private DateTime GetSlotTime(SaveSlotId slot)
        {
            var meta = LoadMeta(slot);
            if (meta != null)
                return meta.LastSavedAtDateTime;

            string fullPath = GetFullPath(slot);
            return File.Exists(fullPath) ? File.GetLastWriteTime(fullPath) : DateTime.MinValue;
        }
    }
}