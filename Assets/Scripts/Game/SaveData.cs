using System;
using System.IO;
using System.Text;
using UnityEngine;

[Serializable]
public sealed class SaveData
{
    public int coins;
    public int dungeonsCompleted;
    public int bonusHealth;
    public int runsStarted;
    public int deaths;

    static SaveData current;
    static bool writesBlocked;
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");
    static string BackupPath => FilePath + ".bak";
    public static SaveData Current => current ??= Load();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        current = null;
        writesBlocked = false;
    }

    static bool Valid(SaveData data) =>
        data.coins >= 0 && data.dungeonsCompleted >= 0 && data.bonusHealth >= 0 &&
        data.runsStarted >= 0 && data.deaths >= 0;

    static bool TryRead(string path, out SaveData data)
    {
        data = null;
        if (!File.Exists(path)) return false;
        try
        {
            // Missing fields keep their negative sentinel values.
            var parsed = new SaveData
            {
                coins = -1, dungeonsCompleted = -1, bonusHealth = -1,
                runsStarted = -1, deaths = -1
            };
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path), parsed);
            if (!Valid(parsed)) throw new InvalidDataException("Invalid or missing counters.");
            data = parsed;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Save] Cannot read {path}. {e.Message}");
            return false;
        }
    }

    static SaveData Load()
    {
        if (TryRead(FilePath, out var data)) return data;
        if (TryRead(BackupPath, out data))
        {
            Debug.LogWarning("[Save] Recovered progress from the backup.");
            return data;
        }

        writesBlocked = File.Exists(FilePath) || File.Exists(BackupPath);
        if (writesBlocked)
            Debug.LogError($"[Save] No readable copy at {FilePath}. Saving disabled for this session.");
        return new SaveData();
    }

    public static void Save()
    {
        var data = Current;
        if (writesBlocked || !Valid(data)) return;
        try
        {
            string temp = FilePath + ".tmp";
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (!TryRead(temp, out _))
                throw new InvalidDataException("Staged save failed validation.");

            if (File.Exists(FilePath))
            {
                // A broken primary must never overwrite the good backup.
                string backup = TryRead(FilePath, out _) ? BackupPath : null;
                File.Replace(temp, FilePath, backup);
            }
            else
            {
                File.Move(temp, FilePath);
                if (!File.Exists(BackupPath)) File.Copy(FilePath, BackupPath);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[Save] Could not update {FilePath}. {e.Message}");
        }
    }
}