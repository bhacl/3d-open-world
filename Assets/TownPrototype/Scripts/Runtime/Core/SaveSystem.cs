using System;
using System.IO;
using UnityEngine;

namespace TownPrototype
{
    [Serializable]
    public class SaveData
    {
        public int saveVersion = 1;
        public string savedAtUtc;
        public WorldState world;
        public Vector3 playerPosition;
        public float playerYaw;
        public float cameraYaw;
        public float cameraDistance;
        public bool hasCameraView;
        public int cameraMode;
        public float cameraPitch;
    }

    /// <summary>JSON save files in Application.persistentDataPath/TownPrototype/.</summary>
    public static class SaveSystem
    {
        public const int CurrentVersion = 1;

        public static string SlotPath(int slot = 1) =>
            Path.Combine(Application.persistentDataPath, "TownPrototype", $"save_slot{slot}.json");

        public static bool Exists(int slot = 1) => File.Exists(SlotPath(slot));

        public static string Serialize(SaveData data)
        {
            data.saveVersion = CurrentVersion;
            data.savedAtUtc = DateTime.UtcNow.ToString("o");
            return JsonUtility.ToJson(data, true);
        }

        public static SaveData Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || data.world == null || data.world.npcs == null || data.world.npcs.Count == 0) return null;
            return data;
        }

        public static bool Save(SaveData data, int slot, out string error)
        {
            error = null;
            try
            {
                string path = SlotPath(slot);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, Serialize(data));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryLoad(int slot, out SaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                string path = SlotPath(slot);
                if (!File.Exists(path)) { error = GameLocalization.T("No save found.", "未找到存档。"); return false; }
                data = Deserialize(File.ReadAllText(path));
                if (data == null) { error = GameLocalization.T("Save file is damaged.", "存档文件已损坏。"); return false; }
                if (data.saveVersion > CurrentVersion) { error = GameLocalization.T("Save was made by a newer build.", "该存档来自更新的游戏版本。"); data = null; return false; }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
